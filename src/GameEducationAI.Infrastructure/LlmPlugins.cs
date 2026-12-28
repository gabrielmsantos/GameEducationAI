using System.Text.Json;
using GameEducationAI.Contracts;
using GameEducationAI.Domain;

namespace GameEducationAI.Infrastructure;

public sealed class LlmAssessmentJudge : IAssessmentJudge
{
    private const string SystemPrompt =
        """
        You assess educational game observations. Return only an Assessment
        matching the supplied schema. Associate evidence with configured
        knowledge-component IDs, use null correctness when evidence is
        insufficient, and never invent game state.
        """;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        IncludeFields = true
    };

    private readonly ILLMProvider _provider;

    public LlmAssessmentJudge(ILLMProvider provider)
    {
        _provider = provider;
    }

    public async Task<Assessment> AssessAsync(
        ObservationEnvelope observation,
        CancellationToken cancellationToken)
    {
        var result = await _provider.CompleteStructuredAsync<Assessment>(
            SystemPrompt,
            JsonSerializer.Serialize(observation, JsonOptions),
            cancellationToken);

        result ??= new Assessment();
        result.AssessmentId = string.IsNullOrWhiteSpace(result.AssessmentId)
            ? Guid.NewGuid().ToString("N")
            : result.AssessmentId;
        result.EventId = observation.EventId;
        return result;
    }
}

public sealed class LlmSubfieldAgent : ISubfieldAgent
{
    private const string SystemPromptTemplate =
        """
        You are the educational agent for subfield '{0}'. Propose one safe,
        concise intervention grounded only in the supplied observation,
        mastery state and memory. Return a structured AgentResponse.
        """;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        IncludeFields = true
    };

    private readonly ILLMProvider _provider;

    public LlmSubfieldAgent(string subfieldId, ILLMProvider provider)
    {
        SubfieldId = string.IsNullOrWhiteSpace(subfieldId)
            ? throw new ArgumentException(
                "A subfield ID is required.",
                nameof(subfieldId))
            : subfieldId;
        _provider = provider;
    }

    public string SubfieldId { get; }

    public async Task<AgentResponse> RespondAsync(
        AgentContext context,
        CancellationToken cancellationToken)
    {
        var systemPrompt = string.Format(
            SystemPromptTemplate,
            SubfieldId);
        var response = await _provider.CompleteStructuredAsync<AgentResponse>(
            systemPrompt,
            JsonSerializer.Serialize(context, JsonOptions),
            cancellationToken);

        return response ?? new AgentResponse(
            InterventionKind.ChatResponse,
            """{"message":"Continue explorando; tente explicar sua próxima decisão."}""",
            context.Memory);
    }
}

public sealed class LlmInterventionDecider : IInterventionDecider
{
    private const string SystemPrompt =
        """
        Decide whether the educational system should act now for the selected
        subfield. Return an AdaptiveDecision whose Action is exactly one of:
        Wait, Intervene, or PresentQuiz. Base the decision on the observation,
        assessment, mastery, and selected subfield. Do not change the selected
        subfield or its score.
        """;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        IncludeFields = true
    };

    private readonly ILLMProvider _provider;

    public LlmInterventionDecider(ILLMProvider provider)
    {
        _provider = provider;
    }

    public async Task<AdaptiveDecision> DecideAsync(
        AdaptiveContext context,
        AdaptiveDecision selection,
        CancellationToken cancellationToken)
    {
        var result =
            await _provider.CompleteStructuredAsync<AdaptiveDecision>(
                SystemPrompt,
                JsonSerializer.Serialize(
                    new
                    {
                        Context = context,
                        Selection = selection
                    },
                    JsonOptions),
                cancellationToken);

        if (result is null ||
            !Enum.IsDefined(typeof(AdaptiveAction), result.Action))
        {
            return new AdaptiveDecision
            {
                Action = AdaptiveAction.Wait,
                SubfieldId = selection.SubfieldId,
                Strategy = "none",
                Score = selection.Score,
                Reason =
                    $"{selection.Reason} LLM returned no valid decision."
            };
        }

        result.SubfieldId = selection.SubfieldId;
        result.Score = selection.Score;
        result.Strategy = string.IsNullOrWhiteSpace(result.Strategy)
            ? result.Action.ToString()
            : result.Strategy;
        result.Reason = string.IsNullOrWhiteSpace(result.Reason)
            ? selection.Reason
            : $"{selection.Reason} {result.Reason}";
        return result;
    }
}

public sealed class NoOpLlmProvider : ILLMProvider
{
    public Task<T?> CompleteStructuredAsync<T>(
        string systemPrompt,
        string userPrompt,
        CancellationToken cancellationToken)
        where T : class =>
        Task.FromResult<T?>(null);
}
