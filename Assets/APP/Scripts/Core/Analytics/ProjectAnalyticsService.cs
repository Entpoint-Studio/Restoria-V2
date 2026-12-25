using System;
using System.Collections.Generic;
using Modules.AnalyticsSystems;
using UnityEngine;
using VContainer.Unity;

/// <summary>
/// Reuses your project's single-sample UserInputActivityMonitor for AFK checks.
/// </summary>
public sealed class ProjectInputActivitySource : InputSystemActivitySource
{
    public override bool HasActivityThisFrame() => UserInputActivityMonitor.HasAnyInputThisFrame();
}

public sealed class ProjectAnalyticsService : IGameAnalytics, IInitializable, ITickable, IDisposable
{
    private const string GameplayChannel = "gameplay";
    private const string StoryChannel = "story";

    private static readonly string[] GameplayBlockingScreens = { "PauseMenu", "Settings", "EndgameUI" };

    private readonly AnalyticsConfig _config;
    private readonly AnalyticsRuntime _runtime;
    private readonly IScreenContextTracker _screenTracker;
    private readonly ITimedSessionTracker _sessionTracker;
    private readonly ScreenHeatmapTracker _heatmapTracker;

    private readonly SessionTimerPolicy _gameplayPolicy;
    private readonly SessionTimerPolicy _storyPolicy;
    private readonly List<TimedSessionResult> _shutdownBuffer = new List<TimedSessionResult>(4);
    private readonly HashSet<string> _sentFunnelSteps = new HashSet<string>();

    public ProjectAnalyticsService(
        AnalyticsConfig config,
        AnalyticsRuntime runtime,
        IScreenContextTracker screenTracker,
        ITimedSessionTracker sessionTracker,
        ScreenHeatmapTracker heatmapTracker)
    {
        _config = config;
        _runtime = runtime;
        _screenTracker = screenTracker;
        _sessionTracker = sessionTracker;
        _heatmapTracker = heatmapTracker;

        _gameplayPolicy = new SessionTimerPolicy(
            requireAppFocus: true,
            pauseOnZeroTimeScale: true,
            idleTimeoutSeconds: _config.gameplayIdleTimeoutSeconds,
            blockingOverlays: GameplayBlockingScreens);

        _storyPolicy = new SessionTimerPolicy(
            requireAppFocus: true,
            pauseOnZeroTimeScale: false,
            idleTimeoutSeconds: _config.readingIdleTimeoutSeconds);
    }

    public void Initialize()
    {
        _screenTracker.RegisterSceneAlias("MainMenu", "LevelSelection");

        AnalyticsEvents.OnScreenOpened += _screenTracker.PushOverlay;
        AnalyticsEvents.OnScreenClosed += _screenTracker.PopOverlay;
        AnalyticsEvents.OnStoryReadStarted += StartStoryRead;
        AnalyticsEvents.OnStoryReadStopped += StopStoryRead;
        AnalyticsEvents.OnFunnelStepReached += TrackFunnelStep;
        Application.quitting += HandleApplicationQuitting;

        _ = _runtime.InitializeAsync();
    }

    public void Dispose()
    {
        AnalyticsEvents.OnScreenOpened -= _screenTracker.PushOverlay;
        AnalyticsEvents.OnScreenClosed -= _screenTracker.PopOverlay;
        AnalyticsEvents.OnStoryReadStarted -= StartStoryRead;
        AnalyticsEvents.OnStoryReadStopped -= StopStoryRead;
        AnalyticsEvents.OnFunnelStepReached -= TrackFunnelStep;
        Application.quitting -= HandleApplicationQuitting;

        FlushOpenSessionsAndUpload();
    }

    public void Tick()
    {
        _sessionTracker.Tick(Time.deltaTime, Time.unscaledDeltaTime);
        _heatmapTracker.Tick();
    }

    public void StartArtefactAttempt(string artefactId)
    {
        if (_sessionTracker.StartSession(GameplayChannel, artefactId, null, _gameplayPolicy, out TimedSessionResult interrupted))
        {
            DispatchPlaytimeIfValid(interrupted, isCompleted: false);
        }
    }

    public void ResetArtefactAttemptTimer() => _sessionTracker.ResetSession(GameplayChannel);

    public void CompleteArtefactAttempt(string artefactId, int totalCompletedCount, bool isFirstTimeCompletion)
    {
        float duration = 0f;
        if (_sessionTracker.TryEndSession(GameplayChannel, out TimedSessionResult result))
        {
            duration = result.DurationSeconds;
            if (string.IsNullOrEmpty(artefactId)) artefactId = result.SubjectId;
        }

        if (string.IsNullOrEmpty(artefactId)) return;

        if (isFirstTimeCompletion)
        {
            _runtime.Dispatch(new ArtefactCompletedEvent(artefactId, totalCompletedCount, duration));
        }

        if (duration >= _config.minRecordedDurationSeconds)
        {
            _runtime.Dispatch(new ArtefactPlaytimeEvent(artefactId, duration, isCompleted: true));
        }
    }

    public void CancelArtefactAttempt()
    {
        if (_sessionTracker.TryEndSession(GameplayChannel, out TimedSessionResult result))
        {
            DispatchPlaytimeIfValid(result, isCompleted: false);
        }
    }

    public void StartStoryRead(string artefactId, string sourceScreen)
    {
        if (_sessionTracker.StartSession(StoryChannel, artefactId, sourceScreen, _storyPolicy, out TimedSessionResult interrupted))
        {
            DispatchStoryIfValid(interrupted);
        }
    }

    public void StopStoryRead(string sourceScreenPrefix)
    {
        if (_sessionTracker.TryEndSession(StoryChannel, out TimedSessionResult result, sourceScreenPrefix))
        {
            DispatchStoryIfValid(result);
        }
    }

    public void TrackFunnelStep(string stepName, string artefactId = "")
    {
        if (string.IsNullOrEmpty(stepName)) return;

        string key = $"{stepName}:{artefactId}";
        if (!_sentFunnelSteps.Add(key)) return;

        _runtime.Dispatch(new FunnelStepEvent(stepName, artefactId));
    }

    private void DispatchPlaytimeIfValid(TimedSessionResult result, bool isCompleted)
    {
        if (string.IsNullOrEmpty(result.SubjectId) || result.DurationSeconds < _config.minRecordedDurationSeconds)
            return;

        _runtime.Dispatch(new ArtefactPlaytimeEvent(result.SubjectId, result.DurationSeconds, isCompleted));
    }

    private void DispatchStoryIfValid(TimedSessionResult result)
    {
        if (string.IsNullOrEmpty(result.SubjectId) || result.DurationSeconds < _config.minRecordedDurationSeconds)
            return;

        _runtime.Dispatch(new ArtefactStoryReadEvent(result.SubjectId, result.DurationSeconds, result.SubContext));
    }

    private void HandleApplicationQuitting() => FlushOpenSessionsAndUpload();

    private void FlushOpenSessionsAndUpload()
    {
        _shutdownBuffer.Clear();
        _sessionTracker.EndAllSessions(_shutdownBuffer);

        for (int i = 0; i < _shutdownBuffer.Count; i++)
        {
            TimedSessionResult s = _shutdownBuffer[i];
            if (s.Channel == GameplayChannel) DispatchPlaytimeIfValid(s, isCompleted: false);
            else if (s.Channel == StoryChannel) DispatchStoryIfValid(s);
        }

        _runtime.Flush();
    }
}