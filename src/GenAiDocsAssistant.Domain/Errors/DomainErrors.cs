namespace GenAiDocsAssistant.Domain.Errors;

/// <summary>Base type for business-rule violations. The Api maps it to a 400 ProblemDetails.</summary>
public class DomainException(string message) : Exception(message);

public sealed class DocumentNotFoundException(Guid id)
    : DomainException($"Document '{id}' was not found.")
{
    public Guid DocumentId { get; } = id;
}

/// <summary>Another document already has this title (compared ignoring case and surrounding spaces). The Api maps it to 409.</summary>
public sealed class DuplicateDocumentTitleException()
    : DomainException("A document with this title already exists.");

/// <summary>The content has no indexable text (blank or whitespace only).</summary>
public sealed class EmptyDocumentException()
    : DomainException("The document content has no indexable text.");
