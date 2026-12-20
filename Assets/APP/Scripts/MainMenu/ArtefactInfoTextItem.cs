using TMPro;
using UnityEngine;
using UnityEngine.Localization;

public class ArtefactInfoTextItem : MonoBehaviour
{
    [SerializeField] private TMP_Text textTitle;
    [SerializeField] private TMP_Text textDescription;

    private ArtefactInfo currentInfo;
    private LocalizedString.ChangeHandler titleChangeHandler;
    private LocalizedString.ChangeHandler descChangeHandler;

    public void Setup(ArtefactInfo info)
    {
        Unsubscribe();
        currentInfo = info;

        if (currentInfo == null) return;

        // Subscribe with fallback so plain strings work immediately if localization isn't set
        titleChangeHandler = LocalizationFallbackHelper.SubscribeWithFallback(
            currentInfo.LocalizedTitle,
            currentInfo.Title,
            UpdateTitle);

        descChangeHandler = LocalizationFallbackHelper.SubscribeWithFallback(
            currentInfo.LocalizedDescription,
            currentInfo.Description,
            UpdateDescription);

        LocalizationFallbackHelper.RefreshWithFallback(
            currentInfo.LocalizedTitle,
            currentInfo.Title,
            UpdateTitle);

        LocalizationFallbackHelper.RefreshWithFallback(
            currentInfo.LocalizedDescription,
            currentInfo.Description,
            UpdateDescription);
    }

    private void UpdateTitle(string value)
    {
        if (textTitle != null)
        {
            textTitle.text = value;
            textTitle.gameObject.SetActive(!string.IsNullOrEmpty(value));
        }
    }

    private void UpdateDescription(string value)
    {
        if (textDescription != null)
        {
            textDescription.text = value;
            textDescription.gameObject.SetActive(!string.IsNullOrEmpty(value));
        }
    }

    private void Unsubscribe()
    {
        if (currentInfo != null)
        {
            LocalizationFallbackHelper.Unsubscribe(currentInfo.LocalizedTitle, titleChangeHandler);
            LocalizationFallbackHelper.Unsubscribe(currentInfo.LocalizedDescription, descChangeHandler);
            titleChangeHandler = null;
            descChangeHandler = null;
        }
    }

    private void OnDestroy()
    {
        Unsubscribe();
    }
}