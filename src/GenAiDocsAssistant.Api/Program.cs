using GenAiDocsAssistant.Api;
using GenAiDocsAssistant.Api.Contracts;
using GenAiDocsAssistant.Api.Endpoints;
using GenAiDocsAssistant.Application.Ports;

var builder = WebApplication.CreateBuilder(args);

// Structured (JSON) logs. Handlers log identifiers and counts only, never document text or questions.
builder.Logging.ClearProviders();
builder.Logging.AddJsonConsole();

var maxBody = builder.Configuration.GetValue("Limits:MaxRequestBodyBytes", 1_048_576L);
builder.WebHost.ConfigureKestrel(o => o.Limits.MaxRequestBodySize = maxBody);

builder.Services.AddAssistant(builder.Configuration);
builder.Services.AddApiProtections(builder.Configuration);

var app = builder.Build();

app.UseExceptionHandler();
app.UseStatusCodePages();

// Rejects oversized bodies up front when Content-Length is known; Kestrel enforces the same limit for chunked bodies.
app.Use(async (context, next) =>
{
    if (context.Request.ContentLength > maxBody)
    {
        throw new BadHttpRequestException("Request body too large.", StatusCodes.Status413PayloadTooLarge);
    }

    await next();
});

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

if (builder.Configuration.GetSection("Cors:AllowedOrigins").GetChildren().Any())
{
    app.UseCors();
}

app.UseRateLimiter();

app.MapGet("/health", (IAnswerGenerator answers) => new HealthResponse("ok", answers.ProviderName)).WithTags("Health");

app.MapGroup("/api")
    .RequireRateLimiting("default")
    .MapDocumentEndpoints()
    .MapAiEndpoints();

app.Run();

public partial class Program;
