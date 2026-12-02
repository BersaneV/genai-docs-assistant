using Amazon.BedrockRuntime.Model;
using Amazon.Runtime;
using GenAiDocsAssistant.Application;

namespace GenAiDocsAssistant.Infrastructure.Bedrock;

/// <summary>Translates AWS SDK failures into <see cref="AiProviderException"/> without echoing prompts or documents.</summary>
internal static class BedrockErrors
{
    public static async Task<T> CallAsync<T>(Func<Task<T>> call, string operation, CancellationToken cancellationToken)
    {
        try
        {
            return await call();
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw; // the caller gave up; not a provider failure
        }
        catch (Exception ex) when (ex is ThrottlingException or ServiceQuotaExceededException)
        {
            throw new AiProviderException($"Bedrock {operation} was throttled. Retry later.", isThrottling: true, ex);
        }
        catch (Exception ex) when (ex is ModelTimeoutException or OperationCanceledException)
        {
            throw new AiProviderException($"Bedrock {operation} timed out.", inner: ex);
        }
        catch (AmazonServiceException ex)
        {
            throw new AiProviderException($"Bedrock {operation} failed ({ex.ErrorCode ?? ex.GetType().Name}).", inner: ex);
        }
        catch (Exception ex) when (ex is AmazonClientException or HttpRequestException)
        {
            throw new AiProviderException($"Bedrock {operation} could not reach the service.", inner: ex);
        }
    }
}
