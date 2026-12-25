using System.Threading.Tasks;
using Unity.Services.Analytics;
using Unity.Services.Core;
using Unity.Services.Core.Environments;
using UnityEngine;
using UnityEngine.UnityConsent;

namespace Modules.AnalyticsSystems
{
    public sealed class UnityAnalyticsProvider : IAnalyticsProvider
    {
        private bool _isInitialized;

        public async Task InitializeAsync(AnalyticsConfig config)
        {
            if (_isInitialized) return;

            var options = new InitializationOptions();
            bool isDevRun = Application.isEditor || Debug.isDebugBuild;
            string env = (isDevRun && config.useDevelopmentInEditorAndDebugBuilds)
                ? config.developmentEnvironment
                : config.productionEnvironment;

            if (!string.IsNullOrEmpty(env))
            {
                options.SetEnvironmentName(env);
            }

            await UnityServices.InitializeAsync(options);
            _isInitialized = true;
        }

        public void SetConsent(bool isGranted)
        {
            if (!_isInitialized) return;

            ConsentState state = EndUserConsent.GetConsentState();
            state.AnalyticsIntent = isGranted ? ConsentStatus.Granted : ConsentStatus.Denied;
            EndUserConsent.SetConsentState(state);
        }

        public void RecordEvent(IAnalyticsEvent analyticsEvent)
        {
            if (!_isInitialized || analyticsEvent == null) return;

            var customEvent = new CustomEvent(analyticsEvent.EventName);
            analyticsEvent.WriteParameters(new UnityCustomEventWriter(customEvent));
            AnalyticsService.Instance.RecordEvent(customEvent);
        }

        public void Flush()
        {
            if (!_isInitialized) return;

            try { AnalyticsService.Instance.Flush(); }
            catch { /* Ignore teardown flush errors */ }
        }

        private readonly struct UnityCustomEventWriter : IAnalyticsParameterWriter
        {
            private readonly CustomEvent _target;
            public UnityCustomEventWriter(CustomEvent target) => _target = target;

            public void Set(string key, string value) => _target.Add(key, value ?? string.Empty);
            public void Set(string key, int value) => _target.Add(key, value);
            public void Set(string key, float value) => _target.Add(key, value);
            public void Set(string key, bool value) => _target.Add(key, value);
        }
    }
}