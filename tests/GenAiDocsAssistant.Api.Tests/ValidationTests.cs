using System.Net;
using System.Net.Http.Json;
using System.Text;
using GenAiDocsAssistant.Domain;

namespace GenAiDocsAssistant.Api.Tests;

public sealed class ValidationTests : IDisposable
{
    private readonly TestApi _api = new();

    public void Dispose() => _api.Dispose();

    public static TheoryData<object?, string> InvalidDocuments() => new()
    {
        { new { content = "text" }, "title" },
        { new { title = "  ", content = "text" }, "title" },
        { new { title = new string('t', DocumentLimits.MaxTitleLength + 1), content = "text" }, "title" },
        { new { title = "T" }, "content" },
        { new { title = "T", content = "   " }, "content" },
        { new { title = "T", content = new string('c', DocumentLimits.MaxContentLength + 1) }, "content" },
    };

    [Theory]
    [MemberData(nameof(InvalidDocuments))]
    public async Task Invalid_documents_are_rejected_with_field_errors(object? body, string field)
    {
        var response = await _api.CreateClient().PostAsJsonAsync("/api/documents", body);

        var problem = await ProblemAssert.IsProblemAsync(response, HttpStatusCode.BadRequest);
        Assert.True(problem.GetProperty("errors").TryGetProperty(field, out _), $"expected an error for '{field}'");
    }

    public static TheoryData<object?, string> InvalidQuestions() => new()
    {
        { new { }, "question" },
        { new { question = "" }, "question" },
        { new { question = new string('q', 1001) }, "question" },
        { new { question = "ok", topK = 0 }, "topK" },
        { new { question = "ok", topK = 11 }, "topK" },
        { new { question = "ok", topK = -3 }, "topK" },
    };

    [Theory]
    [MemberData(nameof(InvalidQuestions))]
    public async Task Invalid_questions_are_rejected_with_field_errors(object? body, string field)
    {
        var response = await _api.CreateClient().PostAsJsonAsync("/api/ask", body);

        var problem = await ProblemAssert.IsProblemAsync(response, HttpStatusCode.BadRequest);
        Assert.True(problem.GetProperty("errors").TryGetProperty(field, out _), $"expected an error for '{field}'");
    }

    [Theory]
    [InlineData("/api/documents")]
    [InlineData("/api/ask")]
    public async Task Missing_body_is_a_400_problem(string url)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, url) { Content = new StringContent(string.Empty, Encoding.UTF8, "application/json") };

        var response = await _api.CreateClient().SendAsync(request);

        await ProblemAssert.IsProblemAsync(response, HttpStatusCode.BadRequest);
    }

    [Theory]
    [InlineData("/api/documents")]
    [InlineData("/api/ask")]
    public async Task Malformed_json_is_a_400_problem(string url)
    {
        var response = await _api.CreateClient().PostAsync(url, new StringContent("{not json", Encoding.UTF8, "application/json"));

        await ProblemAssert.IsProblemAsync(response, HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Boundary_values_are_accepted()
    {
        var client = _api.CreateClient();

        var doc = await client.PostAsJsonAsync("/api/documents", new { title = new string('t', DocumentLimits.MaxTitleLength), content = "word " });
        Assert.Equal(HttpStatusCode.Created, doc.StatusCode);
        foreach (var topK in new[] { 1, 10 })
        {
            var ask = await client.PostAsJsonAsync("/api/ask", new { question = "word", topK });
            Assert.Equal(HttpStatusCode.OK, ask.StatusCode);
        }
    }

    [Fact]
    public async Task Whitespace_only_markup_content_that_chunks_to_nothing_is_rejected()
    {
        var response = await _api.CreateClient().PostAsJsonAsync("/api/documents", new { title = "T", content = "\n\n   \n" });

        var problem = await ProblemAssert.IsProblemAsync(response, HttpStatusCode.BadRequest);
        Assert.True(problem.GetProperty("errors").TryGetProperty("content", out _));
    }
}
