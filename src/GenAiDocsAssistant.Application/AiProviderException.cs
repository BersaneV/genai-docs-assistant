namespace GenAiDocsAssistant.Application;

/// <summary>A generative-AI provider failed or is unavailable (timeout, throttling, service error, guardrail).</summary>
public sealed class AiProviderException(string message, bool isThrottling = false, Exception? inner = null)
    : Exception(message, inner)
{
    public bool IsThrottling { get; } = isThrottling;
}
