using GenAiDocsAssistant.Api.Contracts;
using GenAiDocsAssistant.Api.Validation;
using GenAiDocsAssistant.Application.UseCases;

namespace GenAiDocsAssistant.Api.Endpoints;

public static class DocumentEndpoints
{
    public static RouteGroupBuilder MapDocumentEndpoints(this RouteGroupBuilder api)
    {
        var documents = api.MapGroup("/documents").WithTags("Documents");

        documents.MapPost("/", async (IngestDocumentRequest? request, IngestDocumentUseCase ingest, CancellationToken ct) =>
        {
            var errors = RequestValidator.Validate(request);
            if (errors.Count > 0)
            {
                return Results.ValidationProblem(errors);
            }

            var document = await ingest.ExecuteAsync(request!.Title!, request.Content!, ct);
            return Results.Json(new DocumentCreatedResponse(document.Id, document.Title, document.ChunkCount), statusCode: StatusCodes.Status201Created);
        });

        documents.MapGet("/", async (ListDocumentsUseCase list, CancellationToken ct) =>
        {
            var items = await list.ExecuteAsync(ct);
            return Results.Ok(items.Select(d => new DocumentResponse(d.Id, d.Title, d.ChunkCount, d.CreatedAt)));
        });

        documents.MapDelete("/{id:guid}", async (Guid id, DeleteDocumentUseCase delete, CancellationToken ct) =>
        {
            await delete.ExecuteAsync(id, ct);
            return Results.NoContent();
        });

        return api;
    }
}
