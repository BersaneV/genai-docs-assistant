using GenAiDocsAssistant.Infrastructure.Evaluation;

namespace GenAiDocsAssistant.Infrastructure.Tests;

public sealed class JsonEvaluationDatasetSourceTests : IDisposable
{
    private readonly string _path = Path.Combine(Path.GetTempPath(), $"dataset-{Guid.NewGuid():N}.json");

    public void Dispose() => File.Delete(_path);

    [Fact]
    public async Task Reads_cases_case_insensitively()
    {
        await File.WriteAllTextAsync(_path, """[{"Question":"q1","expectedDocument":"Doc"}]""");

        var cases = await new JsonEvaluationDatasetSource(_path).LoadAsync(default);

        Assert.Equal(("q1", "Doc"), (cases[0].Question, cases[0].ExpectedDocument));
    }

    [Fact]
    public async Task Reads_negative_cases_marked_to_expect_a_refusal()
    {
        await File.WriteAllTextAsync(_path, """[{"question":"q1","expectedDocument":"Doc"},{"question":"q2","expectRefusal":true}]""");

        var cases = await new JsonEvaluationDatasetSource(_path).LoadAsync(default);

        Assert.Equal((false, "Doc"), (cases[0].ExpectRefusal, cases[0].ExpectedDocument));
        Assert.Equal((true, null), (cases[1].ExpectRefusal, cases[1].ExpectedDocument));
    }

    [Theory]
    [InlineData("""[{"question":"q","expectRefusal":true,"expectedDocument":"Doc"}]""")]
    [InlineData("""[{"question":"q","expectedDocument":"  "}]""")]
    [InlineData("""[{"question":" ","expectRefusal":true}]""")]
    public async Task Ambiguous_or_incomplete_cases_are_rejected(string json)
    {
        await File.WriteAllTextAsync(_path, json);

        await Assert.ThrowsAsync<InvalidDataException>(() => new JsonEvaluationDatasetSource(_path).LoadAsync(default));
    }

    [Fact]
    public async Task Case_without_expected_document_is_rejected()
    {
        await File.WriteAllTextAsync(_path, """[{"question":"q1"}]""");

        await Assert.ThrowsAsync<InvalidDataException>(() => new JsonEvaluationDatasetSource(_path).LoadAsync(default));
    }

    [Fact]
    public async Task Missing_file_fails_loudly()
    {
        await Assert.ThrowsAsync<FileNotFoundException>(() => new JsonEvaluationDatasetSource(_path).LoadAsync(default));
    }
}
