using Modules.AnalyticsSystems;
using UnityEngine;

public interface IGameAnalytics
{
    void StartArtefactAttempt(string artefactId);
    void ResetArtefactAttemptTimer();
    void CompleteArtefactAttempt(string artefactId, int totalCompletedCount, bool isFirstTimeCompletion);
    void CancelArtefactAttempt();
    void StartStoryRead(string artefactId, string sourceScreen);
    void StopStoryRead(string sourceScreenPrefix);
}

public readonly struct ArtefactPlaytimeEvent : IAnalyticsEvent
{
    public string EventName => "artefactPlaytime";

    private readonly string _artefactId;
    private readonly float _durationSeconds;
    private readonly bool _isCompleted;

    public ArtefactPlaytimeEvent(string artefactId, float durationSeconds, bool isCompleted)
    {
        _artefactId = artefactId;
        _durationSeconds = Mathf.Round(durationSeconds * 10f) / 10f;
        _isCompleted = isCompleted;
    }

    public void WriteParameters(IAnalyticsParameterWriter writer)
    {
        writer.Set("artefactId", _artefactId);
        writer.Set("durationSeconds", _durationSeconds);
        writer.Set("isCompleted", _isCompleted);
    }
}

public readonly struct ArtefactCompletedEvent : IAnalyticsEvent
{
    public string EventName => "artefactCompleted";

    private readonly string _artefactId;
    private readonly int _totalCompletedCount;
    private readonly float _clearTimeSeconds;

    public ArtefactCompletedEvent(string artefactId, int totalCompletedCount, float clearTimeSeconds)
    {
        _artefactId = artefactId;
        _totalCompletedCount = totalCompletedCount;
        _clearTimeSeconds = Mathf.Round(clearTimeSeconds * 10f) / 10f;
    }

    public void WriteParameters(IAnalyticsParameterWriter writer)
    {
        writer.Set("artefactId", _artefactId);
        writer.Set("totalCompletedCount", _totalCompletedCount);
        writer.Set("clearTimeSeconds", _clearTimeSeconds);
    }
}

public readonly struct ArtefactStoryReadEvent : IAnalyticsEvent
{
    public string EventName => "artefactStoryRead";

    private readonly string _artefactId;
    private readonly float _readDurationSeconds;
    private readonly string _sourceScreen;

    public ArtefactStoryReadEvent(string artefactId, float readDurationSeconds, string sourceScreen)
    {
        _artefactId = artefactId;
        _readDurationSeconds = Mathf.Round(readDurationSeconds * 10f) / 10f;
        _sourceScreen = sourceScreen;
    }

    public void WriteParameters(IAnalyticsParameterWriter writer)
    {
        writer.Set("artefactId", _artefactId);
        writer.Set("readDurationSeconds", _readDurationSeconds);
        writer.Set("sourceScreen", _sourceScreen);
    }
}