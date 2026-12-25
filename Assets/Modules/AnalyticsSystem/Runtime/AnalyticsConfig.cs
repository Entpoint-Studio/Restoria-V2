using UnityEngine;

namespace Modules.AnalyticsSystems
{
    [CreateAssetMenu(fileName = "AnalyticsConfig", menuName = "Modules/Analytics/Analytics Config")]
    public class AnalyticsConfig : ScriptableObject
    {
        [Header("Environment")]
        public string developmentEnvironment = "development";
        public string productionEnvironment = "production";
        public bool useDevelopmentInEditorAndDebugBuilds = true;

        [Header("Privacy & Debugging")]
        [Tooltip("Disable if your game shows a GDPR/privacy consent popup before collecting data.")]
        public bool autoGrantConsentOnStartup = true;
        public bool logEventsToConsoleInDev = true;

        [Header("Idle / AFK Thresholds (Seconds)")]
        public float gameplayIdleTimeoutSeconds = 60f;
        public float readingIdleTimeoutSeconds = 120f;
        public float minRecordedDurationSeconds = 1f;

        [Header("2D Screen Heatmap")]
        public bool enableScreenHeatmap = true;
        [Range(0f, 1f)] public float heatmapUserSampleRate = 1f;
        public float minHeatmapIntervalSeconds = 0.4f;
        public int maxHeatmapEventsPerSession = 200;
        public float dragThresholdPixels = 30f;
    }
}