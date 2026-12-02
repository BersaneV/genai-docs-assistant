using System.Text.Json;
using GenAiDocsAssistant.Application.Models;
using GenAiDocsAssistant.Application.Ports;

namespace GenAiDocsAssistant.Infrastructure.Evaluation;

/// <summary>Reads the evaluation dataset: a JSON array of { "question": "...", "expectedDocument": "..." }.</summary>
public sealed class JsonEvaluationDatasetSource(string path) : IEvaluationDatasetSource
{
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

    public async Task<IReadOnlyList<EvaluationCase>> LoadAsync(CancellationToken cancellationToken)
    {
        await using var stream = File.OpenRead(path);
        var cases = await JsonSerializer.DeserializeAsync<List<EvaluationCase>>(stream, JsonOptions, cancellationToken)
                    ?? throw new InvalidDataException($"Evaluation dataset '{path}' is empty.");

        if (cases.Any(c => string.IsNullOrWhiteSpace(c.Question) || string.IsNullOrWhiteSpace(c.ExpectedDocument)))
        {
            throw new InvalidDataException($"Evaluation dataset '{path}' has a case without question or expectedDocument.");
        }

        return cases;
    }
}
