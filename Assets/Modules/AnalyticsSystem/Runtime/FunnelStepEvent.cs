namespace Modules.AnalyticsSystems
{
    public readonly struct FunnelStepEvent : IAnalyticsEvent
    {
        public string EventName => "funnelStep";

        private readonly string _stepName;
        private readonly string _artefactId;

        public FunnelStepEvent(string stepName, string artefactId = "")
        {
            _stepName = stepName;
            _artefactId = artefactId ?? string.Empty;
        }

        public void WriteParameters(IAnalyticsParameterWriter writer)
        {
            writer.Set("stepName", _stepName);
            writer.Set("artefactId", _artefactId);
        }
    }
}