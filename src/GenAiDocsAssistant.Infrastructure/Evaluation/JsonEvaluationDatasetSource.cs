using System.Text.Json;
using GenAiDocsAssistant.Application.Models;
using GenAiDocsAssistant.Application.Ports;

namespace GenAiDocsAssistant.Infrastructure.Evaluation;

/// <summary>
/// Reads the evaluation dataset: a JSON array of { "question": "...", "expectedDocument": "..." } (positive case) or
/// { "question": "...", "expectRefusal": true } (negative case: out of scope, no expected document).
/// </summary>
public sealed class JsonEvaluationDatasetSource(string path) : IEvaluationDatasetSource
{
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

    public async Task<IReadOnlyList<EvaluationCase>> LoadAsync(CancellationToken cancellationToken)
    {
        await using var stream = File.OpenRead(path);
        var cases = await JsonSerializer.DeserializeAsync<List<EvaluationCase>>(stream, JsonOptions, cancellationToken)
                    ?? throw new InvalidDataException($"Evaluation dataset '{path}' is empty.");

        if (cases.Any(c => string.IsNullOrWhiteSpace(c.Question)
                           || (c.ExpectRefusal ? c.ExpectedDocument is not null : string.IsNullOrWhiteSpace(c.ExpectedDocument))))
        {
            throw new InvalidDataException(
                $"Evaluation dataset '{path}' has an invalid case: each needs a question and either expectedDocument or expectRefusal=true (not both).");
        }

        return cases;
    }
}
