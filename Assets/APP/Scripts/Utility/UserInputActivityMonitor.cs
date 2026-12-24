using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Samples hardware input devices at most ONCE per rendered frame regardless of how many
/// UI prompts query idle/wake state. Eliminates redundant per-instance device polling.
/// </summary>
public static class UserInputActivityMonitor
{
    private static int _lastSampledFrame = -1;
    private static bool _nonMouseInputDetected;
    private static float _mouseDeltaSqr;

    public static bool HasAnyInputThisFrame(float mouseWakeThreshold = 4f)
    {
        int currentFrame = Time.frameCount;
        if (_lastSampledFrame != currentFrame)
        {
            _lastSampledFrame = currentFrame;
            SampleDevicesOnce();
        }

        if (_nonMouseInputDetected) return true;

        float thresholdSq = mouseWakeThreshold * mouseWakeThreshold;
        return _mouseDeltaSqr >= thresholdSq;
    }

    private static void SampleDevicesOnce()
    {
        _nonMouseInputDetected = false;
        _mouseDeltaSqr = 0f;

        Keyboard keyboard = Keyboard.current;
        if (keyboard != null && keyboard.anyKey.isPressed)
        {
            _nonMouseInputDetected = true;
            return;
        }

        Mouse mouse = Mouse.current;
        if (mouse != null)
        {
            if (mouse.leftButton.isPressed || mouse.rightButton.isPressed || mouse.middleButton.isPressed ||
                mouse.scroll.ReadValue().sqrMagnitude > 0.01f)
            {
                _nonMouseInputDetected = true;
                return;
            }

            _mouseDeltaSqr = mouse.delta.ReadValue().sqrMagnitude;
        }

        Gamepad pad = Gamepad.current;
        if (pad != null)
        {
            if (pad.buttonSouth.isPressed || pad.buttonNorth.isPressed ||
                pad.buttonEast.isPressed || pad.buttonWest.isPressed ||
                pad.startButton.isPressed || pad.selectButton.isPressed ||
                pad.leftShoulder.isPressed || pad.rightShoulder.isPressed ||
                pad.leftStickButton.isPressed || pad.rightStickButton.isPressed ||
                pad.leftTrigger.ReadValue() > 0.15f || pad.rightTrigger.ReadValue() > 0.15f ||
                pad.dpad.ReadValue().sqrMagnitude > 0.1f ||
                pad.leftStick.ReadValue().sqrMagnitude > 0.04f ||
                pad.rightStick.ReadValue().sqrMagnitude > 0.04f)
            {
                _nonMouseInputDetected = true;
                return;
            }
        }

        Touchscreen touch = Touchscreen.current;
        if (touch != null && touch.primaryTouch.press.isPressed)
        {
            _nonMouseInputDetected = true;
        }
    }
}
