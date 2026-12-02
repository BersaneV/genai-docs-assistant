using System.Reflection;
using Amazon.BedrockRuntime;
using Amazon.BedrockRuntime.Model;

namespace GenAiDocsAssistant.Infrastructure.Tests.Bedrock;

/// <summary>
/// Stand-in for IAmazonBedrockRuntime built with DispatchProxy (the interface is too large to implement by hand).
/// Only InvokeModelAsync and ConverseAsync are supported; anything else fails the test loudly.
/// </summary>
public class FakeBedrockRuntime : DispatchProxy
{
    public Func<InvokeModelRequest, InvokeModelResponse>? OnInvokeModel { get; set; }

    public Func<ConverseRequest, ConverseResponse>? OnConverse { get; set; }

    public List<InvokeModelRequest> InvokeRequests { get; } = [];

    public List<ConverseRequest> ConverseRequests { get; } = [];

    public IAmazonBedrockRuntime Client => (IAmazonBedrockRuntime)(object)this;

    public static FakeBedrockRuntime Create() =>
        (FakeBedrockRuntime)(object)Create<IAmazonBedrockRuntime, FakeBedrockRuntime>();

    protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
    {
        switch (targetMethod?.Name)
        {
            case nameof(IAmazonBedrockRuntime.InvokeModelAsync):
                var invoke = (InvokeModelRequest)args![0]!;
                InvokeRequests.Add(invoke);
                return Run(() => OnInvokeModel!(invoke));
            case nameof(IAmazonBedrockRuntime.ConverseAsync):
                var converse = (ConverseRequest)args![0]!;
                ConverseRequests.Add(converse);
                return Run(() => OnConverse!(converse));
            default:
                throw new NotSupportedException($"{targetMethod?.Name} is not faked.");
        }
    }

    private static Task<T> Run<T>(Func<T> action)
    {
        try
        {
            return Task.FromResult(action());
        }
        catch (Exception ex)
        {
            return Task.FromException<T>(ex);
        }
    }
}
