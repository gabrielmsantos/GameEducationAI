using System.Text.Json;
using GameEducationAI.Contracts;
using GameEducationAI.Domain;

namespace GameEducationAI.Application;

public sealed record ProcessingResult(
    bool IsDuplicate,
    Assessment? Assessment,
    IReadOnlyList<MasteryEstimate> Mastery,
    AdaptiveDecision? Decision,
    InterventionEnvelope? Intervention);

public sealed class ObservationPipeline
{
    private readonly IReadOnlyList<IObservationMapper> _mappers;
    private readonly IAssessmentJudge _judge;
    private readonly IMasteryModel _masteryModel;
    private readonly IAdaptivePolicy _adaptivePolicy;
    private readonly IInterventionDecider _interventionDecider;
    private readonly IReadOnlyList<ISubfieldAgent> _agents;
    private readonly IQuizSelector _quizSelector;
    private readonly IQuizAnswerGrader _quizAnswerGrader;
    private readonly IStateStore _stateStore;
    private readonly IAgentMemoryStore _memoryStore;
    private readonly IEventReceiptStore _receiptStore;
    private readonly IDecisionAuditSink _auditSink;
    private readonly MasteryParameters _masteryParameters;

    public ObservationPipeline(
        IEnumerable<IObservationMapper> mappers,
        IAssessmentJudge judge,
        IMasteryModel masteryModel,
        IAdaptivePolicy adaptivePolicy,
        IInterventionDecider interventionDecider,
        IEnumerable<ISubfieldAgent> agents,
        IQuizSelector quizSelector,
        IQuizAnswerGrader quizAnswerGrader,
        IStateStore stateStore,
        IAgentMemoryStore memoryStore,
        IEventReceiptStore receiptStore,
        IDecisionAuditSink auditSink,
        MasteryParameters? masteryParameters = null)
    {
        _mappers = mappers.ToArray();
        _judge = judge;
        _masteryModel = masteryModel;
        _adaptivePolicy = adaptivePolicy;
        _interventionDecider = interventionDecider;
        _agents = agents.ToArray();
        _quizSelector = quizSelector;
        _quizAnswerGrader = quizAnswerGrader;
        _stateStore = stateStore;
        _memoryStore = memoryStore;
        _receiptStore = receiptStore;
        _auditSink = auditSink;
        _masteryParameters = masteryParameters ?? new MasteryParameters();
    }

    public async Task<ProcessingResult> ProcessAsync(
        ObservationEnvelope observation,
        CancellationToken cancellationToken)
    {
        Validate(observation);

        if (!await _receiptStore.TryBeginAsync(
                observation.EventId,
                cancellationToken))
        {
            return new ProcessingResult(
                true,
                null,
                Array.Empty<MasteryEstimate>(),
                null,
                null);
        }

        try
        {
            var mapped = await MapAsync(observation, cancellationToken);
            var assessment = mapped.Kind == ObservationKind.QuizAnswer
                ? await _quizAnswerGrader.GradeAsync(
                    mapped,
                    cancellationToken)
                : await _judge.AssessAsync(mapped, cancellationToken);
            var mastery = await UpdateMasteryAsync(
                mapped.PlayerId,
                assessment,
                cancellationToken);
            var arms = await _stateStore.GetSubfieldArmsAsync(
                mapped.PlayerId,
                cancellationToken);
            var context = new AdaptiveContext(
                mapped,
                assessment,
                mastery,
                arms,
                arms.Sum(arm => arm.ObservationCount));
            var selection = _adaptivePolicy.Decide(context);
            var decision = string.IsNullOrWhiteSpace(selection.SubfieldId)
                ? selection
                : await _interventionDecider.DecideAsync(
                    context,
                    selection,
                    cancellationToken);
            var intervention = await BuildInterventionAsync(
                context,
                decision,
                cancellationToken);

            await _auditSink.WriteAsync(
                mapped,
                assessment,
                mastery,
                decision,
                intervention,
                cancellationToken);
            await _receiptStore.CompleteAsync(
                observation.EventId,
                cancellationToken);

            return new ProcessingResult(
                false,
                assessment,
                mastery,
                decision,
                intervention);
        }
        catch
        {
            await _receiptStore.AbandonAsync(
                observation.EventId,
                CancellationToken.None);
            throw;
        }
    }

