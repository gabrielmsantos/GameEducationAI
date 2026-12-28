using GameEducationAI.Application;
using GameEducationAI.Contracts;
using GameEducationAI.Domain;
using GameEducationAI.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

builder.Services.ConfigureHttpJsonOptions(options =>
{
    options.SerializerOptions.IncludeFields = true;
    options.SerializerOptions.PropertyNamingPolicy = null;
    options.SerializerOptions.DictionaryKeyPolicy = null;
});

builder.Services.AddSingleton(
    new InMemoryFrameworkStore(
        builder.Configuration
            .GetSection("GameEducationAI:Subfields")
            .Get<string[]>() ?? new[] { "general" }));
builder.Services.AddSingleton<IStateStore>(
    services => services.GetRequiredService<InMemoryFrameworkStore>());
builder.Services.AddSingleton<IAgentMemoryStore>(
    services => services.GetRequiredService<InMemoryFrameworkStore>());
builder.Services.AddSingleton<IEventReceiptStore>(
    services => services.GetRequiredService<InMemoryFrameworkStore>());
builder.Services.AddSingleton<IDecisionAuditSink>(
    services => services.GetRequiredService<InMemoryFrameworkStore>());

builder.Services.AddSingleton<ILLMProvider, NoOpLlmProvider>();
builder.Services.AddSingleton<IAssessmentJudge, LlmAssessmentJudge>();
builder.Services.AddSingleton<IMasteryModel, BayesianKnowledgeTracingModel>();
builder.Services.AddSingleton<IAdaptivePolicy, Ucb1AdaptivePolicy>();
builder.Services.AddSingleton<IQuizSelector, InMemoryQuizSelector>();
builder.Services.AddSingleton<ISubfieldAgent>(
    services => new LlmSubfieldAgent(
        "general",
        services.GetRequiredService<ILLMProvider>()));
builder.Services.AddSingleton(new MasteryParameters());
builder.Services.AddSingleton<ObservationPipeline>();

var app = builder.Build();

app.MapGet("/health", () => Results.Ok(new { status = "ok" }));

app.MapPost(
    "/v1/observations",
    async (
        ObservationEnvelope observation,
        ObservationPipeline pipeline,
        CancellationToken cancellationToken) =>
    {
        var result = await pipeline.ProcessAsync(
            observation,
            cancellationToken);
        return Results.Ok(result);
    });

app.Run();
