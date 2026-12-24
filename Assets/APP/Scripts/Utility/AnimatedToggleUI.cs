using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Localization;
using TMPro;
using DG.Tweening;

[RequireComponent(typeof(Toggle))]
public class AnimatedToggleUI : MonoBehaviour
{
    [Header("UI References")]
    [Tooltip("The background image that changes color.")]
    [SerializeField] private Image backgroundCapsule;

    [Tooltip("The dot/knob that moves left and right.")]
    [SerializeField] private RectTransform handleKnob;

    [Tooltip("The text component inside the toggle.")]
    [SerializeField] private TMP_Text stateText;

    [Tooltip("The RectTransform of the text (so we can move it).")]
    [SerializeField] private RectTransform textRect;

    [Header("Localized Strings")]
    [SerializeField] private LocalizedString onStateString;
    [SerializeField] private LocalizedString offStateString;

    [Header("Color Settings")]
    [SerializeField] private Color onColor = new Color(0.85f, 0.8f, 0.4f);
    [SerializeField] private Color offColor = Color.white;

    [Header("Position Settings (Knob)")]
    [Tooltip("The X position of the knob when OFF.")]
    [SerializeField] private float knobOffPositionX = -30f;
    [Tooltip("The X position of the knob when ON.")]
    [SerializeField] private float knobOnPositionX = 30f;

    [Header("Position Settings (Text)")]
    [Tooltip("The X position of the text when OFF (usually opposite to the knob).")]
    [SerializeField] private float textOffPositionX = 20f;
    [Tooltip("The X position of the text when ON.")]
    [SerializeField] private float textOnPositionX = -20f;

    [Header("Animation")]
    [SerializeField] private float animationDuration = 0.25f;

    private Toggle myToggle;
    private string cachedOnText = "";
    private string cachedOffText = "";

    private void Awake()
    {
        myToggle = GetComponent<Toggle>();

        if (textRect == null && stateText != null)
        {
            textRect = stateText.rectTransform;
        }
    }

    private void OnEnable()
    {
        if (onStateString != null && !onStateString.IsEmpty) onStateString.StringChanged += OnUpdateOnText;
        if (offStateString != null && !offStateString.IsEmpty) offStateString.StringChanged += OnUpdateOffText;

        myToggle.onValueChanged.AddListener(OnToggleStateChanged);

        UpdateVisuals(myToggle.isOn, isInstant: true);
    }

    private void OnDisable()
    {
        if (onStateString != null) onStateString.StringChanged -= OnUpdateOnText;
        if (offStateString != null) offStateString.StringChanged -= OnUpdateOffText;
        myToggle.onValueChanged.RemoveListener(OnToggleStateChanged);

        if (handleKnob != null) handleKnob.DOKill();
        if (backgroundCapsule != null) backgroundCapsule.DOKill();
        if (textRect != null) textRect.DOKill();
    }

    private void OnUpdateOnText(string translatedText)
    {
        cachedOnText = translatedText;
        if (myToggle.isOn && stateText != null) stateText.text = cachedOnText;
    }

    private void OnUpdateOffText(string translatedText)
    {
        cachedOffText = translatedText;
        if (!myToggle.isOn && stateText != null) stateText.text = cachedOffText;
    }

    private void OnToggleStateChanged(bool isOn)
    {
        UpdateVisuals(isOn, isInstant: false);
    }

    private void UpdateVisuals(bool isOn, bool isInstant)
    {
        float targetKnobX = isOn ? knobOnPositionX : knobOffPositionX;
        float targetTextX = isOn ? textOnPositionX : textOffPositionX;
        Color targetColor = isOn ? onColor : offColor;
        bool snapImmediate = isInstant || animationDuration <= 0f;

        if (stateText != null)
        {
            stateText.text = isOn ? cachedOnText : cachedOffText;
        }

        if (backgroundCapsule != null)
        {
            backgroundCapsule.DOKill();
            if (snapImmediate) backgroundCapsule.color = targetColor;
            else backgroundCapsule.DOColor(targetColor, animationDuration).SetUpdate(true);
        }

        if (handleKnob != null)
        {
            handleKnob.DOKill();
            if (snapImmediate) handleKnob.anchoredPosition = new Vector2(targetKnobX, handleKnob.anchoredPosition.y);
            else handleKnob.DOAnchorPosX(targetKnobX, animationDuration).SetEase(Ease.OutCirc).SetUpdate(true);
        }

        if (textRect != null)
        {
            textRect.DOKill();
            if (snapImmediate) textRect.anchoredPosition = new Vector2(targetTextX, textRect.anchoredPosition.y);
            else textRect.DOAnchorPosX(targetTextX, animationDuration).SetEase(Ease.OutCirc).SetUpdate(true);
        }
    }
}
