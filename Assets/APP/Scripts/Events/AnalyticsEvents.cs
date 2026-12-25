using System;
using UnityEngine;

public static class AnalyticsEvents
{
    public static event Action<string> OnScreenOpened;
    public static event Action<string> OnScreenClosed;
    public static event Action<string, string> OnStoryReadStarted;
    public static event Action<string> OnStoryReadStopped;
    public static event Action<string, string> OnFunnelStepReached;

    public static void TriggerScreenOpened(string screenName) => OnScreenOpened?.Invoke(screenName);
    public static void TriggerScreenClosed(string screenName) => OnScreenClosed?.Invoke(screenName);
    public static void TriggerStoryReadStarted(string artefactId, string sourceScreen) => OnStoryReadStarted?.Invoke(artefactId, sourceScreen);
    public static void TriggerStoryReadStopped(string sourceScreenPrefix) => OnStoryReadStopped?.Invoke(sourceScreenPrefix);
    public static void TriggerFunnelStep(string stepName, string artefactId = "") => OnFunnelStepReached?.Invoke(stepName, artefactId);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Init()
    {
        OnScreenOpened = null;
        OnScreenClosed = null;
        OnStoryReadStarted = null;
        OnStoryReadStopped = null;
        OnFunnelStepReached = null;
    }
}