using GenAiDocsAssistant.Application;
using GenAiDocsAssistant.Domain.Errors;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace GenAiDocsAssistant.Api;

/// <summary>Maps domain/application/framework exceptions to RFC 7807 ProblemDetails. Unknown exceptions fall through to a generic 500.</summary>
public sealed class ApiExceptionHandler(IProblemDetailsService problems, ILogger<ApiExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext context, Exception exception, CancellationToken cancellationToken)
    {
        var (status, title) = exception switch
        {
            DocumentNotFoundException => (StatusCodes.Status404NotFound, "Document not found"),
            DuplicateDocumentTitleException => (StatusCodes.Status409Conflict, "Document title already exists"),
            DomainException => (StatusCodes.Status400BadRequest, "Invalid request"),
            AiProviderException { IsThrottling: true } => (StatusCodes.Status429TooManyRequests, "The AI provider is throttling requests"),
            AiProviderException => (StatusCodes.Status503ServiceUnavailable, "The AI provider is unavailable"),
            BadHttpRequestException bad => (bad.StatusCode, bad.StatusCode == StatusCodes.Status413PayloadTooLarge ? "Request body too large" : "Malformed request"),
            _ => (0, string.Empty),
        };

        if (status == 0)
        {
            return false;
        }

        if (status >= 500)
        {
            logger.LogError(exception, "Request failed with {Status}", status);
        }
        else
        {
            logger.LogWarning("Request rejected with {Status}: {ExceptionType}", status, exception.GetType().Name);
        }

        context.Response.StatusCode = status;
        // Domain, provider and not-found messages are constant texts that never include content; framework messages are not echoed.
        var detail = exception is BadHttpRequestException ? null : exception.Message;
        return await problems.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = context,
            Exception = exception,
            ProblemDetails = new ProblemDetails { Status = status, Title = title, Detail = detail },
        });
    }
}
