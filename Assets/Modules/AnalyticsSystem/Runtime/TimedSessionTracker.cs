using System;
using System.Collections.Generic;
using UnityEngine;

namespace Modules.AnalyticsSystems
{
    public sealed class TimedSessionTracker : ITimedSessionTracker
    {
        private sealed class ActiveSession
        {
            public string Channel;
            public string SubjectId;
            public string SubContext;
            public float ElapsedSeconds;
            public SessionTimerPolicy Policy;
        }

        private readonly IInputActivitySource _inputActivity;
        private readonly IScreenContextReader _screenReader;
        private readonly Dictionary<string, ActiveSession> _sessions = new Dictionary<string, ActiveSession>();

        private float _secondsSinceLastInput;

        public TimedSessionTracker(IInputActivitySource inputActivity, IScreenContextReader screenReader)
        {
            _inputActivity = inputActivity;
            _screenReader = screenReader;
        }

        public void Tick(float deltaTime, float unscaledDeltaTime)
        {
            if (_inputActivity != null && _inputActivity.HasActivityThisFrame())
            {
                _secondsSinceLastInput = 0f;
            }
            else
            {
                _secondsSinceLastInput += unscaledDeltaTime;
            }

            foreach (var kvp in _sessions)
            {
                ActiveSession session = kvp.Value;
                SessionTimerPolicy policy = session.Policy;

                if (policy.RequireAppFocus && !Application.isFocused) continue;
                if (policy.PauseOnZeroTimeScale && Time.timeScale <= 0f) continue;
                if (policy.IdleTimeoutSeconds > 0f && _secondsSinceLastInput >= policy.IdleTimeoutSeconds) continue;
                if (policy.BlockingOverlays != null && _screenReader != null && _screenReader.IsAnyOverlayActive(policy.BlockingOverlays)) continue;

                session.ElapsedSeconds += policy.PauseOnZeroTimeScale ? deltaTime : unscaledDeltaTime;
            }
        }

        public bool StartSession(
            string channel,
            string subjectId,
            string subContext,
            SessionTimerPolicy policy,
            out TimedSessionResult interruptedSession)
        {
            interruptedSession = default;
            if (string.IsNullOrEmpty(channel) || string.IsNullOrEmpty(subjectId)) return false;

            bool hadPrevious = false;
            if (_sessions.TryGetValue(channel, out ActiveSession existing))
            {
                // Ignore duplicate start call for the exact same subject + context
                if (existing.SubjectId == subjectId && existing.SubContext == subContext)
                    return false;

                interruptedSession = ToResult(existing);
                hadPrevious = true;
                existing.SubjectId = subjectId;
                existing.SubContext = subContext;
                existing.ElapsedSeconds = 0f;
                existing.Policy = policy;
                return hadPrevious;
            }

            _sessions[channel] = new ActiveSession
            {
                Channel = channel,
                SubjectId = subjectId,
                SubContext = subContext,
                ElapsedSeconds = 0f,
                Policy = policy
            };
            return false;
        }

        public void ResetSession(string channel)
        {
            if (_sessions.TryGetValue(channel, out ActiveSession session))
            {
                session.ElapsedSeconds = 0f;
            }
        }

        public bool TryEndSession(string channel, out TimedSessionResult result, string requiredSubContextPrefix = null)
        {
            result = default;
            if (!_sessions.TryGetValue(channel, out ActiveSession session)) return false;

            if (!string.IsNullOrEmpty(requiredSubContextPrefix) &&
                (session.SubContext == null || !session.SubContext.StartsWith(requiredSubContextPrefix, StringComparison.Ordinal)))
            {
                return false;
            }

            result = ToResult(session);
            _sessions.Remove(channel);
            return true;
        }

        public void EndAllSessions(List<TimedSessionResult> resultsBuffer)
        {
            if (resultsBuffer != null)
            {
                foreach (var kvp in _sessions)
                {
                    resultsBuffer.Add(ToResult(kvp.Value));
                }
            }
            _sessions.Clear();
        }

        private static TimedSessionResult ToResult(ActiveSession s) =>
            new TimedSessionResult(s.Channel, s.SubjectId, s.SubContext, s.ElapsedSeconds);
    }
}