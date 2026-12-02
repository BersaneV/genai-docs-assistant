using System.Net;
using System.Text;
using System.Text.Json;
using GenAiDocsAssistant.Infrastructure.Ollama;
using Microsoft.Extensions.Logging;

namespace GenAiDocsAssistant.Infrastructure.Tests.Ollama;

/// <summary>HttpMessageHandler that records requests and answers from a script; no network involved.</summary>
public sealed class FakeOllamaServer : HttpMessageHandler
{
    public delegate Task<HttpResponseMessage> Responder(int call, HttpRequestMessage request, CancellationToken cancellationToken);

    private readonly Responder _responder;

    public FakeOllamaServer(Responder responder) => _responder = responder;

    public FakeOllamaServer(Func<int, HttpResponseMessage> respond)
        : this((call, _, _) => Task.FromResult(respond(call)))
    {
    }

    public List<(Uri Uri, string Body)> Requests { get; } = [];

    public List<string> Logs { get; } = [];

    public static HttpResponseMessage Json(string json, HttpStatusCode status = HttpStatusCode.OK) =>
        new(status) { Content = new StringContent(json, Encoding.UTF8, "application/json") };

    public static OllamaOptions FastOptions(Func<OllamaOptions, OllamaOptions>? tweak = null)
    {
        var options = new OllamaOptions { RetryDelayMilliseconds = 0, MaxRetries = 2, TimeoutSeconds = 5 };
        return tweak?.Invoke(options) ?? options;
    }

    public OllamaClient CreateClient(OllamaOptions options) =>
        new(new HttpClient(this) { Timeout = Timeout.InfiniteTimeSpan }, options, new ListLogger<OllamaClient>(Logs));

    public JsonDocument LastBody() => JsonDocument.Parse(Requests[^1].Body);

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var body = request.Content is null ? string.Empty : await request.Content.ReadAsStringAsync(cancellationToken);
        int call;
        lock (Requests)
        {
            Requests.Add((request.RequestUri!, body));
            call = Requests.Count;
        }

        return await _responder(call, request, cancellationToken);
    }

    private sealed class ListLogger<T>(List<string> sink) : ILogger<T>
    {
        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
            sink.Add(formatter(state, exception) + (exception?.ToString() ?? string.Empty));
    }
}
