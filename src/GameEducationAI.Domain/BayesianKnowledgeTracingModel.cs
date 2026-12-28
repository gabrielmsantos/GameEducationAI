using GameEducationAI.Contracts;

namespace GameEducationAI.Domain;

public sealed class BayesianKnowledgeTracingModel : IMasteryModel
{
    public MasteryEstimate Update(
        MasteryEstimate? previous,
        KnowledgeEvidence evidence,
        MasteryParameters parameters,
        long updatedAtUnixMs)
    {
        ArgumentNullException.ThrowIfNull(evidence);
        Validate(parameters);

        var prior = previous?.ProbabilityLearned ?? parameters.InitialProbability;
        var observationCount = previous?.ObservationCount ?? 0;

        if (!evidence.IsCorrect.HasValue)
        {
            return Create(evidence, prior, observationCount, updatedAtUnixMs);
        }

        var learnedLikelihood = evidence.IsCorrect.Value
            ? 1d - parameters.SlipProbability
            : parameters.SlipProbability;
        var unlearnedLikelihood = evidence.IsCorrect.Value
            ? parameters.GuessProbability
            : 1d - parameters.GuessProbability;

        var denominator =
            (prior * learnedLikelihood) +
            ((1d - prior) * unlearnedLikelihood);

        var posterior = denominator <= double.Epsilon
            ? prior
            : (prior * learnedLikelihood) / denominator;

        var afterLearning =
            posterior + ((1d - posterior) * parameters.LearnProbability);

        return Create(
            evidence,
            Math.Clamp(afterLearning, 0d, 1d),
            observationCount + 1,
            updatedAtUnixMs);
    }

    private static MasteryEstimate Create(
        KnowledgeEvidence evidence,
        double probability,
        int observationCount,
        long updatedAtUnixMs) =>
        new()
        {
            KnowledgeComponentId = evidence.KnowledgeComponentId,
            ProbabilityLearned = probability,
            ObservationCount = observationCount,
            UpdatedAtUnixMs = updatedAtUnixMs
        };

    private static void Validate(MasteryParameters parameters)
    {
        ArgumentNullException.ThrowIfNull(parameters);

        if (parameters.InitialProbability is < 0d or > 1d ||
            parameters.LearnProbability is < 0d or > 1d ||
            parameters.GuessProbability is < 0d or > 1d ||
            parameters.SlipProbability is < 0d or > 1d)
        {
            throw new ArgumentOutOfRangeException(
                nameof(parameters),
                "All BKT probabilities must be between zero and one.");
        }
    }
}
