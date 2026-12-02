using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using GenAiDocsAssistant.Application;
using Microsoft.Extensions.Logging;

namespace GenAiDocsAssistant.Infrastructure.Ollama;

/// <summary>
/// POSTs JSON to the Ollama REST API with a per-attempt timeout and a limited number of retries, and translates
/// every failure into <see cref="AiProviderException"/>. Messages and logs carry the operation and the HTTP status
/// only: never the prompt, the document text or the response body.
/// </summary>
public sealed class OllamaClient(HttpClient http, OllamaOptions options, ILogger<OllamaClient> logger)
{
    /// <summary>The caller owns (and must dispose) the returned document.</summary>
    public async Task<JsonDocument> PostAsync(string path, object body, string operation, CancellationToken cancellationToken)
    {
        var uri = new Uri(options.BaseUri, path);
        AiProviderException? last = null;

        for (var attempt = 0; attempt <= options.MaxRetries; attempt++)
        {
            if (attempt > 0)
            {
                await Task.Delay(options.RetryDelayMilliseconds * attempt, cancellationToken);
            }

            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(TimeSpan.FromSeconds(options.TimeoutSeconds));
            try
            {
                using var response = await http.PostAsJsonAsync(uri, body, timeout.Token);
                if (response.IsSuccessStatusCode)
                {
                    return await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync(timeout.Token), cancellationToken: timeout.Token);
                }

                var status = (int)response.StatusCode;
                var throttled = response.StatusCode == HttpStatusCode.TooManyRequests;
                last = new AiProviderException(
                    status == 404
                        ? $"Ollama {operation} failed (HTTP 404). Check that the model is pulled."
                        : $"Ollama {operation} failed (HTTP {status}).",
                    throttled);
                if (!throttled && status < 500)
                {
                    throw last; // 4xx other than 429: retrying cannot help
                }

                logger.LogWarning("Ollama {Operation} attempt {Attempt} returned HTTP {Status}", operation, attempt + 1, status);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw; // the caller gave up; not a provider failure
            }
            catch (OperationCanceledException ex)
            {
                last = new AiProviderException($"Ollama {operation} timed out after {options.TimeoutSeconds}s.", inner: ex);
                logger.LogWarning("Ollama {Operation} attempt {Attempt} timed out", operation, attempt + 1);
            }
            catch (HttpRequestException ex)
            {
                last = new AiProviderException($"Ollama {operation} could not reach the server.", inner: ex);
                logger.LogWarning("Ollama {Operation} attempt {Attempt} could not reach the server", operation, attempt + 1);
            }
            catch (JsonException ex)
            {
                throw new AiProviderException($"Ollama {operation} returned a response that is not valid JSON.", inner: ex);
            }
        }

        throw last!;
    }
}
