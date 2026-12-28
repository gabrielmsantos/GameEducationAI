using System;
using GameEducationAI.Contracts;
using GameEducationAI.Unity;
using UnityEngine;
using UnityEngine.Events;

namespace GameEducationAI.Samples
{
    public sealed class ChatInterventionHandler :
        MonoBehaviour,
        IInterventionHandler
    {
        [Serializable]
        private sealed class ChatPayload
        {
            public string message;
        }

        [SerializeField]
        private UnityEvent<string> onMessage;

        public InterventionKind Kind => InterventionKind.ChatResponse;

        public void Handle(InterventionEnvelope intervention)
        {
            var payload = JsonUtility.FromJson<ChatPayload>(
                intervention.PayloadJson);
            if (payload != null && !string.IsNullOrWhiteSpace(payload.message))
            {
                onMessage?.Invoke(payload.message);
            }
        }
    }
}
