using GenAiDocsAssistant.Domain.Chunking;
using GenAiDocsAssistant.Domain.Errors;

namespace GenAiDocsAssistant.Domain.Tests;

public class TextChunkerTests
{
    private static TextChunker Chunker(int max = 200, int overlap = 40) => new(new ChunkingOptions(max, overlap));

    private static string Sentences(int count) =>
        string.Join(" ", Enumerable.Range(1, count).Select(i => $"Sentence number {i} talks about topic{i} in some detail."));

    [Theory]
    [InlineData("")]
    [InlineData("   \n\n  \t ")]
    public void Blank_text_produces_no_chunks(string text)
    {
        Assert.Empty(Chunker().Split(text));
    }

    [Fact]
    public void Short_text_is_a_single_chunk()
    {
        var chunks = Chunker().Split("One short paragraph.");
        Assert.Equal(["One short paragraph."], chunks);
    }

    [Theory]
    [InlineData(100, 0)]
    [InlineData(100, 30)]
    [InlineData(200, 60)]
    [InlineData(800, 120)]
    [InlineData(50, 49)]
    public void No_chunk_exceeds_the_maximum_size_overlap_included(int max, int overlap)
    {
        var text = Sentences(60) + "\n\n" + new string('x', 500) + "\n\n" + Sentences(20);
        var chunks = Chunker(max, overlap).Split(text);

        Assert.True(chunks.Count > 1);
        Assert.All(chunks, c => Assert.True(c.Length <= max, $"chunk of {c.Length} chars exceeds {max}"));
        Assert.All(chunks, c => Assert.False(string.IsNullOrWhiteSpace(c)));
    }

    [Fact]
    public void Every_word_of_the_input_survives_chunking()
    {
        var text = Sentences(40) + "\n\n" + Sentences(15);
        var chunks = Chunker().Split(text);
        var joined = string.Join(" ", chunks);

        foreach (var word in text.Split(' ', '\n').Where(w => w.Length > 0))
        {
            Assert.Contains(word, joined);
        }
    }

    [Fact]
    public void Small_paragraphs_are_kept_whole_and_packed_together()
    {
        var chunks = Chunker(max: 100, overlap: 0).Split("Alpha paragraph here.\n\nBeta paragraph here.\n\nGamma paragraph here and a bit more text to fill.");

        Assert.All(chunks, c => Assert.True(c.Length <= 100));
        Assert.Contains("Alpha paragraph here.\n\nBeta paragraph here.", chunks[0]);
    }

    [Fact]
    public void Long_paragraphs_are_split_on_sentence_boundaries()
    {
        var chunks = Chunker(max: 120, overlap: 0).Split(Sentences(10));

        Assert.All(chunks, c => Assert.EndsWith(".", c));
    }

    [Fact]
    public void Consecutive_chunks_share_an_overlap_when_configured()
    {
        var chunks = Chunker(max: 160, overlap: 50).Split(Sentences(30));

        Assert.True(chunks.Count > 2);
        for (var i = 1; i < chunks.Count; i++)
        {
            var lastWords = chunks[i - 1].Split(' ').TakeLast(2);
            Assert.True(lastWords.Any(w => chunks[i].Contains(w)), $"chunk {i} does not overlap chunk {i - 1}");
        }
    }

    [Fact]
    public void Zero_overlap_repeats_nothing()
    {
        var text = Sentences(12);
        var chunks = Chunker(max: 120, overlap: 0).Split(text);

        Assert.True(chunks.Count > 1);
        Assert.Equal(text, string.Join(" ", chunks));
    }

    [Fact]
    public void A_word_longer_than_the_maximum_is_hard_split()
    {
        var chunks = Chunker(max: 30, overlap: 0).Split(new string('a', 100));

        Assert.All(chunks, c => Assert.True(c.Length <= 30));
        Assert.Equal(new string('a', 100), string.Concat(chunks));
    }

    [Fact]
    public void Windows_line_endings_are_treated_as_paragraph_breaks()
    {
        var chunks = Chunker(max: 25, overlap: 0).Split("First paragraph text.\r\n\r\nSecond paragraph text.");

        Assert.Equal(2, chunks.Count);
    }

    [Fact]
    public void Chunking_is_deterministic()
    {
        var text = Sentences(25);
        Assert.Equal(Chunker().Split(text), Chunker().Split(text));
    }

    [Theory]
    [InlineData(10, 0)]
    [InlineData(100, -1)]
    [InlineData(100, 100)]
    [InlineData(100, 150)]
    public void Invalid_options_are_rejected(int max, int overlap)
    {
        Assert.Throws<DomainException>(() => new TextChunker(new ChunkingOptions(max, overlap)));
    }
}
