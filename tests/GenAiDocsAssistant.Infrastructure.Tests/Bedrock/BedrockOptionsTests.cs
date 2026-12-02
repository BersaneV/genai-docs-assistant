using GenAiDocsAssistant.Infrastructure.Bedrock;

namespace GenAiDocsAssistant.Infrastructure.Tests.Bedrock;

public class BedrockOptionsTests
{
    private static BedrockOptions Valid() => new() { Region = "us-east-1", AnswerModelId = "some-model-id" };

    [Fact]
    public void Valid_options_pass()
    {
        Valid().Validate();
    }

    [Fact]
    public void Answer_model_has_no_default_so_it_must_be_set_explicitly()
    {
        Assert.Equal(string.Empty, new BedrockOptions().AnswerModelId);
        Assert.Throws<InvalidOperationException>(() => new BedrockOptions { Region = "us-east-1" }.Validate());
    }

    [Fact]
    public void Region_is_required()
    {
        Assert.Throws<InvalidOperationException>(() => new BedrockOptions { AnswerModelId = "m" }.Validate());
    }

    [Fact]
    public void Guardrail_id_requires_a_version()
    {
        Assert.Throws<InvalidOperationException>(() => new BedrockOptions { Region = "r", AnswerModelId = "m", GuardrailId = "gr" }.Validate());
        new BedrockOptions { Region = "r", AnswerModelId = "m", GuardrailId = "gr", GuardrailVersion = "1" }.Validate();
    }

    [Fact]
    public void Blank_guardrail_id_means_no_guardrail()
    {
        Assert.False(new BedrockOptions { GuardrailId = "" }.UseGuardrail);
        Assert.False(new BedrockOptions { GuardrailId = null }.UseGuardrail);
    }
}
