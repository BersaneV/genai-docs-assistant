using System.Text.Json;
using GenAiDocsAssistant.Application;
using GenAiDocsAssistant.Application.Models;
using GenAiDocsAssistant.Application.Ports;

namespace GenAiDocsAssistant.Infrastructure.Ollama;

/// <summary>Grounded answers through POST /api/chat (non-streaming, temperature from the options, bounded output).</summary>
public sealed class OllamaAnswerGenerator(OllamaClient client, OllamaOptions options) : IAnswerGenerator
{
    public string ProviderName => "ollama";

    public async Task<string> GenerateAsync(string question, IReadOnlyList<ContextPassage> passages, CancellationToken cancellationToken)
    {
        var request = new
        {
            model = options.AnswerModel,
            stream = false,
            messages = new[]
            {
                new { role = "system", content = OllamaPrompt.System },
                new { role = "user", content = OllamaPrompt.BuildUserMessage(question, passages) },
            },
            options = new { temperature = options.Temperature, num_predict = options.MaxOutputTokens },
        };

        using var json = await client.PostAsync("api/chat", request, "answer generation", cancellationToken);
        string? text;
        try
        {
            text = json.RootElement.GetProperty("message").GetProperty("content").GetString();
        }
        catch (Exception ex) when (ex is JsonException or KeyNotFoundException or InvalidOperationException)
        {
            throw new AiProviderException("Ollama chat response had an unexpected format.", inner: ex);
        }

        return string.IsNullOrWhiteSpace(text) ? throw new AiProviderException("Ollama returned an empty answer.") : text.Trim();
    }
}
