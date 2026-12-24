using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using DG.Tweening;

/// <summary>
/// Single-Responsibility module that manages 0..1 hold progress accumulation, decay, completion latching, and fill visuals.
/// </summary>
public sealed class HoldInteractionController
{
    public float Progress { get; private set; }
    public bool IsCompletedThisPress { get; private set; }

    public void Reset(Image fillImage, Action<float> onProgress)
    {
        Progress = 0f;
        IsCompletedThisPress = false;
        ApplyVisual(fillImage, 0f, onProgress);
    }

    public void ReleaseLatch()
    {
        IsCompletedThisPress = false;
    }

    public void SetExternalProgress(float normalizedProgress, Image fillImage, Action<float> onProgress)
    {
        Progress = Mathf.Clamp01(normalizedProgress);
        ApplyVisual(fillImage, Progress, onProgress);
    }

    /// <summary>
    /// Advances or decays hold progress. Returns true on the frame hold reaches 100%.
    /// </summary>
    public bool Tick(
        bool activelyHolding,
        bool allowDecay,
        float holdDuration,
        float decayRate,
        float deltaTime,
        Image fillImage,
        Action<float> onProgress)
    {
        if (activelyHolding && !IsCompletedThisPress)
        {
            float safeDuration = Mathf.Max(0.01f, holdDuration);
            Progress = Mathf.Clamp01(Progress + (deltaTime / safeDuration));
            ApplyVisual(fillImage, Progress, onProgress);

            if (Progress >= 1f)
            {
                IsCompletedThisPress = true;
                return true;
            }
        }
        else if (!activelyHolding && Progress > 0f && allowDecay)
        {
            Progress = decayRate <= 0f ? 0f : Mathf.Max(0f, Progress - (decayRate * deltaTime));
            ApplyVisual(fillImage, Progress, onProgress);
        }

        return false;
    }

    private static void ApplyVisual(Image fillImage, float value, Action<float> onProgress)
    {
        if (fillImage != null && !Mathf.Approximately(fillImage.fillAmount, value))
        {
            fillImage.fillAmount = value;
        }
        onProgress?.Invoke(value);
    }
}

/// <summary>
/// Single-Responsibility module that manages idle timer tracking and CanvasGroup fade transitions.
/// </summary>
public sealed class IdleCanvasFadeController
{
    public bool IsAwake { get; private set; } = true;
    private float _idleTimer;

    public void Initialize(bool hideUntilAnyInput, CanvasGroup canvasGroup, bool startHiddenOnEnable, float idleHideDelay, bool ignoreTimeScale)
    {
        if (!hideUntilAnyInput || canvasGroup == null)
        {
            IsAwake = true;
            if (canvasGroup != null)
            {
                canvasGroup.DOKill();
                canvasGroup.alpha = 1f;
                canvasGroup.interactable = true;
                canvasGroup.blocksRaycasts = true;
            }
            return;
        }

        bool startVisible = !startHiddenOnEnable;
        _idleTimer = startVisible ? idleHideDelay : 0f;
        SetVisibility(canvasGroup, startVisible, 0f, ignoreTimeScale, instant: true);
    }

    public void WakeUp(bool hideUntilAnyInput, CanvasGroup canvasGroup, float idleHideDelay, float fadeDuration, bool ignoreTimeScale)
    {
        if (!hideUntilAnyInput) return;

        _idleTimer = idleHideDelay;
        if (!IsAwake)
        {
            SetVisibility(canvasGroup, true, fadeDuration, ignoreTimeScale, instant: false);
        }
    }

    public void Tick(
        bool hideUntilAnyInput,
        CanvasGroup canvasGroup,
        bool keepAwakeForced,
        float mouseWakeThreshold,
        float idleHideDelay,
        float fadeDuration,
        float deltaTime,
        bool ignoreTimeScale)
    {
        if (!hideUntilAnyInput || canvasGroup == null) return;

        if (keepAwakeForced || UserInputActivityMonitor.HasAnyInputThisFrame(mouseWakeThreshold))
        {
            WakeUp(true, canvasGroup, idleHideDelay, fadeDuration, ignoreTimeScale);
            return;
        }

        if (IsAwake)
        {
            _idleTimer -= deltaTime;
            if (_idleTimer <= 0f)
            {
                SetVisibility(canvasGroup, false, fadeDuration, ignoreTimeScale, instant: false);
            }
        }
    }

    private void SetVisibility(CanvasGroup canvasGroup, bool visible, float fadeDuration, bool ignoreTimeScale, bool instant)
    {
        IsAwake = visible;
        if (canvasGroup == null) return;

        canvasGroup.DOKill();
        canvasGroup.interactable = visible;
        canvasGroup.blocksRaycasts = visible;

        float targetAlpha = visible ? 1f : 0f;
        if (instant || !Application.isPlaying || fadeDuration <= 0f)
        {
            canvasGroup.alpha = targetAlpha;
        }
        else
        {
            canvasGroup.DOFade(targetAlpha, fadeDuration)
                .SetEase(visible ? Ease.OutQuad : Ease.InQuad)
                .SetUpdate(ignoreTimeScale);
        }
    }
}

/// <summary>
/// Single-Responsibility helper for resolving InputAction bindings, device icons, and formatted key labels.
/// </summary>
public static class InputBindingResolver
{
    public static int FindBestBindingIndex(InputAction action, PlayerInput playerInput, bool forController)
    {
        if (action == null || action.bindings.Count == 0) return -1;

        if (playerInput != null && !string.IsNullOrEmpty(playerInput.currentControlScheme))
        {
            int schemeIndex = action.GetBindingIndex(InputBinding.MaskByGroup(playerInput.currentControlScheme));
            if (schemeIndex >= 0) return schemeIndex;
        }

        var bindings = action.bindings;
        for (int i = 0; i < bindings.Count; i++)
        {
            InputBinding binding = bindings[i];
            if (binding.isComposite) continue;

            string path = binding.path;
            if (string.IsNullOrEmpty(path)) continue;

            bool isGamepadBinding = path.IndexOf("Gamepad", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                    path.IndexOf("Joystick", StringComparison.OrdinalIgnoreCase) >= 0;

            if (forController == isGamepadBinding)
            {
                return i;
            }
        }

        return (forController && bindings.Count > 1) ? 1 : 0;
    }

    public static Sprite ResolveIcon(GamePadIconManager iconManager, string key, string deviceLayout)
    {
        if (iconManager == null || string.IsNullOrEmpty(key)) return null;

        Sprite icon = iconManager.GetIcon(key, deviceLayout, null);
        if (icon == null)
        {
            int slashIndex = key.IndexOf('/');
            if (slashIndex > 0)
            {
                icon = iconManager.GetIcon(key.Substring(0, slashIndex), deviceLayout, null);
            }
        }

        return icon;
    }

    public static string FormatKeyboardDisplayString(string raw)
    {
        if (string.IsNullOrEmpty(raw)) return string.Empty;

        string result = raw;
        if (result.IndexOf("LEFT", StringComparison.Ordinal) >= 0) result = result.Replace("LEFT", "L");
        if (result.IndexOf("RIGHT", StringComparison.Ordinal) >= 0) result = result.Replace("RIGHT", "R");
        if (result.IndexOf("Control", StringComparison.Ordinal) >= 0) result = result.Replace("Control", "Ctrl");
        return result;
    }
}
