using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;

namespace Modules.AnalyticsSystems
{
    /// <summary>
    /// Type-safe primitive parameter writer (avoids dictionary boxing and unsupported payload types).
    /// </summary>
    public interface IAnalyticsParameterWriter
    {
        void Set(string key, string value);
        void Set(string key, int value);
        void Set(string key, float value);
        void Set(string key, bool value);
    }

    public interface IAnalyticsEvent
    {
        string EventName { get; }
        void WriteParameters(IAnalyticsParameterWriter writer);
    }

    public interface IAnalyticsProvider
    {
        Task InitializeAsync(AnalyticsConfig config);
        void SetConsent(bool isGranted);
        void RecordEvent(IAnalyticsEvent analyticsEvent);
        void Flush();
    }

    public interface IAnalyticsDispatcher
    {
        bool IsReady { get; }
        void Dispatch(IAnalyticsEvent analyticsEvent);
        void Flush();
    }

    public interface IAnalyticsConsentController
    {
        bool HasConsent { get; }
        void SetConsent(bool isGranted);
    }

    public interface IScreenContextReader
    {
        string CurrentScreen { get; }
        bool IsAnyOverlayActive(IReadOnlyCollection<string> screenNames);
    }

    public interface IScreenContextTracker : IScreenContextReader
    {
        void RegisterSceneAlias(string sceneName, string defaultScreenName);
        void SetBaseScreen(string screenName);
        void PushOverlay(string screenName);
        void PopOverlay(string screenName);
        void ClearOverlays();
    }

    public interface IInputActivitySource
    {
        bool HasActivityThisFrame();
        bool TryGetPointerDown(out Vector2 screenPosition);
        bool TryGetPointerUp(out Vector2 screenPosition);
    }

    public readonly struct SessionTimerPolicy
    {
        public readonly bool RequireAppFocus;
        public readonly bool PauseOnZeroTimeScale;
        public readonly float IdleTimeoutSeconds;
        public readonly IReadOnlyCollection<string> BlockingOverlays;

        public SessionTimerPolicy(
            bool requireAppFocus = true,
            bool pauseOnZeroTimeScale = false,
            float idleTimeoutSeconds = 60f,
            IReadOnlyCollection<string> blockingOverlays = null)
        {
            RequireAppFocus = requireAppFocus;
            PauseOnZeroTimeScale = pauseOnZeroTimeScale;
            IdleTimeoutSeconds = idleTimeoutSeconds;
            BlockingOverlays = blockingOverlays;
        }
    }

    public readonly struct TimedSessionResult
    {
        public readonly string Channel;
        public readonly string SubjectId;
        public readonly string SubContext;
        public readonly float DurationSeconds;

        public TimedSessionResult(string channel, string subjectId, string subContext, float durationSeconds)
        {
            Channel = channel;
            SubjectId = subjectId;
            SubContext = subContext;
            DurationSeconds = durationSeconds;
        }
    }

    public interface ITimedSessionTracker
    {
        void Tick(float deltaTime, float unscaledDeltaTime);
        bool StartSession(string channel, string subjectId, string subContext, SessionTimerPolicy policy, out TimedSessionResult interruptedSession);
        void ResetSession(string channel);
        bool TryEndSession(string channel, out TimedSessionResult result, string requiredSubContextPrefix = null);
        void EndAllSessions(List<TimedSessionResult> resultsBuffer);
    }
}