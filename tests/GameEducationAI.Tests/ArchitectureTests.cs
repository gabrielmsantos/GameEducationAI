using System.Text.Json;
using GameEducationAI.Application;
using GameEducationAI.Contracts;
using GameEducationAI.Domain;
using GameEducationAI.Infrastructure;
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
    public void Ucb1UsesTheP8ScoreAndPrioritizesLowerMastery()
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
        Assert.Equal(AdaptiveAction.Wait, decision.Action);
        var expected =
            1d +
            Math.Sqrt(Math.Log(4d));
        Assert.Equal(expected, decision.Score, 10);
    }

    [Fact]
    public void Ucb1ExploresTheLessSelectedArmWhenMasteryIsTied()
    {
        var policy = new Ucb1AdaptivePolicy();
        var decision = policy.Decide(
            new AdaptiveContext(
                Observation(),
                Assessment(),
                Array.Empty<MasteryEstimate>(),
                new[]
                {
                    new SubfieldArm("interest", 1, 0.5d),
                    new SubfieldArm("risk-return", 0, 0.5d)
                },
                1));

        Assert.Equal("risk-return", decision.SubfieldId);
        Assert.True(decision.Score > 0.5d);
    }

    [Fact]
    public async Task PipelineUsesBktObservationCountAndIsIdempotent()
    {
        var store = new InMemoryFrameworkStore("risk-return");
        var quizBank = new InMemoryQuizSelector();
        var pipeline = new ObservationPipeline(
            Array.Empty<IObservationMapper>(),
            new FixedAssessmentJudge(),
            new BayesianKnowledgeTracingModel(),
            new Ucb1AdaptivePolicy(),
            new MasteryThresholdInterventionDecider(),
            new[] { new FixedSubfieldAgent() },
            quizBank,
            quizBank,
            store,
            store,
            store,
            store);
        var observation = Observation();

        await pipeline.ProcessAsync(observation, CancellationToken.None);
        await pipeline.ProcessAsync(observation, CancellationToken.None);

        var arms = await store.GetSubfieldArmsAsync(
            observation.PlayerId,
            CancellationToken.None);
        var arm = Assert.Single(arms);
        Assert.Equal(1, arm.ObservationCount);
        Assert.Equal(0.4d, arm.MasteryProbability, 10);
    }

    [Fact]
    public async Task LlmDeciderControlsWhenToIntervene()
    {
        var context = new AdaptiveContext(
            Observation(),
            Assessment(),
            Array.Empty<MasteryEstimate>(),
            new[] { new SubfieldArm("risk-return", 2, 0.4d) },
            2);
        var selection = new Ucb1AdaptivePolicy().Decide(context);
        var decider = new LlmInterventionDecider(
            new FixedLlmProvider(
                new AdaptiveDecision
                {
                    Action = AdaptiveAction.Intervene,
                    SubfieldId = "llm-must-not-change-this",
                    Strategy = "explain",
                    Score = -1d,
                    Reason = "The player needs help."
                }));

        var decision = await decider.DecideAsync(
            context,
            selection,
            CancellationToken.None);

        Assert.Equal(AdaptiveAction.Intervene, decision.Action);
        Assert.Equal(selection.SubfieldId, decision.SubfieldId);
        Assert.Equal(selection.Score, decision.Score);
        Assert.Equal("explain", decision.Strategy);
    }

    [Fact]
    public async Task ThresholdDeciderRemainsAvailableAsConfigurationOption()
    {
        var context = new AdaptiveContext(
            Observation(),
            Assessment(),
            Array.Empty<MasteryEstimate>(),
            new[] { new SubfieldArm("risk-return", 2, 0.8d) },
            2);
        var selection = new Ucb1AdaptivePolicy().Decide(context);

        var decision = await new MasteryThresholdInterventionDecider(0.7d)
            .DecideAsync(context, selection, CancellationToken.None);

        Assert.Equal(AdaptiveAction.PresentQuiz, decision.Action);
    }

    [Fact]
    public async Task QuizSelectionUsesTheUcbSelectedSubfield()
    {
        var quizBank = new InMemoryQuizSelector(
            new[]
            {
                QuizDefinition("risk-quiz", "risk-return", 0.1d, "risk"),
                QuizDefinition("interest-quiz", "interest", 0.8d, "interest")
            });
        var context = new AdaptiveContext(
            Observation(),
            Assessment(),
            new[]
            {
                new MasteryEstimate
                {
                    KnowledgeComponentId = "risk-return",
                    ProbabilityLearned = 0.1d
                },
                new MasteryEstimate
                {
                    KnowledgeComponentId = "interest",
                    ProbabilityLearned = 0.8d
                }
            },
            new[]
            {
                new SubfieldArm("risk-return", 2, 0.1d),
                new SubfieldArm("interest", 2, 0.8d)
            },
            4);

        var item = await quizBank.SelectAsync(
            context,
            "interest",
            CancellationToken.None);

        Assert.NotNull(item);
        Assert.Equal("interest-quiz", item.ItemId);
    }

    [Fact]
    public async Task QuizAnswerUsesBackendKeyAndBypassesLlmJudge()
    {
        var store = new InMemoryFrameworkStore("risk-return");
        var quizBank = new InMemoryQuizSelector(
            new[]
            {
                QuizDefinition(
                    "risk-quiz",
                    "risk-return",
                    0.5d,
                    "correct-answer")
            });
        var pipeline = new ObservationPipeline(
            Array.Empty<IObservationMapper>(),
            new ThrowingAssessmentJudge(),
            new BayesianKnowledgeTracingModel(),
            new Ucb1AdaptivePolicy(),
            new MasteryThresholdInterventionDecider(),
            new[] { new FixedSubfieldAgent() },
            quizBank,
            quizBank,
            store,
            store,
            store,
            store);

        var result = await pipeline.ProcessAsync(
            QuizObservation(
                "risk-quiz",
                "wrong-answer",
                clientClaimsCorrect: true),
            CancellationToken.None);

        var evidence = Assert.Single(result.Assessment!.Evidence);
        Assert.False(evidence.IsCorrect);
        var mastery = Assert.Single(result.Mastery);
        Assert.Equal(1, mastery.ObservationCount);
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
            Kind = ObservationKind.GameEvent,
            PayloadJson = "{}"
        };

    private static ObservationEnvelope QuizObservation(
        string itemId,
        string answer,
        bool clientClaimsCorrect) =>
        new()
        {
            EventId = Guid.NewGuid().ToString("N"),
            CorrelationId = "correlation-quiz",
            SessionId = "session-1",
            PlayerId = "player-1",
            Kind = ObservationKind.QuizAnswer,
            PayloadJson = JsonSerializer.Serialize(
                new
                {
                    ItemId = itemId,
                    Answer = answer,
                    IsCorrect = clientClaimsCorrect
                })
        };

    private static QuizItemDefinition QuizDefinition(
        string itemId,
        string subfieldId,
        double difficulty,
        params string[] acceptedAnswers) =>
        new(
            new QuizItem
            {
                ItemId = itemId,
                Prompt = itemId,
                KnowledgeComponentId = subfieldId,
                Difficulty = difficulty
            },
            acceptedAnswers);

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

    private sealed class FixedAssessmentJudge : IAssessmentJudge
    {
        public Task<Assessment> AssessAsync(
            ObservationEnvelope observation,
            CancellationToken cancellationToken) =>
            Task.FromResult(
                new Assessment
                {
                    EventId = observation.EventId,
                    Evidence =
                    {
                        new KnowledgeEvidence
                        {
                            KnowledgeComponentId = "risk-return",
                            IsCorrect = true,
                            Confidence = 1d
                        }
                    }
                });
    }

    private sealed class ThrowingAssessmentJudge : IAssessmentJudge
    {
        public Task<Assessment> AssessAsync(
            ObservationEnvelope observation,
            CancellationToken cancellationToken) =>
            throw new InvalidOperationException(
                "Quiz answers must bypass the LLM judge.");
    }

    private sealed class FixedSubfieldAgent : ISubfieldAgent
    {
        public string SubfieldId => "risk-return";

        public Task<AgentResponse> RespondAsync(
            AgentContext context,
            CancellationToken cancellationToken) =>
            Task.FromResult(
                new AgentResponse(
                    InterventionKind.ChatResponse,
                    """{"message":"test"}""",
                    context.Memory));
    }

    private sealed class FixedLlmProvider : ILLMProvider
    {
        private readonly object _result;

        public FixedLlmProvider(object result)
        {
            _result = result;
        }

        public Task<T?> CompleteStructuredAsync<T>(
            string systemPrompt,
            string userPrompt,
            CancellationToken cancellationToken)
            where T : class =>
            Task.FromResult((T?)_result);
    }
}
