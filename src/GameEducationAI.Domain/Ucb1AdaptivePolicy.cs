using GameEducationAI.Contracts;

namespace GameEducationAI.Domain;

public sealed class Ucb1AdaptivePolicy : IAdaptivePolicy
{
    private readonly double _exploration;
    private readonly double _masteryThreshold;

    public Ucb1AdaptivePolicy(
        double exploration = 1.41421356237d,
        double masteryThreshold = 0.7d)
    {
        if (exploration < 0d)
        {
            throw new ArgumentOutOfRangeException(nameof(exploration));
        }

        if (masteryThreshold is < 0d or > 1d)
        {
            throw new ArgumentOutOfRangeException(nameof(masteryThreshold));
        }

        _exploration = exploration;
        _masteryThreshold = masteryThreshold;
    }

    public AdaptiveDecision Decide(AdaptiveContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        if (context.Assessment.Evidence.Count == 0 ||
            context.CandidateSubfields.Count == 0)
        {
            return Wait("No assessable evidence or configured subfield.");
        }

        var total = Math.Max(
            context.TotalSelections,
            context.CandidateSubfields.Sum(arm => arm.SelectionCount));

        var selected = context.CandidateSubfields
            .Select(arm => (Arm: arm, Score: CalculateScore(arm, total)))
            .OrderByDescending(candidate => candidate.Score)
            .ThenBy(candidate => candidate.Arm.SubfieldId, StringComparer.Ordinal)
            .First();

        var selectedMastery = selected.Arm.MasteryProbability;
        var action = selectedMastery < _masteryThreshold
            ? AdaptiveAction.Intervene
            : AdaptiveAction.PresentQuiz;

        return new AdaptiveDecision
        {
            Action = action,
            SubfieldId = selected.Arm.SubfieldId,
            Strategy = action == AdaptiveAction.Intervene
                ? "scaffold"
                : "retrieve",
            Score = selected.Score,
            Reason =
                $"P8 UCB1 selected '{selected.Arm.SubfieldId}'; " +
                $"mastery={selectedMastery:F3}, " +
                $"selections={selected.Arm.SelectionCount}, " +
                $"total={total}."
        };
    }

    private double CalculateScore(SubfieldArm arm, int totalSelections)
    {
        if (arm.SelectionCount < 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(arm),
                "Subfield selection count cannot be negative.");
        }

        if (arm.MasteryProbability is < 0d or > 1d)
        {
            throw new ArgumentOutOfRangeException(
                nameof(arm),
                "Subfield mastery probability must be between zero and one.");
        }

        var safeTotal = Math.Max(totalSelections, 0);
        return (1d - arm.MasteryProbability) +
               (_exploration *
                Math.Sqrt(
                    Math.Log(safeTotal + 1d) /
                    (arm.SelectionCount + 1d)));
    }

    private static AdaptiveDecision Wait(string reason) =>
        new()
        {
            Action = AdaptiveAction.Wait,
            Strategy = "none",
            Reason = reason
        };
}
