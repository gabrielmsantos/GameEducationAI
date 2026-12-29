using System.Collections.Concurrent;
using System.Text.Json;
using GameEducationAI.Contracts;
using GameEducationAI.Domain;

namespace GameEducationAI.Infrastructure;

public sealed record DecisionAuditRecord(
    ObservationEnvelope Observation,
    Assessment Assessment,
    IReadOnlyList<MasteryEstimate> Mastery,
    AdaptiveDecision Decision,
    InterventionEnvelope? Intervention);

public sealed class InMemoryFrameworkStore :
    IStateStore,
    IAgentMemoryStore,
    IEventReceiptStore,
    IDecisionAuditSink
{
    private readonly ConcurrentDictionary<
        string,
        IReadOnlyList<MasteryEstimate>> _mastery = new();
    private readonly ConcurrentDictionary<string, string> _memory = new();
    private readonly ConcurrentDictionary<string, byte> _eventReceipts = new();
    private readonly ConcurrentQueue<DecisionAuditRecord> _audit = new();
    private readonly string[] _subfields;

    public InMemoryFrameworkStore(params string[] subfields)
    {
        _subfields = subfields.Length == 0
            ? new[] { "general" }
            : subfields.Distinct(StringComparer.Ordinal).ToArray();
    }

    public IReadOnlyCollection<DecisionAuditRecord> AuditRecords =>
        _audit.ToArray();

    public Task<IReadOnlyList<MasteryEstimate>> GetMasteryAsync(
        string playerId,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult(
            _mastery.TryGetValue(playerId, out var value)
                ? value
                : (IReadOnlyList<MasteryEstimate>)
                Array.Empty<MasteryEstimate>());
    }

    public Task SaveMasteryAsync(
        string playerId,
        IReadOnlyList<MasteryEstimate> mastery,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        _mastery[playerId] = mastery.ToArray();
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<SubfieldArm>> GetSubfieldArmsAsync(
        string playerId,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var mastery = _mastery.TryGetValue(playerId, out var estimates)
            ? estimates.ToDictionary(
                item => item.KnowledgeComponentId,
                item => item,
                StringComparer.Ordinal)
            : new Dictionary<string, MasteryEstimate>(
                StringComparer.Ordinal);

        IReadOnlyList<SubfieldArm> arms = _subfields
            .Select(
                id => new SubfieldArm(
                    id,
                    mastery.TryGetValue(id, out var estimate)
                        ? estimate.ObservationCount
                        : 0,
                    estimate?.ProbabilityLearned ?? 0d))
            .ToArray();
        return Task.FromResult(arms);
    }

    public Task<string> GetAsync(
        string playerId,
        string subfieldId,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        _memory.TryGetValue(MemoryKey(playerId, subfieldId), out var value);
        return Task.FromResult(value ?? string.Empty);
    }

    public Task SaveAsync(
        string playerId,
        string subfieldId,
        string memory,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        _memory[MemoryKey(playerId, subfieldId)] = memory;
        return Task.CompletedTask;
    }

    public Task<bool> TryBeginAsync(
        string eventId,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult(_eventReceipts.TryAdd(eventId, 0));
    }

    public Task CompleteAsync(
        string eventId,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        _eventReceipts[eventId] = 1;
        return Task.CompletedTask;
    }

    public Task AbandonAsync(
        string eventId,
        CancellationToken cancellationToken)
    {
        _eventReceipts.TryRemove(eventId, out _);
        return Task.CompletedTask;
    }

    public Task WriteAsync(
        ObservationEnvelope observation,
        Assessment assessment,
        IReadOnlyList<MasteryEstimate> mastery,
        AdaptiveDecision decision,
        InterventionEnvelope? intervention,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        _audit.Enqueue(
            new DecisionAuditRecord(
                observation,
                assessment,
                mastery.ToArray(),
                decision,
                intervention));
        return Task.CompletedTask;
    }

    private static string MemoryKey(string playerId, string subfieldId) =>
        $"{playerId}\u001f{subfieldId}";
}

public sealed class InMemoryQuizSelector :
    IQuizSelector,
    IQuizAnswerGrader
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        IncludeFields = true,
        PropertyNameCaseInsensitive = true
    };

    private readonly IReadOnlyList<QuizItemDefinition> _items;
    private readonly IReadOnlyDictionary<string, QuizItemDefinition> _byId;

    public InMemoryQuizSelector(
        IEnumerable<QuizItemDefinition>? items = null)
    {
        _items = items?.ToArray() ?? Array.Empty<QuizItemDefinition>();
        _byId = _items.ToDictionary(
            definition => definition.Item.ItemId,
            StringComparer.Ordinal);
    }

    public Task<QuizItem?> SelectAsync(
        AdaptiveContext context,
        string subfieldId,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var targetMastery = context.Mastery
            .Where(item => string.Equals(
                item.KnowledgeComponentId,
                subfieldId,
                StringComparison.Ordinal))
            .Select(item => (double?)item.ProbabilityLearned)
            .FirstOrDefault();
        var item = _items
            .Where(definition => string.Equals(
                definition.Item.KnowledgeComponentId,
                subfieldId,
                StringComparison.Ordinal))
            .OrderBy(definition => Math.Abs(
                definition.Item.Difficulty -
                (targetMastery ?? 0d)))
            .ThenBy(
                definition => definition.Item.ItemId,
                StringComparer.Ordinal)
            .Select(definition => definition.Item)
            .FirstOrDefault();

        return Task.FromResult(item);
    }

    public Task<Assessment> GradeAsync(
        ObservationEnvelope observation,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        QuizAnswerPayload? answer;
        try
        {
            answer = JsonSerializer.Deserialize<QuizAnswerPayload>(
                observation.PayloadJson,
                JsonOptions);
        }
        catch (JsonException)
        {
            return Task.FromResult(EmptyAssessment(observation.EventId));
        }

        if (answer is null ||
            string.IsNullOrWhiteSpace(answer.ItemId) ||
            !_byId.TryGetValue(answer.ItemId, out var definition))
        {
            return Task.FromResult(EmptyAssessment(observation.EventId));
        }

        var acceptedAnswers = definition.AcceptedAnswers
            .Where(value => !string.IsNullOrWhiteSpace(value))
            .Select(value => value.Trim())
            .ToArray();
        bool? isCorrect = acceptedAnswers.Length == 0
            ? null
            : acceptedAnswers.Contains(
                answer.Answer?.Trim() ?? string.Empty,
                StringComparer.OrdinalIgnoreCase);

        return Task.FromResult(
            new Assessment
            {
                AssessmentId = Guid.NewGuid().ToString("N"),
                EventId = observation.EventId,
                Evidence =
                {
                    new KnowledgeEvidence
                    {
                        KnowledgeComponentId =
                            definition.Item.KnowledgeComponentId,
                        IsCorrect = isCorrect,
                        Confidence = isCorrect.HasValue ? 1d : 0d,
                        Rationale = isCorrect.HasValue
                            ? "Evaluated against the backend answer key."
                            : "No answer key is configured for this item."
                    }
                }
            });
    }

    private static Assessment EmptyAssessment(string eventId) =>
        new()
        {
            AssessmentId = Guid.NewGuid().ToString("N"),
            EventId = eventId
        };
}
