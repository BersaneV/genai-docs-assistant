using GenAiDocsAssistant.Api.Configuration;
using GenAiDocsAssistant.Api.Contracts;
using GenAiDocsAssistant.Api.Validation;
using GenAiDocsAssistant.Application.UseCases;

namespace GenAiDocsAssistant.Api.Endpoints;

public static class AiEndpoints
{
    public const string RateLimitPolicy = "ai";

    public static RouteGroupBuilder MapAiEndpoints(this RouteGroupBuilder api)
    {
        api.MapPost("/ask", async (AskRequest? request, AskQuestionUseCase ask, RagOptions rag, CancellationToken ct) =>
        {
            var errors = RequestValidator.Validate(request);
            if (errors.Count > 0)
            {
                return Results.ValidationProblem(errors);
            }

            var result = await ask.ExecuteAsync(request!.Question!, request.TopK ?? rag.DefaultTopK, ct);
            return Results.Ok(new AskResponse(
                result.Answer,
                result.Provider,
                result.Citations.Select(c => new CitationResponse(c.DocumentId, c.Title, c.ChunkIndex, c.Snippet, c.Score)).ToList()));
        }).WithTags("Ask").RequireRateLimiting(RateLimitPolicy);

        api.MapPost("/evaluations/run", async (RunEvaluationUseCase evaluation, RagOptions rag, CancellationToken ct) =>
        {
            var report = await evaluation.ExecuteAsync(rag.DefaultTopK, ct);
            return Results.Ok(new EvaluationResponse(
                report.Total,
                report.K,
                report.PositiveTotal,
                report.NegativeTotal,
                report.HitAtK,
                report.HitRate,
                report.HitAt1,
                report.HitRateAt1,
                report.Mrr,
                report.CitedRate,
                report.CorrectRefusals,
                report.RefusalRate,
                report.Cases.Select(c => new EvaluationCaseResponse(
                    c.Question, c.ExpectedDocument, c.ExpectRefusal, c.RetrievedDocuments, c.Hit, c.Rank, c.Refused, c.Cited, c.Answer)).ToList()));
        }).WithTags("Evaluation").RequireRateLimiting(RateLimitPolicy);

        return api;
    }
}
