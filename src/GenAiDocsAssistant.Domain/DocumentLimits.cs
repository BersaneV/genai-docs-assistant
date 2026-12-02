namespace GenAiDocsAssistant.Domain;

/// <summary>Size limits of a document; the Api validates against them at the border.</summary>
public static class DocumentLimits
{
    public const int MaxTitleLength = 200;

    // Bounds the number of embedding calls per ingestion (about 150 chunks with the default chunking).
    public const int MaxContentLength = 100_000;
}
