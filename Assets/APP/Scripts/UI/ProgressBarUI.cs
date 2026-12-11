using System;
using DG.Tweening;
using Modules.SoundSystems;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public enum ProgressType
{
    None,
    Dust,
    Mud,
    Assemble
}

public enum SoundType
{
    Continuous,
    Once
}

public class ProgressBarUI : MonoBehaviour
{
    [Header("UI References")]
    [SerializeField] private Image fill;
    [SerializeField] private Image checkList;
    [SerializeField] private TextMeshProUGUI progressText;
    [SerializeField] private TextMeshProUGUI progressTitle;
    [SerializeField] private RectTransform clueThresholdIcon;

    [Header("Settings")]
    [SerializeField] private int maximum = 100;
    [SerializeField] private AudioKey audioKey;
    [SerializeField] private SoundType soundType;
    [SerializeField] private ProgressType progressType = ProgressType.None;

    [Header("Cozy Animation Settings")]
    [SerializeField] private float fillSmoothDuration = 0.35f;
    [SerializeField] private float milestoneAnimDuration = 0.3f;

    private int currentValue = 0;
    private int lastValue = -1;
    private float clueThresholdValue = -1f;
    private bool hasTriggeredClueAnim = false;

    private Vector3 baseCheckScale = Vector3.one;
    private Vector3 baseLampScale = Vector3.one;

    private Tween fillTween;

    public ProgressType ProgressType => progressType;

    public static event Action OnProgressBarCompleted;

    private void Awake()
    {
        if (fill != null)
            fill.fillAmount = 0f;

        if (progressText != null)
            progressText.text = currentValue.ToString();

        if (checkList != null)
        {
            baseCheckScale = checkList.transform.localScale;
            checkList.enabled = false;
        }

        if (clueThresholdIcon != null)
            baseLampScale = clueThresholdIcon.localScale;
    }

    private void Start()
    {
        UpdateFill(instant: true);
    }

    private void OnDestroy()
    {
        fillTween?.Kill();
        if (progressText != null) progressText.DOKill();
        if (checkList != null)
        {
            checkList.DOKill();
            checkList.transform.DOKill();
        }
        if (clueThresholdIcon != null) clueThresholdIcon.DOKill();
    }

    public void SetValue(float value01)
    {
        if (value01 >= 0.999f)
            value01 = 1f;
        else
            value01 = Mathf.Clamp01(value01);

        currentValue = Mathf.RoundToInt(value01 * maximum);
        bool justCompleted = currentValue == maximum && lastValue != maximum;

        // 1. Gentle lamp swell when passing the clue threshold
        if (!hasTriggeredClueAnim && clueThresholdValue > 0f && currentValue >= clueThresholdValue)
        {
            hasTriggeredClueAnim = true;
            PlayGentleLampNudge();
        }

        // 2. Soft checkmark reveal on completion
        if (justCompleted)
        {
            AudioEvents.TriggerPlayCustomSFX(audioKey);
            OnProgressBarCompleted?.Invoke();
            PlaySoftCompletion();
        }
        else if (currentValue < maximum)
        {
            if (progressText != null)
            {
                progressText.enabled = true;
                progressText.alpha = 1f;
                progressText.text = currentValue.ToString();
            }

            if (checkList != null)
                checkList.enabled = false;
        }

        lastValue = currentValue;
        UpdateFill(instant: false);
    }

    public void UpdateFill(bool instant = false)
    {
        if (fill == null) return;

        float targetProgress = (float)currentValue / maximum;
        if (targetProgress >= 0.999f) targetProgress = 1f;

        fillTween?.Kill();

        if (instant || !gameObject.activeInHierarchy)
        {
            fill.fillAmount = targetProgress;
        }
        else
        {
            // Smooth, unhurried glide that feels relaxing during scrubbing
            fillTween = fill.DOFillAmount(targetProgress, fillSmoothDuration)
                .SetEase(Ease.OutQuart);
        }
    }

    private void PlayGentleLampNudge()
    {
        if (clueThresholdIcon == null || !clueThresholdIcon.gameObject.activeInHierarchy) return;

        clueThresholdIcon.DOKill();
        clueThresholdIcon.localScale = baseLampScale;

        // A soft "breath" swell — noticeable enough to guide the eye, calm enough not to distract
        Sequence seq = DOTween.Sequence();
        seq.Append(clueThresholdIcon.DOScale(baseLampScale * 1.16f, milestoneAnimDuration * 0.5f).SetEase(Ease.OutSine));
        seq.Append(clueThresholdIcon.DOScale(baseLampScale, milestoneAnimDuration * 0.7f).SetEase(Ease.InOutSine));
    }

    private void PlaySoftCompletion()
    {
        // Fade out the number softly
        if (progressText != null)
        {
            progressText.DOKill();
            progressText.DOFade(0f, 0.15f).OnComplete(() => progressText.enabled = false);
        }

        // Bloom the checkmark in gently (subtle 1.1 overshoot instead of a big cartoon bounce)
        if (checkList != null)
        {
            checkList.enabled = true;
            checkList.DOKill();
            checkList.transform.DOKill();

            Color c = checkList.color;
            c.a = 0f;
            checkList.color = c;
            checkList.transform.localScale = baseCheckScale * 0.7f;

            checkList.DOFade(1f, milestoneAnimDuration).SetEase(Ease.OutQuad);
            checkList.transform.DOScale(baseCheckScale, milestoneAnimDuration).SetEase(Ease.OutBack, 1.1f);
        }
    }

    public void SetClueThresholdPosition(float thresholdValue)
    {
        clueThresholdValue = thresholdValue;
        hasTriggeredClueAnim = currentValue >= thresholdValue;

        if (clueThresholdIcon == null || fill == null) return;

        bool shouldShow = thresholdValue > 0f && thresholdValue <= maximum;
        clueThresholdIcon.gameObject.SetActive(shouldShow);

        if (!shouldShow) return;

        float normalizedThreshold = Mathf.Clamp01(thresholdValue / maximum);

        clueThresholdIcon.anchorMin = new Vector2(normalizedThreshold, 0.5f);
        clueThresholdIcon.anchorMax = new Vector2(normalizedThreshold, 0.5f);
        clueThresholdIcon.anchoredPosition = Vector2.zero;
    }

    public void HideClueThresholdIcon()
    {
        clueThresholdValue = -1f;
        if (clueThresholdIcon != null)
            clueThresholdIcon.gameObject.SetActive(false);
    }

    public int GetValue()
    {
        return currentValue;
    }
}