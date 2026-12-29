using GameEducationAI.Contracts;

namespace GameEducationAI.Domain;

public sealed record MasteryParameters(
    double InitialProbability = 0.1,
    double LearnProbability = 0.1,
    double GuessProbability = 0.2,
    double SlipProbability = 0.1);

public sealed record SubfieldArm(
    string SubfieldId,
    int ObservationCount,
    double MasteryProbability);

public sealed record AdaptiveContext(
    ObservationEnvelope Observation,
    Assessment Assessment,
    IReadOnlyList<MasteryEstimate> Mastery,
    IReadOnlyList<SubfieldArm> CandidateSubfields,
    int TotalObservations);

public sealed record AgentContext(
    ObservationEnvelope Observation,
    Assessment Assessment,
    IReadOnlyList<MasteryEstimate> Mastery,
    AdaptiveDecision Decision,
    string Memory);

public sealed record AgentResponse(
    InterventionKind Kind,
    string PayloadJson,
    string UpdatedMemory);

public sealed record QuizItemDefinition(
    QuizItem Item,
    IReadOnlyList<string> AcceptedAnswers);

public interface IObservationMapper
{
    bool CanMap(ObservationEnvelope observation);
    ValueTask<ObservationEnvelope> MapAsync(
        ObservationEnvelope observation,
        CancellationToken cancellationToken);
}

public interface IAssessmentJudge
{
    Task<Assessment> AssessAsync(
        ObservationEnvelope observation,
        CancellationToken cancellationToken);
}

public interface IMasteryModel
{
    MasteryEstimate Update(
        MasteryEstimate? previous,
        KnowledgeEvidence evidence,
        MasteryParameters parameters,
        long updatedAtUnixMs);
}

public interface IAdaptivePolicy
{
    AdaptiveDecision Decide(AdaptiveContext context);
}

public interface IInterventionDecider
{
    Task<AdaptiveDecision> DecideAsync(
        AdaptiveContext context,
        AdaptiveDecision selection,
        CancellationToken cancellationToken);
}

public interface ISubfieldAgent
{
    string SubfieldId { get; }
    Task<AgentResponse> RespondAsync(
        AgentContext context,
        CancellationToken cancellationToken);
}

public interface IQuizSelector
{
    Task<QuizItem?> SelectAsync(
        AdaptiveContext context,
        string subfieldId,
        CancellationToken cancellationToken);
}

public interface IQuizAnswerGrader
{
    Task<Assessment> GradeAsync(
        ObservationEnvelope observation,
        CancellationToken cancellationToken);
}

public interface IStateStore
{
    Task<IReadOnlyList<MasteryEstimate>> GetMasteryAsync(
        string playerId,
        CancellationToken cancellationToken);

    Task SaveMasteryAsync(
        string playerId,
        IReadOnlyList<MasteryEstimate> mastery,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<SubfieldArm>> GetSubfieldArmsAsync(
        string playerId,
        CancellationToken cancellationToken);
}

public interface IAgentMemoryStore
{
    Task<string> GetAsync(
        string playerId,
        string subfieldId,
        CancellationToken cancellationToken);

    Task SaveAsync(
        string playerId,
        string subfieldId,
        string memory,
        CancellationToken cancellationToken);
}

public interface IEventReceiptStore
{
    Task<bool> TryBeginAsync(string eventId, CancellationToken cancellationToken);
    Task CompleteAsync(string eventId, CancellationToken cancellationToken);
    Task AbandonAsync(string eventId, CancellationToken cancellationToken);
}

public interface IDecisionAuditSink
{
    Task WriteAsync(
        ObservationEnvelope observation,
        Assessment assessment,
        IReadOnlyList<MasteryEstimate> mastery,
        AdaptiveDecision decision,
        InterventionEnvelope? intervention,
        CancellationToken cancellationToken);
}

public interface ILLMProvider
{
    Task<T?> CompleteStructuredAsync<T>(
        string systemPrompt,
        string userPrompt,
        CancellationToken cancellationToken)
        where T : class;
}
