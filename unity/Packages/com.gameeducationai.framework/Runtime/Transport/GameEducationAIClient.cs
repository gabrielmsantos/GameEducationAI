using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using GameEducationAI.Contracts;
using UnityEngine;
using UnityEngine.Networking;

namespace GameEducationAI.Unity
{
    public sealed class GameEducationAIClient : MonoBehaviour
    {
        [Serializable]
        private sealed class ProcessingResponse
        {
            public bool IsDuplicate;
            public InterventionEnvelope Intervention;
        }

        [SerializeField]
        private GameEducationAISettings settings;

        [SerializeField]
        private InterventionDispatcher interventionDispatcher;

        private readonly Queue<ObservationEnvelope> pending =
            new Queue<ObservationEnvelope>();
        private bool isSending;

        public event Action<string> TransportFailed;
        public event Action<InterventionEnvelope> InterventionReceived;

        public int PendingCount => pending.Count;

        public bool Publish(ObservationEnvelope observation)
        {
            if (settings == null ||
                !settings.DataCollectionEnabled ||
                observation == null)
            {
                return false;
            }

            CompleteEnvelope(observation);

            while (pending.Count >= settings.BufferLimit)
            {
                pending.Dequeue();
            }

            pending.Enqueue(observation);
            RetryPending();
            return true;
        }

        public void RetryPending()
        {
            if (!isSending && pending.Count > 0)
            {
                StartCoroutine(SendPending());
            }
        }

        private IEnumerator SendPending()
        {
            isSending = true;

            while (pending.Count > 0)
            {
                var observation = pending.Peek();
                var json = JsonUtility.ToJson(observation);
                var endpoint = settings.ServiceUrl + "/v1/observations";

                using (var request = new UnityWebRequest(
                           endpoint,
                           UnityWebRequest.kHttpVerbPOST))
                {
                    request.uploadHandler = new UploadHandlerRaw(
                        Encoding.UTF8.GetBytes(json));
                    request.downloadHandler = new DownloadHandlerBuffer();
                    request.timeout = settings.TimeoutSeconds;
                    request.SetRequestHeader(
                        "Content-Type",
                        "application/json");

                    yield return request.SendWebRequest();

                    if (request.result != UnityWebRequest.Result.Success)
                    {
                        TransportFailed?.Invoke(request.error);
                        break;
                    }

                    pending.Dequeue();
                    HandleResponse(request.downloadHandler.text);
                }
            }

            isSending = false;
        }

        private void HandleResponse(string json)
        {
            if (string.IsNullOrWhiteSpace(json))
            {
                return;
            }

            var response = JsonUtility.FromJson<ProcessingResponse>(json);
            if (response == null || response.Intervention == null)
            {
                return;
            }

            InterventionReceived?.Invoke(response.Intervention);
            interventionDispatcher?.Dispatch(response.Intervention);
        }

        private static void CompleteEnvelope(ObservationEnvelope observation)
        {
            if (string.IsNullOrWhiteSpace(observation.EventId))
            {
                observation.EventId = Guid.NewGuid().ToString("N");
            }

            if (string.IsNullOrWhiteSpace(observation.CorrelationId))
            {
                observation.CorrelationId = observation.EventId;
            }

            if (observation.OccurredAtUnixMs <= 0)
            {
                observation.OccurredAtUnixMs =
                    DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            }
        }
    }
}
