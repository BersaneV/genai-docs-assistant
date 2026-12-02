using System.Text;
using System.Text.Json;
using Amazon.BedrockRuntime.Model;
using GenAiDocsAssistant.Application;
using GenAiDocsAssistant.Infrastructure.Bedrock;

namespace GenAiDocsAssistant.Infrastructure.Tests.Bedrock;

// These tests use a fake client. Nothing here proves behaviour against the real Amazon Bedrock service.
public class BedrockEmbeddingGeneratorTests
{
    private static readonly BedrockOptions Options = new() { Region = "us-east-1", AnswerModelId = "m", EmbeddingDimensions = 3 };

    private static InvokeModelResponse Reply(string json) => new() { Body = new MemoryStream(Encoding.UTF8.GetBytes(json)) };

    private static (BedrockEmbeddingGenerator Generator, FakeBedrockRuntime Fake) Build(Func<InvokeModelRequest, InvokeModelResponse> reply)
    {
        var fake = FakeBedrockRuntime.Create();
        fake.OnInvokeModel = reply;
        return (new BedrockEmbeddingGenerator(fake.Client, Options), fake);
    }

    [Fact]
    public async Task Sends_a_titan_v2_request_and_parses_the_embedding()
    {
        var (generator, fake) = Build(_ => Reply("""{"embedding":[0.5,-0.25,1.0],"inputTextTokenCount":4}"""));

        var vector = await generator.EmbedAsync("hello", default);

        var request = Assert.Single(fake.InvokeRequests);
        Assert.Equal("amazon.titan-embed-text-v2:0", request.ModelId);
        Assert.Equal("application/json", request.ContentType);
        using var body = JsonDocument.Parse(request.Body.ToArray());
        Assert.Equal("hello", body.RootElement.GetProperty("inputText").GetString());
        Assert.Equal(3, body.RootElement.GetProperty("dimensions").GetInt32());
        Assert.True(body.RootElement.GetProperty("normalize").GetBoolean());
        Assert.Equal([0.5f, -0.25f, 1.0f], vector.Values.ToArray());
        Assert.Equal("bedrock:amazon.titan-embed-text-v2:0:3", vector.ModelId);
    }

    [Fact]
    public async Task Throttling_is_reported_as_a_throttled_provider_error()
    {
        var (generator, _) = Build(_ => throw new ThrottlingException("Too many requests"));

        var error = await Assert.ThrowsAsync<AiProviderException>(() => generator.EmbedAsync("x", default));

        Assert.True(error.IsThrottling);
    }

    [Fact]
    public async Task Service_errors_become_provider_errors_without_leaking_the_input()
    {
        var (generator, _) = Build(_ => throw new AccessDeniedException("denied for SECRET-INPUT") { ErrorCode = "AccessDeniedException" });

        var error = await Assert.ThrowsAsync<AiProviderException>(() => generator.EmbedAsync("SECRET-INPUT", default));

        Assert.False(error.IsThrottling);
        Assert.Contains("AccessDeniedException", error.Message);
        Assert.DoesNotContain("SECRET-INPUT", error.Message);
    }

    [Fact]
    public async Task Timeouts_become_provider_errors()
    {
        var (generator, _) = Build(_ => throw new ModelTimeoutException("timeout"));

        await Assert.ThrowsAsync<AiProviderException>(() => generator.EmbedAsync("x", default));
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("""{"other":[1]}""")]
    [InlineData("""{"embedding":[]}""")]
    [InlineData("""{"embedding":["a"]}""")]
    [InlineData("""{"embedding":[1.0,2.0]}""")] // 2 values, 3 configured
    public async Task Unexpected_response_shapes_become_provider_errors(string json)
    {
        var (generator, _) = Build(_ => Reply(json));

        await Assert.ThrowsAsync<AiProviderException>(() => generator.EmbedAsync("x", default));
    }

    [Fact]
    public async Task Caller_cancellation_is_not_converted_into_a_provider_error()
    {
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();
        var (generator, _) = Build(_ => throw new OperationCanceledException(cts.Token));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => generator.EmbedAsync("x", cts.Token));
    }
}
