using UnityEngine;

namespace GameEducationAI.Unity
{
    [CreateAssetMenu(
        fileName = "GameEducationAISettings",
        menuName = "Game Education AI/Settings")]
    public sealed class GameEducationAISettings : ScriptableObject
    {
        [SerializeField]
        private string serviceUrl = "http://localhost:5000";

        [SerializeField]
        [Min(1)]
        private int timeoutSeconds = 10;

        [SerializeField]
        [Min(1)]
        private int bufferLimit = 100;

        [SerializeField]
        private bool dataCollectionEnabled = true;

        public string ServiceUrl => serviceUrl.TrimEnd('/');
        public int TimeoutSeconds => timeoutSeconds;
        public int BufferLimit => bufferLimit;
        public bool DataCollectionEnabled => dataCollectionEnabled;
    }
}
