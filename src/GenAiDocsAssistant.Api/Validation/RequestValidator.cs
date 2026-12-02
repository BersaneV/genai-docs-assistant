using GenAiDocsAssistant.Api.Contracts;
using GenAiDocsAssistant.Application.UseCases;
using GenAiDocsAssistant.Domain;

namespace GenAiDocsAssistant.Api.Validation;

/// <summary>Border validation: returns field-level errors (empty when the request is valid).</summary>
public static class RequestValidator
{
    public const int MaxQuestionLength = 1000;

    public static Dictionary<string, string[]> Validate(IngestDocumentRequest? request)
    {
        var errors = new Dictionary<string, string[]>();
        if (request is null)
        {
            errors["body"] = ["A JSON body is required."];
            return errors;
        }

        if (string.IsNullOrWhiteSpace(request.Title))
        {
            errors["title"] = ["Title is required."];
        }
        else if (request.Title.Trim().Length > DocumentLimits.MaxTitleLength)
        {
            errors["title"] = [$"Title must have at most {DocumentLimits.MaxTitleLength} characters."];
        }

        if (string.IsNullOrWhiteSpace(request.Content))
        {
            errors["content"] = ["Content is required."];
        }
        else if (request.Content.Length > DocumentLimits.MaxContentLength)
        {
            errors["content"] = [$"Content must have at most {DocumentLimits.MaxContentLength} characters."];
        }

        return errors;
    }

    public static Dictionary<string, string[]> Validate(AskRequest? request)
    {
        var errors = new Dictionary<string, string[]>();
        if (request is null)
        {
            errors["body"] = ["A JSON body is required."];
            return errors;
        }

        if (string.IsNullOrWhiteSpace(request.Question))
        {
            errors["question"] = ["Question is required."];
        }
        else if (request.Question.Length > MaxQuestionLength)
        {
            errors["question"] = [$"Question must have at most {MaxQuestionLength} characters."];
        }

        if (request.TopK is < 1 or > AskQuestionUseCase.MaxTopK)
        {
            errors["topK"] = [$"topK must be between 1 and {AskQuestionUseCase.MaxTopK}."];
        }

        return errors;
    }
}
