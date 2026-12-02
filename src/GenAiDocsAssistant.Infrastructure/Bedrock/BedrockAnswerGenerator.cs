using Amazon.BedrockRuntime;
using Amazon.BedrockRuntime.Model;
using GenAiDocsAssistant.Application;
using GenAiDocsAssistant.Application.Models;
using GenAiDocsAssistant.Application.Ports;

namespace GenAiDocsAssistant.Infrastructure.Bedrock;

/// <summary>
/// Grounded answers through the Converse API, with an optional Guardrail.
/// Not exercised against the real AWS service in this repository: covered by unit tests with a fake client only.
/// </summary>
public sealed class BedrockAnswerGenerator(IAmazonBedrockRuntime client, BedrockOptions options) : IAnswerGenerator
{
    public string ProviderName => "bedrock";

    public async Task<string> GenerateAsync(string question, IReadOnlyList<ContextPassage> passages, CancellationToken cancellationToken)
    {
        var request = new ConverseRequest
        {
            ModelId = options.AnswerModelId,
            System = [new SystemContentBlock { Text = BedrockPrompt.System }],
            Messages =
            [
                new Message
                {
                    Role = ConversationRole.User,
                    Content = [new ContentBlock { Text = BedrockPrompt.BuildUserMessage(question, passages) }],
                },
            ],
            InferenceConfig = new InferenceConfiguration { MaxTokens = options.MaxOutputTokens, Temperature = options.Temperature },
        };

        if (options.UseGuardrail)
        {
            request.GuardrailConfig = new GuardrailConfiguration
            {
                GuardrailIdentifier = options.GuardrailId,
                GuardrailVersion = options.GuardrailVersion,
            };
        }

        var response = await BedrockErrors.CallAsync(() => client.ConverseAsync(request, cancellationToken), "answer generation", cancellationToken);

        var text = response.Output?.Message?.Content?.FirstOrDefault(b => !string.IsNullOrWhiteSpace(b.Text))?.Text;
        return string.IsNullOrWhiteSpace(text)
            ? throw new AiProviderException("Bedrock returned an empty answer.")
            : text.Trim();
    }
}
