using System.Net;
using System.Net.Http.Json;
using System.Text;
using GenAiDocsAssistant.Application;
using GenAiDocsAssistant.Application.Models;
using GenAiDocsAssistant.Application.Ports;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace GenAiDocsAssistant.Api.Tests;

public class ProtectionTests
{
    [Fact]
    public async Task Oversized_bodies_are_rejected_with_413_problem_details()
    {
        using var api = new TestApi(new() { ["Limits:MaxRequestBodyBytes"] = "500" });

        var response = await api.CreateClient().PostAsJsonAsync("/api/documents", new { title = "T", content = new string('a', 2000) });

        await ProblemAssert.IsProblemAsync(response, HttpStatusCode.RequestEntityTooLarge);
    }

    [Fact]
    public async Task Ai_endpoints_are_rate_limited_with_429_problem_details_and_retry_after()
    {
        using var api = new TestApi(new() { ["RateLimit:AiPermitLimit"] = "2", ["RateLimit:WindowSeconds"] = "60" });
        var client = api.CreateClient();
        var body = new { question = "anything" };

        Assert.Equal(HttpStatusCode.OK, (await client.PostAsJsonAsync("/api/ask", body)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsJsonAsync("/api/ask", body)).StatusCode);
        var limited = await client.PostAsJsonAsync("/api/ask", body);

        await ProblemAssert.IsProblemAsync(limited, HttpStatusCode.TooManyRequests);
        Assert.True(limited.Headers.Contains("Retry-After"));
        // the general limit is separate: document endpoints still answer
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/documents")).StatusCode);
    }

    [Fact]
    public async Task General_rate_limit_applies_to_document_endpoints_but_not_to_health()
    {
        using var api = new TestApi(new() { ["RateLimit:PermitLimit"] = "1" });
        var client = api.CreateClient();

        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/documents")).StatusCode);
        await ProblemAssert.IsProblemAsync(await client.GetAsync("/api/documents"), HttpStatusCode.TooManyRequests);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/health")).StatusCode);
    }

    [Fact]
    public async Task Cors_allows_only_the_configured_origin()
    {
        using var api = new TestApi(new() { ["Cors:AllowedOrigins:0"] = "http://localhost:4200" });
        var client = api.CreateClient();

        HttpRequestMessage Preflight(string origin)
        {
            var request = new HttpRequestMessage(HttpMethod.Options, "/api/ask");
            request.Headers.Add("Origin", origin);
            request.Headers.Add("Access-Control-Request-Method", "POST");
            request.Headers.Add("Access-Control-Request-Headers", "content-type");
            return request;
        }

        var allowed = await client.SendAsync(Preflight("http://localhost:4200"));
        var denied = await client.SendAsync(Preflight("http://evil.example"));

        Assert.Equal("http://localhost:4200", Assert.Single(allowed.Headers.GetValues("Access-Control-Allow-Origin")));
        Assert.False(denied.Headers.Contains("Access-Control-Allow-Origin"));
    }

    [Fact]
    public async Task Without_configured_origins_no_cors_headers_are_sent()
    {
        using var api = new TestApi();
        var request = new HttpRequestMessage(HttpMethod.Get, "/health");
        request.Headers.Add("Origin", "http://localhost:4200");

        var response = await api.CreateClient().SendAsync(request);

        Assert.False(response.Headers.Contains("Access-Control-Allow-Origin"));
    }

