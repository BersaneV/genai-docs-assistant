using System.Net;
using GenAiDocsAssistant.Application;
using GenAiDocsAssistant.Infrastructure.Ollama;

namespace GenAiDocsAssistant.Infrastructure.Tests.Ollama;

public class OllamaEmbeddingGeneratorTests
{
    private static (OllamaEmbeddingGenerator Generator, FakeOllamaServer Server) Build(Func<int, HttpResponseMessage> reply, OllamaOptions? options = null)
    {
        var server = new FakeOllamaServer(reply);
        options ??= FakeOllamaServer.FastOptions();
        return (new OllamaEmbeddingGenerator(server.CreateClient(options), options), server);
    }

    [Fact]
    public async Task Posts_to_api_embed_with_the_model_and_parses_the_vector_with_its_model_id()
    {
        var (generator, server) = Build(_ => FakeOllamaServer.Json("""{"model":"nomic-embed-text","embeddings":[[0.5,-0.25,1.0]]}"""));

        var vector = await generator.EmbedAsync("hello", default);

        var request = Assert.Single(server.Requests);
        Assert.Equal("http://127.0.0.1:11434/api/embed", request.Uri.AbsoluteUri);
        using var body = server.LastBody();
        Assert.Equal("nomic-embed-text", body.RootElement.GetProperty("model").GetString());
        Assert.Equal("hello", body.RootElement.GetProperty("input").GetString());
        Assert.Equal([0.5f, -0.25f, 1.0f], vector.Values.ToArray());
        Assert.Equal("ollama:nomic-embed-text", vector.ModelId);
    }

    [Fact]
    public async Task The_dimension_comes_from_the_model_and_the_model_name_from_the_options()
    {
        var options = FakeOllamaServer.FastOptions(o => new OllamaOptions { EmbeddingModel = "other-embedder", RetryDelayMilliseconds = 0 });
        var (generator, _) = Build(_ => FakeOllamaServer.Json("""{"embeddings":[[1,2,3,4,5]]}"""), options);

        var vector = await generator.EmbedAsync("x", default);

        Assert.Equal(5, vector.Dimension);
        Assert.Equal("ollama:other-embedder", vector.ModelId);
        Assert.Equal("ollama:other-embedder", generator.ModelId);
    }

    [Theory]
    [InlineData("""{"other":[1]}""")]
    [InlineData("""{"embeddings":[]}""")]
    [InlineData("""{"embeddings":[[]]}""")]
    [InlineData("""{"embeddings":[["a"]]}""")]
    [InlineData("""{"embeddings":"x"}""")]
    [InlineData("""[1,2]""")]
    public async Task Unexpected_response_shapes_become_provider_errors(string json)
    {
        var (generator, _) = Build(_ => FakeOllamaServer.Json(json));

        await Assert.ThrowsAsync<AiProviderException>(() => generator.EmbedAsync("x", default));
    }

    [Fact]
    public async Task A_body_that_is_not_json_becomes_a_provider_error()
    {
        var (generator, _) = Build(_ => FakeOllamaServer.Json("not json"));

        await Assert.ThrowsAsync<AiProviderException>(() => generator.EmbedAsync("x", default));
    }

    [Fact]
    public async Task A_missing_model_is_reported_with_a_hint_and_is_not_retried()
    {
        var (generator, server) = Build(_ => FakeOllamaServer.Json("""{"error":"model \"x\" not found, try pulling it first"}""", HttpStatusCode.NotFound));

        var error = await Assert.ThrowsAsync<AiProviderException>(() => generator.EmbedAsync("SECRET-INPUT", default));

        Assert.Contains("404", error.Message);
        Assert.Contains("pulled", error.Message);
        Assert.DoesNotContain("SECRET-INPUT", error.Message);
        Assert.Single(server.Requests);
    }

    [Fact]
    public async Task Caller_cancellation_is_not_converted_into_a_provider_error()
    {
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();
        var (generator, _) = Build(_ => FakeOllamaServer.Json("""{"embeddings":[[1]]}"""));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => generator.EmbedAsync("x", cts.Token));
    }
}
