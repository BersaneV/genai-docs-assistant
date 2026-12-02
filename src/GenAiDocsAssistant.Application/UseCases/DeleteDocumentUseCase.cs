using GenAiDocsAssistant.Application.Ports;
using GenAiDocsAssistant.Domain.Errors;
using Microsoft.Extensions.Logging;

namespace GenAiDocsAssistant.Application.UseCases;

public sealed class DeleteDocumentUseCase(IDocumentRepository repository, ILogger<DeleteDocumentUseCase> logger)
{
    public async Task ExecuteAsync(Guid id, CancellationToken cancellationToken)
    {
        if (!await repository.DeleteAsync(id, cancellationToken))
        {
            throw new DocumentNotFoundException(id);
        }

        logger.LogInformation("Deleted document {DocumentId}", id);
    }
}
