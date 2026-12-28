using GameEducationAI.Contracts;

namespace GameEducationAI.Domain;

public sealed class MasteryThresholdInterventionDecider :
    IInterventionDecider
{
    private readonly double _masteryThreshold;

    public MasteryThresholdInterventionDecider(
        double masteryThreshold = 0.7d)
    {
        if (masteryThreshold is < 0d or > 1d)
        {
            throw new ArgumentOutOfRangeException(nameof(masteryThreshold));
        }

        _masteryThreshold = masteryThreshold;
    }

    public Task<AdaptiveDecision> DecideAsync(
        AdaptiveContext context,
        AdaptiveDecision selection,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var arm = context.CandidateSubfields.FirstOrDefault(
            candidate => string.Equals(
                candidate.SubfieldId,
                selection.SubfieldId,
                StringComparison.Ordinal));
        if (arm is null)
        {
            return Task.FromResult(selection);
        }

        var action = arm.MasteryProbability < _masteryThreshold
            ? AdaptiveAction.Intervene
            : AdaptiveAction.PresentQuiz;

        return Task.FromResult(
            new AdaptiveDecision
            {
                Action = action,
                SubfieldId = selection.SubfieldId,
                Strategy = action == AdaptiveAction.Intervene
                    ? "scaffold"
                    : "retrieve",
                Score = selection.Score,
                Reason =
                    $"{selection.Reason} Threshold decision: " +
                    $"mastery={arm.MasteryProbability:F3}, " +
                    $"threshold={_masteryThreshold:F3}."
            });
    }
}
