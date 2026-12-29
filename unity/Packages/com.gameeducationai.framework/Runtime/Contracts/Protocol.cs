using System;
using System.Collections.Generic;

namespace GameEducationAI.Contracts
{
    public enum ObservationKind
    {
        GameEvent,
        ChatMessage,
        QuizAnswer
    }

    public enum InterventionKind
    {
        None,
        ChatResponse,
        ProactiveChat,
        LevelAdaptation,
        QuizItem
    }

    public enum AdaptiveAction
    {
        Wait,
        Intervene,
        PresentQuiz
    }

    [Serializable]
    public sealed class KeyValueEntry
    {
        public string Key = string.Empty;
        public string Value = string.Empty;
    }

    [Serializable]
    public sealed class NumericMetric
    {
        public string Key = string.Empty;
        public double Value;
    }

    [Serializable]
    public sealed class PlayerSnapshot
    {
        public List<KeyValueEntry> Properties = new List<KeyValueEntry>();
        public List<NumericMetric> Metrics = new List<NumericMetric>();
    }

    [Serializable]
    public sealed class ObservationEnvelope
    {
        public string SchemaVersion = "1.0";
        public string EventId = string.Empty;
        public string CorrelationId = string.Empty;
        public string SessionId = string.Empty;
        public string PlayerId = string.Empty;
        public long OccurredAtUnixMs;
        public ObservationKind Kind;
        public string PayloadJson = "{}";
        public PlayerSnapshot Snapshot = new PlayerSnapshot();
        public List<KeyValueEntry> Metadata = new List<KeyValueEntry>();
    }

    [Serializable]
    public sealed class QuizAnswerPayload
    {
        public string ItemId = string.Empty;
        public string Answer = string.Empty;
    }

    [Serializable]
    public sealed class KnowledgeEvidence
    {
        public string KnowledgeComponentId = string.Empty;
        public bool? IsCorrect;
        public double Confidence;
        public string Rationale = string.Empty;
    }

    [Serializable]
    public sealed class Assessment
    {
        public string AssessmentId = string.Empty;
        public string EventId = string.Empty;
        public List<KnowledgeEvidence> Evidence = new List<KnowledgeEvidence>();
    }

    [Serializable]
    public sealed class MasteryEstimate
    {
        public string KnowledgeComponentId = string.Empty;
        public double ProbabilityLearned;
        public int ObservationCount;
        public long UpdatedAtUnixMs;
    }

    [Serializable]
    public sealed class AdaptiveDecision
    {
        public AdaptiveAction Action;
        public string SubfieldId = string.Empty;
        public string Strategy = string.Empty;
        public double Score;
        public string Reason = string.Empty;
    }

    [Serializable]
    public sealed class QuizItem
    {
        public string ItemId = string.Empty;
        public string Prompt = string.Empty;
        public List<string> Options = new List<string>();
        public string KnowledgeComponentId = string.Empty;
        public double Difficulty;
    }

    [Serializable]
    public sealed class InterventionEnvelope
    {
        public string SchemaVersion = "1.0";
        public string InterventionId = string.Empty;
        public string CorrelationId = string.Empty;
        public string SessionId = string.Empty;
        public string PlayerId = string.Empty;
        public long CreatedAtUnixMs;
        public InterventionKind Kind;
        public string PayloadJson = "{}";
        public List<KeyValueEntry> Metadata = new List<KeyValueEntry>();
    }
}
