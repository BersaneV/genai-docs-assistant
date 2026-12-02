using GenAiDocsAssistant.Application.Models;

namespace GenAiDocsAssistant.Application.Ports;

public interface IEvaluationDatasetSource
{
    Task<IReadOnlyList<EvaluationCase>> LoadAsync(CancellationToken cancellationToken);
}
