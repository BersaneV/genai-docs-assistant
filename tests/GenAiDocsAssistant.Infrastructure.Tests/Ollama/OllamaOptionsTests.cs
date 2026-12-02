using GenAiDocsAssistant.Infrastructure.Ollama;

namespace GenAiDocsAssistant.Infrastructure.Tests.Ollama;

public class OllamaOptionsTests
{
    [Fact]
    public void Defaults_are_valid_and_point_to_the_local_loopback_server()
    {
        var options = new OllamaOptions();

        options.Validate();

        Assert.Equal("http://127.0.0.1:11434", options.BaseUrl);
        Assert.Equal("nomic-embed-text", options.EmbeddingModel);
        Assert.Equal("qwen2.5:1.5b", options.AnswerModel);
        Assert.Equal(0f, options.Temperature);
    }

    [Theory]
    [InlineData("")]
    [InlineData("localhost:11434")]
    [InlineData("/relative")]
    [InlineData("ftp://127.0.0.1")]
    [InlineData("file:///tmp/x")]
    public void Base_url_must_be_an_absolute_http_or_https_url(string url)
    {
        Assert.Throws<InvalidOperationException>(() => new OllamaOptions { BaseUrl = url }.Validate());
    }

    [Theory]
    [InlineData("http://ollama:11434")]
    [InlineData("https://ollama.internal/prefix/")]
    public void Valid_base_urls_pass_and_resolve_endpoints_under_any_prefix(string url)
    {
        var options = new OllamaOptions { BaseUrl = url };

        options.Validate();

        Assert.EndsWith("api/embed", new Uri(options.BaseUri, "api/embed").AbsoluteUri);
        if (url.Contains("prefix", StringComparison.Ordinal))
        {
            Assert.Equal("https://ollama.internal/prefix/api/embed", new Uri(options.BaseUri, "api/embed").AbsoluteUri);
        }
    }

    [Fact]
    public void Models_must_not_be_blank()
    {
        Assert.Throws<InvalidOperationException>(() => new OllamaOptions { EmbeddingModel = " " }.Validate());
        Assert.Throws<InvalidOperationException>(() => new OllamaOptions { AnswerModel = "" }.Validate());
    }

    [Theory]
    [InlineData(0, 2, 512, 0f)]
    [InlineData(30, -1, 512, 0f)]
    [InlineData(30, 11, 512, 0f)]
    [InlineData(30, 2, 0, 0f)]
    [InlineData(30, 2, 512, -0.1f)]
    [InlineData(30, 2, 512, 2.5f)]
    public void Limits_are_checked(int timeout, int retries, int tokens, float temperature)
    {
        var options = new OllamaOptions { TimeoutSeconds = timeout, MaxRetries = retries, MaxOutputTokens = tokens, Temperature = temperature };

        Assert.Throws<InvalidOperationException>(() => options.Validate());
    }
}
