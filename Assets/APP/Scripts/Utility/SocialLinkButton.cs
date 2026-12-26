using System;
using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(Button))]
public class SocialLinkButton : MonoBehaviour
{
    public enum LinkType
    {
        Steam,
        Discord,
        Instagram,
        Feedback
    }

    [SerializeField] private GameConfigData gameConfig;
    [SerializeField] private LinkType linkType;

    private Button button;

    private void Awake()
    {
        button = GetComponent<Button>();
    }

    private void OnEnable()
    {
        if (button != null)
        {
            button.onClick.AddListener(OpenConfiguredLink);
        }
    }

    private void OnDisable()
    {
        if (button != null)
        {
            button.onClick.RemoveListener(OpenConfiguredLink);
        }
    }

    public void OpenConfiguredLink()
    {
        if (gameConfig == null)
        {
            Debug.LogWarning($"[{nameof(SocialLinkButton)}] Missing {nameof(GameConfigData)} reference on {gameObject.name}.", this);
            return;
        }

        string rawUrl = GetTargetUrl();
        if (string.IsNullOrWhiteSpace(rawUrl))
        {
            Debug.LogWarning($"[{nameof(SocialLinkButton)}] URL for {linkType} is empty in {gameConfig.name}.", this);
            return;
        }

        string trimmedUrl = rawUrl.Trim();

        // Ensure valid HTTP/HTTPS scheme so Application.OpenURL doesn't treat it as a local file path
        if (!Uri.TryCreate(trimmedUrl, UriKind.Absolute, out Uri validUri) ||
            (validUri.Scheme != Uri.UriSchemeHttp && validUri.Scheme != Uri.UriSchemeHttps))
        {
            trimmedUrl = "https://" + trimmedUrl;
        }

        Application.OpenURL(trimmedUrl);
    }

    private string GetTargetUrl()
    {
        return linkType switch
        {
            LinkType.Steam => gameConfig.steamURL,
            LinkType.Discord => gameConfig.discordURL,
            LinkType.Instagram => gameConfig.instagramURL,
            LinkType.Feedback => gameConfig.feedbackURL,
            _ => string.Empty
        };
    }
}