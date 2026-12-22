using System;
using UnityEngine.Localization;

public static class LocalizationFallbackHelper
{
    /// <summary>
    /// Gets the localized string immediately, or returns the fallback if unassigned/empty.
    /// Ideal for one-off fetches like 3D sticky notes.
    /// </summary>
    public static string GetText(LocalizedString localizedString, string fallback)
    {
        if (localizedString == null || localizedString.IsEmpty)
            return fallback;

        string result = localizedString.GetLocalizedString();
        return string.IsNullOrEmpty(result) ? fallback : result;
    }

    /// <summary>
    /// Subscribes to live locale changes, automatically falling back to the original string
    /// if the table entry is missing or empty. Returns the handler so you can unsubscribe cleanly.
    /// </summary>
    public static LocalizedString.ChangeHandler SubscribeWithFallback(
        LocalizedString localizedString,
        string fallback,
        Action<string> onUpdate)
    {
        if (localizedString == null || localizedString.IsEmpty)
        {
            onUpdate?.Invoke(fallback);
            return null;
        }

        LocalizedString.ChangeHandler handler = value =>
        {
            onUpdate?.Invoke(string.IsNullOrEmpty(value) ? fallback : value);
        };

        localizedString.StringChanged += handler;
        return handler;
    }

    /// <summary>
    /// Triggers a refresh if localizedString is assigned; otherwise immediately pushes the fallback text.
    /// </summary>
    public static void RefreshWithFallback(
        LocalizedString localizedString,
        string fallback,
        Action<string> onUpdate)
    {
        if (localizedString != null && !localizedString.IsEmpty)
        {
            localizedString.RefreshString();
        }
        else
        {
            onUpdate?.Invoke(fallback);
        }
    }

    public static void Unsubscribe(LocalizedString localizedString, LocalizedString.ChangeHandler handler)
    {
        if (localizedString != null && handler != null)
        {
            localizedString.StringChanged -= handler;
        }
    }
}