    [Theory]
    [InlineData(false, HttpStatusCode.ServiceUnavailable)]
    [InlineData(true, HttpStatusCode.TooManyRequests)]
    public async Task Provider_failures_map_to_problem_details_without_internals(bool throttling, HttpStatusCode expected)
    {
        using var api = new TestApi(services: s =>
        {
            s.RemoveAll<IAnswerGenerator>();
            s.AddSingleton<IAnswerGenerator>(new FailingAnswerGenerator(throttling));
        });
        var client = api.CreateClient();
        await api.IngestAsync(client, "Doc", "Some text about budgets.");

        var response = await client.PostAsJsonAsync("/api/ask", new { question = "budgets" });

        var problem = await ProblemAssert.IsProblemAsync(response, expected);
        Assert.DoesNotContain("stack", problem.ToString(), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Unexpected_errors_return_a_generic_500_problem_without_exception_details()
    {
        using var api = new TestApi(services: s =>
        {
            s.RemoveAll<IAnswerGenerator>();
            s.AddSingleton<IAnswerGenerator>(new ExplodingAnswerGenerator());
        });
        var client = api.CreateClient();
        await api.IngestAsync(client, "Doc", "Some text about budgets.");

        var response = await client.PostAsJsonAsync("/api/ask", new { question = "budgets" });

        var problem = await ProblemAssert.IsProblemAsync(response, HttpStatusCode.InternalServerError);
        Assert.DoesNotContain("INTERNAL-SECRET-DETAIL", problem.ToString());
    }

    [Fact]
    public async Task Logs_never_contain_document_text_or_question_text()
    {
        using var api = new TestApi();
        var client = api.CreateClient();
        await api.IngestAsync(client, "Doc", "Confidential payroll sentence DOCMARKER-9981 about budgets.");

        await client.PostAsJsonAsync("/api/ask", new { question = "QUESTIONMARKER-7742 budgets?" });
        await client.PostAsJsonAsync("/api/ask", new { question = new string('q', 2000) });

        string[] logs;
        lock (api.LogMessages)
        {
            logs = [.. api.LogMessages];
        }

        Assert.NotEmpty(logs);
        Assert.DoesNotContain(logs, l => l.Contains("DOCMARKER-9981") || l.Contains("QUESTIONMARKER-7742"));
    }

    [Theory]
    [InlineData("Unknown", "Unsupported Ai:Provider")]
    public void Invalid_provider_configuration_fails_at_startup(string provider, string expectedMessage)
    {
        using var api = new TestApi(new() { ["Ai:Provider"] = provider });

        var error = Assert.Throws<InvalidOperationException>(() => api.CreateClient());

        Assert.Contains(expectedMessage, error.Message);
    }

    [Theory]
    [InlineData("Ollama:BaseUrl", "not-a-url", "Ollama:BaseUrl")]
    [InlineData("Ollama:BaseUrl", "ftp://127.0.0.1:11434", "Ollama:BaseUrl")]
    [InlineData("Ollama:AnswerModel", "", "AnswerModel")]
    [InlineData("Ollama:TimeoutSeconds", "0", "TimeoutSeconds")]
    public void Invalid_ollama_options_fail_at_startup_instead_of_at_the_first_request(string key, string value, string expectedMessage)
    {
        using var api = new TestApi(new() { ["Ai:Provider"] = "Ollama", [key] = value });

        var error = Assert.Throws<InvalidOperationException>(() => api.CreateClient());

        Assert.Contains(expectedMessage, error.Message);
    }

    [Fact]
    public void The_ollama_provider_wires_the_ollama_adapters_behind_the_same_ports()
    {
        using var api = new TestApi(new() { ["Ai:Provider"] = "ollama" });
        api.CreateClient();

        Assert.Equal("ollama", api.Services.GetRequiredService<IAnswerGenerator>().ProviderName);
        Assert.Equal("ollama:nomic-embed-text", api.Services.GetRequiredService<IEmbeddingGenerator>().ModelId);
    }

    private sealed class FailingAnswerGenerator(bool throttling) : IAnswerGenerator
    {
        public string ProviderName => "failing";

        public Task<string> GenerateAsync(string question, IReadOnlyList<ContextPassage> passages, CancellationToken cancellationToken) =>
            throw new AiProviderException("provider failed", throttling);
    }

    private sealed class ExplodingAnswerGenerator : IAnswerGenerator
    {
        public string ProviderName => "exploding";

        public Task<string> GenerateAsync(string question, IReadOnlyList<ContextPassage> passages, CancellationToken cancellationToken) =>
            throw new InvalidOperationException("INTERNAL-SECRET-DETAIL");
    }
}
