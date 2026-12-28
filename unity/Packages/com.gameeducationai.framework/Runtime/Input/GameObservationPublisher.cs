using System;
using GameEducationAI.Contracts;
using UnityEngine;

namespace GameEducationAI.Unity
{
    public sealed class GameObservationPublisher : MonoBehaviour
    {
        [Serializable]
        private sealed class ChatPayload
        {
            public string Message;
        }

        [Serializable]
        private sealed class QuizPayload
        {
            public string ItemId;
            public string Answer;
            public bool IsCorrect;
        }

        [SerializeField]
        private GameEducationAIClient client;

        [SerializeField]
        private string sessionId = string.Empty;

        [SerializeField]
        private string playerId = string.Empty;

        public void SetIdentity(string session, string player)
        {
            sessionId = session;
            playerId = player;
        }

        public bool PublishGameEvent(
            string payloadJson,
            PlayerSnapshot snapshot = null) =>
            Publish(
                ObservationKind.GameEvent,
                payloadJson,
                snapshot);

        public bool PublishChat(
            string message,
            PlayerSnapshot snapshot = null) =>
            Publish(
                ObservationKind.ChatMessage,
                JsonUtility.ToJson(new ChatPayload { Message = message }),
                snapshot);

        public bool PublishQuizAnswer(
            string itemId,
            string answer,
            bool isCorrect,
            PlayerSnapshot snapshot = null) =>
            Publish(
                ObservationKind.QuizAnswer,
                JsonUtility.ToJson(
                    new QuizPayload
                    {
                        ItemId = itemId,
                        Answer = answer,
                        IsCorrect = isCorrect
                    }),
                snapshot);

        public bool Publish(
            ObservationKind kind,
            string payloadJson,
            PlayerSnapshot snapshot = null)
        {
            if (client == null ||
                string.IsNullOrWhiteSpace(sessionId) ||
                string.IsNullOrWhiteSpace(playerId))
            {
                return false;
            }

            return client.Publish(
                new ObservationEnvelope
                {
                    SessionId = sessionId,
                    PlayerId = playerId,
                    Kind = kind,
                    PayloadJson = string.IsNullOrWhiteSpace(payloadJson)
                        ? "{}"
                        : payloadJson,
                    Snapshot = snapshot ?? new PlayerSnapshot()
                });
        }
    }
}
