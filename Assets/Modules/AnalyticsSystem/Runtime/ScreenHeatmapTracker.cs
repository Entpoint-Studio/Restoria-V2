using UnityEngine;
using UnityEngine.InputSystem;

namespace Modules.AnalyticsSystems
{
    public readonly struct ScreenHeatmapAnalyticsEvent : IAnalyticsEvent
    {
        public string EventName => "screenHeatmap";

        private readonly string _screenName;
        private readonly float _normX;
        private readonly float _normY;
        private readonly string _inputType;

        public ScreenHeatmapAnalyticsEvent(string screenName, float normX, float normY, string inputType)
        {
            _screenName = screenName;
            _normX = normX;
            _normY = normY;
            _inputType = inputType;
        }

        public void WriteParameters(IAnalyticsParameterWriter writer)
        {
            writer.Set("screenName", _screenName);
            writer.Set("normX", _normX);
            writer.Set("normY", _normY);
            writer.Set("inputType", _inputType);
        }
    }

    public class InputSystemActivitySource : IInputActivitySource
    {
        public virtual bool HasActivityThisFrame()
        {
            if (Keyboard.current != null && Keyboard.current.anyKey.isPressed) return true;
            if (Touchscreen.current != null && Touchscreen.current.primaryTouch.press.isPressed) return true;
            if (Gamepad.current != null && Gamepad.current.wasUpdatedThisFrame) return true;

            Mouse mouse = Mouse.current;
            if (mouse != null)
            {
                if (mouse.leftButton.isPressed || mouse.rightButton.isPressed || mouse.middleButton.isPressed)
                    return true;
                if (mouse.delta.ReadValue().sqrMagnitude >= 16f || mouse.scroll.ReadValue().sqrMagnitude > 0.01f)
                    return true;
            }
            return false;
        }

        public bool TryGetPointerDown(out Vector2 screenPosition)
        {
            Touchscreen touch = Touchscreen.current;
            if (touch != null && touch.primaryTouch.press.wasPressedThisFrame)
            {
                screenPosition = touch.primaryTouch.position.ReadValue();
                return true;
            }

            Mouse mouse = Mouse.current;
            if (mouse != null && mouse.leftButton.wasPressedThisFrame)
            {
                screenPosition = mouse.position.ReadValue();
                return true;
            }

            screenPosition = default;
            return false;
        }

        public bool TryGetPointerUp(out Vector2 screenPosition)
        {
            Touchscreen touch = Touchscreen.current;
            if (touch != null && touch.primaryTouch.press.wasReleasedThisFrame)
            {
                screenPosition = touch.primaryTouch.position.ReadValue();
                return true;
            }

            Mouse mouse = Mouse.current;
            if (mouse != null && mouse.leftButton.wasReleasedThisFrame)
            {
                screenPosition = mouse.position.ReadValue();
                return true;
            }

            screenPosition = default;
            return false;
        }
    }

    public sealed class ScreenHeatmapTracker
    {
        private readonly AnalyticsConfig _config;
        private readonly IScreenContextReader _screenReader;
        private readonly IInputActivitySource _inputSource;
        private readonly IAnalyticsDispatcher _dispatcher;
        private readonly bool _isSampledUser;

        private int _eventsSentThisSession;
        private float _lastRecordTime;
        private bool _isPointerDown;
        private Vector2 _pointerDownPos;

        public ScreenHeatmapTracker(
            AnalyticsConfig config,
            IScreenContextReader screenReader,
            IInputActivitySource inputSource,
            IAnalyticsDispatcher dispatcher)
        {
            _config = config;
            _screenReader = screenReader;
            _inputSource = inputSource;
            _dispatcher = dispatcher;
            _isSampledUser = Random.value <= _config.heatmapUserSampleRate;
        }

        public void Tick()
        {
            if (!_config.enableScreenHeatmap || !_isSampledUser || !_dispatcher.IsReady) return;
            if (_eventsSentThisSession >= _config.maxHeatmapEventsPerSession) return;

            if (_inputSource.TryGetPointerDown(out Vector2 downPos))
            {
                _isPointerDown = true;
                _pointerDownPos = downPos;

                if (Time.unscaledTime - _lastRecordTime >= _config.minHeatmapIntervalSeconds)
                {
                    RecordPoint(downPos, "click");
                }
            }
            else if (_isPointerDown && _inputSource.TryGetPointerUp(out Vector2 upPos))
            {
                _isPointerDown = false;
                float dragSq = _config.dragThresholdPixels * _config.dragThresholdPixels;

                if ((upPos - _pointerDownPos).sqrMagnitude >= dragSq &&
                    Time.unscaledTime - _lastRecordTime >= _config.minHeatmapIntervalSeconds)
                {
                    RecordPoint(upPos, "drag_end");
                }
            }
        }

        private void RecordPoint(Vector2 screenPos, string inputType)
        {
            if (Screen.width <= 0 || Screen.height <= 0) return;

            float normX = Mathf.Round(Mathf.Clamp01(screenPos.x / Screen.width) * 100f) / 100f;
            float normY = Mathf.Round(Mathf.Clamp01(1f - (screenPos.y / Screen.height)) * 100f) / 100f;

            _dispatcher.Dispatch(new ScreenHeatmapAnalyticsEvent(
                _screenReader.CurrentScreen,
                normX,
                normY,
                inputType));

            _lastRecordTime = Time.unscaledTime;
            _eventsSentThisSession++;
        }
    }
}