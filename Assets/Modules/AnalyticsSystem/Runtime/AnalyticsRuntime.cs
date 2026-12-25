using System;
using System.Collections.Generic;
using System.Text;
using System.Threading.Tasks;
using UnityEngine;

namespace Modules.AnalyticsSystems
{
    public sealed class AnalyticsRuntime : IAnalyticsDispatcher, IAnalyticsConsentController
    {
        private const int MaxPreInitBuffer = 32;

        private readonly IAnalyticsProvider _provider;
        private readonly AnalyticsConfig _config;
        private readonly Queue<IAnalyticsEvent> _preInitQueue = new Queue<IAnalyticsEvent>();

        private bool _isInitialized;
        public bool HasConsent { get; private set; }
        public bool IsReady => _isInitialized && HasConsent;

        public AnalyticsRuntime(IAnalyticsProvider provider, AnalyticsConfig config)
        {
            _provider = provider ?? throw new ArgumentNullException(nameof(provider));
            _config = config != null ? config : ScriptableObject.CreateInstance<AnalyticsConfig>();
        }

        public async Task InitializeAsync()
        {
            if (_isInitialized) return;

            try
            {
                await _provider.InitializeAsync(_config);
                _isInitialized = true;

                if (_config.autoGrantConsentOnStartup)
                {
                    SetConsent(true);
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[Analytics] Provider initialization failed: {ex.Message}");
            }
        }

        public void SetConsent(bool isGranted)
        {
            HasConsent = isGranted;

            if (!_isInitialized) return;

            _provider.SetConsent(isGranted);

            if (isGranted)
            {
                while (_preInitQueue.Count > 0)
                {
                    _provider.RecordEvent(_preInitQueue.Dequeue());
                }
            }
            else
            {
                _preInitQueue.Clear();
            }
        }

        public void Dispatch(IAnalyticsEvent analyticsEvent)
        {
            if (analyticsEvent == null) return;

            if (!_isInitialized)
            {
                if (_preInitQueue.Count < MaxPreInitBuffer)
                {
                    _preInitQueue.Enqueue(analyticsEvent);
                }
                return;
            }

            if (!HasConsent) return;

            _provider.RecordEvent(analyticsEvent);
        }

        public void Flush()
        {
            if (!IsReady) return;
            _provider.Flush();
        }
    }

    public sealed class CompositeAnalyticsProvider : IAnalyticsProvider
    {
        private readonly IReadOnlyList<IAnalyticsProvider> _providers;

        public CompositeAnalyticsProvider(params IAnalyticsProvider[] providers)
        {
            _providers = providers ?? Array.Empty<IAnalyticsProvider>();
        }

        public async Task InitializeAsync(AnalyticsConfig config)
        {
            for (int i = 0; i < _providers.Count; i++)
            {
                await _providers[i].InitializeAsync(config);
            }
        }

        public void SetConsent(bool isGranted)
        {
            for (int i = 0; i < _providers.Count; i++)
            {
                _providers[i].SetConsent(isGranted);
            }
        }

        public void RecordEvent(IAnalyticsEvent analyticsEvent)
        {
            for (int i = 0; i < _providers.Count; i++)
            {
                _providers[i].RecordEvent(analyticsEvent);
            }
        }

        public void Flush()
        {
            for (int i = 0; i < _providers.Count; i++)
            {
                _providers[i].Flush();
            }
        }
    }

    public sealed class ConsoleAnalyticsProvider : IAnalyticsProvider
    {
        private readonly StringBuilder _sb = new StringBuilder(128);
        private bool _hasConsent;

        public Task InitializeAsync(AnalyticsConfig config) => Task.CompletedTask;

        public void SetConsent(bool isGranted) => _hasConsent = isGranted;

        public void RecordEvent(IAnalyticsEvent analyticsEvent)
        {
            if (!_hasConsent) return;

            _sb.Clear();
            _sb.Append("[Analytics] ").Append(analyticsEvent.EventName).Append(" { ");
            analyticsEvent.WriteParameters(new StringBuilderWriter(_sb));
            _sb.Append("}");
            Debug.Log(_sb.ToString());
        }

        public void Flush() { }

        private readonly struct StringBuilderWriter : IAnalyticsParameterWriter
        {
            private readonly StringBuilder _target;
            public StringBuilderWriter(StringBuilder target) => _target = target;

            public void Set(string key, string value) => _target.Append(key).Append("=\"").Append(value).Append("\" ");
            public void Set(string key, int value) => _target.Append(key).Append('=').Append(value).Append(' ');
            public void Set(string key, float value) => _target.Append(key).Append('=').Append(value.ToString("0.##")).Append(' ');
            public void Set(string key, bool value) => _target.Append(key).Append('=').Append(value ? "true" : "false").Append(' ');
        }
    }
}