using System.Threading.RateLimiting;
using Amazon;
using Amazon.BedrockRuntime;
using GenAiDocsAssistant.Api.Configuration;
using GenAiDocsAssistant.Api.Endpoints;
using GenAiDocsAssistant.Application.Ports;
using GenAiDocsAssistant.Application.UseCases;
using GenAiDocsAssistant.Domain.Chunking;
using GenAiDocsAssistant.Infrastructure.Bedrock;
using GenAiDocsAssistant.Infrastructure.Evaluation;
using GenAiDocsAssistant.Infrastructure.Local;
using GenAiDocsAssistant.Infrastructure.Persistence;
using Microsoft.AspNetCore.Mvc;

namespace GenAiDocsAssistant.Api;

/// <summary>Composition root: the only place that knows concrete implementations and selects the AI provider.</summary>
public static class CompositionRoot
{
    public static IServiceCollection AddAssistant(this IServiceCollection services, IConfiguration config)
    {
        var rag = Bind<RagOptions>(config, "Rag");
        services.AddSingleton(rag);
        services.AddSingleton(Bind<SeedOptions>(config, "Seed"));
        services.AddSingleton(TimeProvider.System);

        // Persistence
        services.AddSingleton(Bind<SqliteOptions>(config, "Sqlite"));
        services.AddSingleton<SqliteStore>();
        services.AddSingleton<IDocumentRepository>(sp => sp.GetRequiredService<SqliteStore>());
        services.AddSingleton<IChunkStore>(sp => sp.GetRequiredService<SqliteStore>());

        // AI provider, selected by Ai:Provider (Local | Bedrock)
        var provider = config["Ai:Provider"] ?? "Local";
        switch (provider.ToLowerInvariant())
        {
            case "local":
                services.AddSingleton<IEmbeddingGenerator, LocalEmbeddingGenerator>();
                services.AddSingleton<IAnswerGenerator, ExtractiveAnswerGenerator>();
                break;
            case "bedrock":
                var bedrock = Bind<BedrockOptions>(config, "Bedrock");
                bedrock.Validate();
                services.AddSingleton(bedrock);
                // Credentials come from the default AWS SDK chain (environment, profile, SSO, role); none is configured here.
                services.AddSingleton<IAmazonBedrockRuntime>(_ => new AmazonBedrockRuntimeClient(new AmazonBedrockRuntimeConfig
                {
                    RegionEndpoint = RegionEndpoint.GetBySystemName(bedrock.Region),
                    Timeout = TimeSpan.FromSeconds(bedrock.TimeoutSeconds),
                    MaxErrorRetry = bedrock.MaxRetries,
                }));
                services.AddSingleton<IEmbeddingGenerator, BedrockEmbeddingGenerator>();
                services.AddSingleton<IAnswerGenerator, BedrockAnswerGenerator>();
                break;
            default:
                throw new InvalidOperationException($"Unsupported Ai:Provider '{provider}'. Use Local or Bedrock.");
        }

        // Evaluation dataset
        var dataset = PathResolver.Resolve(Bind<EvaluationOptions>(config, "Evaluation").DatasetPath);
        services.AddSingleton<IEvaluationDatasetSource>(_ => new JsonEvaluationDatasetSource(dataset));

        // Application
        services.AddSingleton(new TextChunker(new ChunkingOptions(rag.ChunkSize, rag.ChunkOverlap)));
        services.AddSingleton(new AskOptions(rag.ResolveMinScore(provider)));
        services.AddSingleton<IngestDocumentUseCase>();
        services.AddSingleton<DeleteDocumentUseCase>();
        services.AddSingleton<ListDocumentsUseCase>();
        services.AddSingleton<AskQuestionUseCase>();
        services.AddSingleton<RunEvaluationUseCase>();
        services.AddHostedService<SeedHostedService>();
        return services;
    }

    public static IServiceCollection AddApiProtections(this IServiceCollection services, IConfiguration config)
    {
        services.AddProblemDetails();
        services.AddExceptionHandler<ApiExceptionHandler>();

        var limits = Bind<RateLimitOptions>(config, "RateLimit");
        services.AddRateLimiter(o =>
        {
            o.AddPolicy("default", http => Fixed(http, limits.PermitLimit, limits.WindowSeconds));
            o.AddPolicy(AiEndpoints.RateLimitPolicy, http => Fixed(http, limits.AiPermitLimit, limits.WindowSeconds));
            o.OnRejected = async (context, _) =>
            {
                context.HttpContext.Response.StatusCode = StatusCodes.Status429TooManyRequests;
                if (context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter))
                {
                    context.HttpContext.Response.Headers.RetryAfter = ((int)retryAfter.TotalSeconds).ToString(System.Globalization.CultureInfo.InvariantCulture);
                }

                await context.HttpContext.RequestServices.GetRequiredService<IProblemDetailsService>().WriteAsync(new ProblemDetailsContext
                {
                    HttpContext = context.HttpContext,
                    ProblemDetails = new ProblemDetails { Status = 429, Title = "Too many requests" },
                });
            };
        });

        var origins = config.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [];
        if (origins.Length > 0)
        {
            services.AddCors(o => o.AddDefaultPolicy(p => p.WithOrigins(origins).WithMethods("GET", "POST", "DELETE").AllowAnyHeader()));
        }

        services.AddEndpointsApiExplorer();
        services.AddSwaggerGen();
        return services;
    }

    private static RateLimitPartition<string> Fixed(HttpContext http, int permits, int windowSeconds) =>
        RateLimitPartition.GetFixedWindowLimiter(
            http.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = permits,
                Window = TimeSpan.FromSeconds(windowSeconds),
                QueueLimit = 0,
            });

    private static T Bind<T>(IConfiguration config, string section)
        where T : class, new() => config.GetSection(section).Get<T>() ?? new T();
}
