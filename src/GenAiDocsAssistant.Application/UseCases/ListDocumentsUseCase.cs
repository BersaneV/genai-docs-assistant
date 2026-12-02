using GenAiDocsAssistant.Application.Ports;
using GenAiDocsAssistant.Domain;

namespace GenAiDocsAssistant.Application.UseCases;

public sealed class ListDocumentsUseCase(IDocumentRepository repository)
{
    public Task<IReadOnlyList<Document>> ExecuteAsync(CancellationToken cancellationToken) =>
        repository.ListAsync(cancellationToken);
}
