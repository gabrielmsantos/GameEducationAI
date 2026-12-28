using System.Collections.Concurrent;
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
    private readonly ConcurrentDictionary<
        string,
        ConcurrentDictionary<string, int>> _subfieldSelections = new();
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
        var counts = _subfieldSelections.GetOrAdd(
            playerId,
            _ => new ConcurrentDictionary<string, int>(
                StringComparer.Ordinal));
        var mastery = _mastery.TryGetValue(playerId, out var estimates)
            ? estimates.ToDictionary(
                item => item.KnowledgeComponentId,
                item => item.ProbabilityLearned,
                StringComparer.Ordinal)
            : new Dictionary<string, double>(StringComparer.Ordinal);

        IReadOnlyList<SubfieldArm> arms = _subfields
            .Select(
                id => new SubfieldArm(
                    id,
                    counts.TryGetValue(id, out var count) ? count : 0,
                    mastery.TryGetValue(id, out var probability)
                        ? probability
                        : 0d))
            .ToArray();
        return Task.FromResult(arms);
    }

    public Task IncrementSubfieldSelectionAsync(
        string playerId,
        string subfieldId,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (!_subfields.Contains(subfieldId, StringComparer.Ordinal))
        {
            throw new ArgumentOutOfRangeException(
                nameof(subfieldId),
                $"Subfield '{subfieldId}' is not configured.");
        }

        var counts = _subfieldSelections.GetOrAdd(
            playerId,
            _ => new ConcurrentDictionary<string, int>(
                StringComparer.Ordinal));
        counts.AddOrUpdate(subfieldId, 1, (_, current) => checked(current + 1));
        return Task.CompletedTask;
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

public sealed class InMemoryQuizSelector : IQuizSelector
{
    private readonly IReadOnlyList<QuizItem> _items;

    public InMemoryQuizSelector(IEnumerable<QuizItem>? items = null)
    {
        _items = items?.ToArray() ?? Array.Empty<QuizItem>();
    }

    public Task<QuizItem?> SelectAsync(
        AdaptiveContext context,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var target = context.Mastery
            .OrderBy(item => item.ProbabilityLearned)
            .FirstOrDefault();
        var item = target is null
            ? _items.FirstOrDefault()
            : _items
                .Where(candidate => string.Equals(
                    candidate.KnowledgeComponentId,
                    target.KnowledgeComponentId,
                    StringComparison.Ordinal))
                .OrderBy(candidate => Math.Abs(
                    candidate.Difficulty -
                    target.ProbabilityLearned))
                .FirstOrDefault();

        return Task.FromResult(item);
    }
}
