using System.Text.Json;
using GameEducationAI.Application;
using GameEducationAI.Contracts;
using GameEducationAI.Domain;
using Xunit;

namespace GameEducationAI.Tests;

public sealed class ArchitectureTests
{
    [Fact]
    public void CoreAssembliesDoNotReferenceInfrastructureOrApi()
    {
        var coreAssemblies = new[]
        {
            typeof(IMasteryModel).Assembly,
            typeof(ObservationPipeline).Assembly
        };

        var forbiddenReferences = coreAssemblies
            .SelectMany(assembly => assembly.GetReferencedAssemblies())
            .Where(reference =>
                reference.Name is "GameEducationAI.Infrastructure" or
                "GameEducationAI.Api")
            .ToArray();

        Assert.Empty(forbiddenReferences);
    }

    [Fact]
    public void BktCorrectObservationUpdatesProbability()
    {
        var model = new BayesianKnowledgeTracingModel();
        var result = model.Update(
            null,
            new KnowledgeEvidence
            {
                KnowledgeComponentId = "risk-return",
                IsCorrect = true,
                Confidence = 1d
            },
            new MasteryParameters(),
            1000);

        Assert.Equal(0.4d, result.ProbabilityLearned, 10);
        Assert.Equal(1, result.ObservationCount);
    }

    [Fact]
    public void Ucb1PrioritizesAnUnexploredSubfield()
    {
        var policy = new Ucb1AdaptivePolicy();
        var decision = policy.Decide(
            new AdaptiveContext(
                Observation(),
                Assessment(),
                new[]
                {
                    new MasteryEstimate
                    {
                        KnowledgeComponentId = "risk-return",
                        ProbabilityLearned = 0.3d
                    }
                },
                new[]
                {
                    new SubfieldArm("interest", 3, 0.8d),
                    new SubfieldArm("risk-return", 0, 0d)
                },
                3));

        Assert.Equal("risk-return", decision.SubfieldId);
        Assert.Equal(AdaptiveAction.Intervene, decision.Action);
        Assert.True(double.IsPositiveInfinity(decision.Score));
    }

    [Fact]
    public void SharedContractRoundTripsWithFieldSerialization()
    {
        var options = new JsonSerializerOptions { IncludeFields = true };
        var original = Observation();

        var json = JsonSerializer.Serialize(original, options);
        var restored = JsonSerializer.Deserialize<ObservationEnvelope>(
            json,
            options);

        Assert.NotNull(restored);
        Assert.Equal(original.EventId, restored.EventId);
        Assert.Equal(original.Kind, restored.Kind);
        Assert.Equal(original.PayloadJson, restored.PayloadJson);
    }

    private static ObservationEnvelope Observation() =>
        new()
        {
            EventId = "event-1",
            CorrelationId = "correlation-1",
            SessionId = "session-1",
            PlayerId = "player-1",
            Kind = ObservationKind.QuizAnswer,
            PayloadJson = """{"correct":true}"""
        };

    private static Assessment Assessment() =>
        new()
        {
            EventId = "event-1",
            Evidence =
            {
                new KnowledgeEvidence
                {
                    KnowledgeComponentId = "risk-return",
                    IsCorrect = true,
                    Confidence = 1d
                }
            }
        };
}
