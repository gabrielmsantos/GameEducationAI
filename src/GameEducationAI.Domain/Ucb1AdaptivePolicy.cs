using GameEducationAI.Contracts;

namespace GameEducationAI.Domain;

public sealed class Ucb1AdaptivePolicy : IAdaptivePolicy
{
    private readonly double _exploration;

    public Ucb1AdaptivePolicy(double exploration = 1d)
    {
        if (exploration < 0d)
        {
            throw new ArgumentOutOfRangeException(nameof(exploration));
        }

        _exploration = exploration;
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
            context.TotalObservations,
            context.CandidateSubfields.Sum(arm => arm.ObservationCount));

        var selected = context.CandidateSubfields
            .Select(arm => (Arm: arm, Score: CalculateScore(arm, total)))
            .OrderByDescending(candidate => candidate.Score)
            .ThenBy(candidate => candidate.Arm.SubfieldId, StringComparer.Ordinal)
            .First();

        return new AdaptiveDecision
        {
            Action = AdaptiveAction.Wait,
            SubfieldId = selected.Arm.SubfieldId,
            Strategy = "select",
            Score = selected.Score,
            Reason =
                $"P8 UCB1 selected '{selected.Arm.SubfieldId}'; " +
                $"mastery={selected.Arm.MasteryProbability:F3}, " +
                $"observations={selected.Arm.ObservationCount}, " +
                $"total={total}."
        };
    }

    private double CalculateScore(SubfieldArm arm, int totalObservations)
    {
        if (arm.ObservationCount < 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(arm),
                "Subfield observation count cannot be negative.");
        }

        if (arm.MasteryProbability is < 0d or > 1d)
        {
            throw new ArgumentOutOfRangeException(
                nameof(arm),
                "Subfield mastery probability must be between zero and one.");
        }

        var safeTotal = Math.Max(totalObservations, 0);
        return (1d - arm.MasteryProbability) +
               (_exploration *
                Math.Sqrt(
                    Math.Log(safeTotal + 1d) /
                    (arm.ObservationCount + 1d)));
    }

    private static AdaptiveDecision Wait(string reason) =>
        new()
        {
            Action = AdaptiveAction.Wait,
            Strategy = "none",
            Reason = reason
        };
}
