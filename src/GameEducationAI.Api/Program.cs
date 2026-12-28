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
var adaptiveConfiguration = builder.Configuration.GetSection(
    "GameEducationAI:Adaptive");
var exploration = adaptiveConfiguration.GetValue("Exploration", 1d);
var interventionMode = adaptiveConfiguration.GetValue(
    "InterventionMode",
    "Llm");
var masteryThreshold = adaptiveConfiguration.GetValue(
    "MasteryThreshold",
    0.7d);
builder.Services.AddSingleton<IAdaptivePolicy>(
    new Ucb1AdaptivePolicy(exploration));
builder.Services.AddSingleton<IInterventionDecider>(
    services =>
    {
        if (string.Equals(
                interventionMode,
                "Llm",
                StringComparison.OrdinalIgnoreCase))
        {
            return new LlmInterventionDecider(
                services.GetRequiredService<ILLMProvider>());
        }

        if (string.Equals(
                interventionMode,
                "MasteryThreshold",
                StringComparison.OrdinalIgnoreCase))
        {
            return new MasteryThresholdInterventionDecider(
                masteryThreshold);
        }

        throw new InvalidOperationException(
            $"Unsupported intervention mode '{interventionMode}'.");
    });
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
