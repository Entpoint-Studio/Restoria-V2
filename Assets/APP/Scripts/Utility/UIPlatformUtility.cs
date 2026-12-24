using System;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

public static class UIPlatformUtility
{
    public static bool IsMobilePlatform()
    {
#if UNITY_EDITOR && (UNITY_IOS || UNITY_ANDROID)
        return true;
#else
        return Application.isMobilePlatform;
#endif
    }

    public static bool IsUsingController(PlayerInput playerInput)
    {
        if (playerInput == null) return false;

        string scheme = playerInput.currentControlScheme;
        if (!string.IsNullOrEmpty(scheme) &&
            (scheme.IndexOf("gamepad", StringComparison.OrdinalIgnoreCase) >= 0 ||
             scheme.IndexOf("controller", StringComparison.OrdinalIgnoreCase) >= 0))
        {
            return true;
        }

        var devices = playerInput.devices;
        for (int i = 0; i < devices.Count; i++)
        {
            if (devices[i] is Gamepad)
            {
                return true;
            }
        }

        return false;
    }

    public static PlayerInput ResolvePrimaryPlayerInput(PlayerInput current)
    {
        if (current != null) return current;
        return PlayerInput.all.Count > 0 ? PlayerInput.all[0] : null;
    }

    public static void ApplyTypography(TMP_Text targetText, TypographyStyle style)
    {
        if (targetText == null || style == TypographyStyle.None) return;
        if (UIStyleData.Instance == null) return;

        TypographyProfile profile = UIStyleData.Instance.GetProfile(style);
        float targetSize = IsMobilePlatform() ? profile.mobileSize : profile.desktopSize;

        if (targetSize > 0f && !Mathf.Approximately(targetText.fontSize, targetSize))
        {
            targetText.fontSize = targetSize;
        }
    }
}
