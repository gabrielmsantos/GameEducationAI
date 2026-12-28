using System.Collections.Generic;
using GameEducationAI.Contracts;
using UnityEngine;

namespace GameEducationAI.Unity
{
    public interface IInterventionHandler
    {
        InterventionKind Kind { get; }
        void Handle(InterventionEnvelope intervention);
    }

    public sealed class InterventionDispatcher : MonoBehaviour
    {
        [SerializeField]
        private List<MonoBehaviour> handlers = new List<MonoBehaviour>();

        private readonly Dictionary<
            InterventionKind,
            IInterventionHandler> registeredHandlers =
            new Dictionary<InterventionKind, IInterventionHandler>();

        private void Awake()
        {
            registeredHandlers.Clear();

            foreach (var behaviour in handlers)
            {
                if (behaviour is IInterventionHandler handler)
                {
                    registeredHandlers[handler.Kind] = handler;
                }
            }
        }

        public bool Dispatch(InterventionEnvelope intervention)
        {
            if (intervention == null ||
                !registeredHandlers.TryGetValue(
                    intervention.Kind,
                    out var handler))
            {
                return false;
            }

            handler.Handle(intervention);
            return true;
        }
    }
}