    private async ValueTask<ObservationEnvelope> MapAsync(
        ObservationEnvelope observation,
        CancellationToken cancellationToken)
    {
        var mapper = _mappers.FirstOrDefault(item => item.CanMap(observation));
        return mapper is null
            ? observation
            : await mapper.MapAsync(observation, cancellationToken);
    }

    private async Task<IReadOnlyList<MasteryEstimate>> UpdateMasteryAsync(
        string playerId,
        Assessment assessment,
        CancellationToken cancellationToken)
    {
        var current = await _stateStore.GetMasteryAsync(
            playerId,
            cancellationToken);
        var byKnowledgeComponent = current.ToDictionary(
            item => item.KnowledgeComponentId,
            StringComparer.Ordinal);
        var now = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();

        foreach (var evidence in assessment.Evidence.Where(
                     item => !string.IsNullOrWhiteSpace(
                         item.KnowledgeComponentId)))
        {
            byKnowledgeComponent.TryGetValue(
                evidence.KnowledgeComponentId,
                out var previous);
            byKnowledgeComponent[evidence.KnowledgeComponentId] =
                _masteryModel.Update(
                    previous,
                    evidence,
                    _masteryParameters,
                    now);
        }

        var updated = byKnowledgeComponent.Values
            .OrderBy(item => item.KnowledgeComponentId, StringComparer.Ordinal)
            .ToArray();
        await _stateStore.SaveMasteryAsync(
            playerId,
            updated,
            cancellationToken);
        return updated;
    }

    private async Task<InterventionEnvelope?> BuildInterventionAsync(
        AdaptiveContext context,
        AdaptiveDecision decision,
        CancellationToken cancellationToken)
    {
        if (decision.Action == AdaptiveAction.Wait)
        {
            return null;
        }

        if (decision.Action == AdaptiveAction.PresentQuiz)
        {
            var quiz = await _quizSelector.SelectAsync(
                context,
                decision.SubfieldId,
                cancellationToken);
            return quiz is null
                ? null
                : CreateIntervention(
                    context.Observation,
                    InterventionKind.QuizItem,
                    JsonSerializer.Serialize(quiz));
        }

        var agent = _agents.FirstOrDefault(
            item => string.Equals(
                item.SubfieldId,
                decision.SubfieldId,
                StringComparison.Ordinal));
        if (agent is null)
        {
            return null;
        }

        var memory = await _memoryStore.GetAsync(
            context.Observation.PlayerId,
            decision.SubfieldId,
            cancellationToken);
        var response = await agent.RespondAsync(
            new AgentContext(
                context.Observation,
                context.Assessment,
                context.Mastery,
                decision,
                memory),
            cancellationToken);
        await _memoryStore.SaveAsync(
            context.Observation.PlayerId,
            decision.SubfieldId,
            response.UpdatedMemory,
            cancellationToken);

        return CreateIntervention(
            context.Observation,
            response.Kind,
            response.PayloadJson);
    }

    private static InterventionEnvelope CreateIntervention(
        ObservationEnvelope observation,
        InterventionKind kind,
        string payloadJson) =>
        new()
        {
            InterventionId = Guid.NewGuid().ToString("N"),
            CorrelationId = observation.CorrelationId,
            SessionId = observation.SessionId,
            PlayerId = observation.PlayerId,
            CreatedAtUnixMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),
            Kind = kind,
            PayloadJson = payloadJson
        };

    private static void Validate(ObservationEnvelope observation)
    {
        ArgumentNullException.ThrowIfNull(observation);

        if (string.IsNullOrWhiteSpace(observation.EventId) ||
            string.IsNullOrWhiteSpace(observation.SessionId) ||
            string.IsNullOrWhiteSpace(observation.PlayerId))
        {
            throw new ArgumentException(
                "EventId, SessionId and PlayerId are required.",
                nameof(observation));
        }

        if (!string.Equals(
                observation.SchemaVersion,
                "1.0",
                StringComparison.Ordinal))
        {
            throw new NotSupportedException(
                $"Schema version '{observation.SchemaVersion}' is not supported.");
        }
    }
}
