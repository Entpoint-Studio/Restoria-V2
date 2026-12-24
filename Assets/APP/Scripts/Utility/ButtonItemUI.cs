using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using DG.Tweening;
using UnityEngine.Localization;

[RequireComponent(typeof(Button))]
public class ButtonItemUI : UIBehaviour,
    IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler,
    ISelectHandler, IDeselectHandler
{
    [Header("Base Settings")]
    [SerializeField] private LocalizedString localizedLabel;
    [SerializeField] private TMP_Text textLabel;
    [SerializeField] private Button button;
    [SerializeField] private RectTransform rectTransform;

    [Header("Platform Typography")]
    [SerializeField] private TypographyStyle textStyle = TypographyStyle.PrimaryButton;

    [Header("Changers (Index 0: Normal, Index 1: Hover/Selected)")]
    [SerializeField] private TextFontChanger fontChangerLabel;
    [SerializeField] private TextColorChanger fontColorChangerLabel;
    [SerializeField] private SpriteColorChanger spriteColorChanger;
    [SerializeField] private SpriteChanger spriteChanger;
    [Tooltip("Optional extra IThemeStyleable components (e.g., SpriteAndOutlineColorChanger).")]
    [SerializeField] private MonoBehaviour[] extraStyleChangers;

    [Header("Size & Scale Animation")]
    [SerializeField] private bool changeSizeWhenSelected;
    [SerializeField] private Vector2 selectedSizeDelta;
    [SerializeField] private Vector3 selectedScale = Vector3.one;

    [Header("Interaction Settings")]
    [SerializeField] private bool enableHoverEffects = true;
    [Tooltip("Scale modifier when button is pressed down (e.g., 0.95 means shrinks by 5%)")]
    [SerializeField] private float pressScaleModifier = 0.95f;

    [Space(10)]
    [SerializeField] private float tweenDuration = 0.2f;
    [SerializeField] private Ease tweenEase = Ease.OutQuad;

    public Action OnClick;

    private Vector2 originalSizeDelta;
    private Vector3 originalScale = Vector3.one;
    private bool isSelected = false;
    private bool isInteractable = true;
    private bool isHovered = false;
    private readonly List<IThemeStyleable> _styleTargets = new List<IThemeStyleable>(6);
    private bool _styleTargetsCached;

    private bool CanInteract => isInteractable && (button == null || button.interactable);

    protected override void Awake()
    {
        base.Awake();
        if (button == null) TryGetComponent(out button);
        if (rectTransform == null) TryGetComponent(out rectTransform);

        UIPlatformUtility.ApplyTypography(textLabel, textStyle);

        if (rectTransform != null)
        {
            originalSizeDelta = rectTransform.sizeDelta;
            originalScale = rectTransform.localScale;
        }

        if (button != null)
        {
            button.onClick.AddListener(HandleOnClick);
        }
    }

    protected override void OnEnable()
    {
        base.OnEnable();
        if (localizedLabel != null && !localizedLabel.IsEmpty)
        {
            localizedLabel.StringChanged += UpdateLabelText;
        }
    }

    protected override void OnDisable()
    {
        base.OnDisable();
        if (localizedLabel != null)
        {
            localizedLabel.StringChanged -= UpdateLabelText;
        }

        if (isHovered)
        {
            CursorController.instance?.SetCursorState(CursorState.DefaultRounded);
        }
        isHovered = false;

        if (rectTransform != null)
        {
            rectTransform.DOKill();
            rectTransform.localScale = isSelected && changeSizeWhenSelected ? selectedScale : originalScale;
            if (changeSizeWhenSelected)
            {
                rectTransform.sizeDelta = isSelected ? selectedSizeDelta : originalSizeDelta;
            }
        }
    }

    protected override void OnDestroy()
    {
        base.OnDestroy();
        if (button != null)
        {
            // Only remove our own listener so sibling UISoundEffectTriggerButton or Inspector events stay intact
            button.onClick.RemoveListener(HandleOnClick);
        }
        if (rectTransform != null)
        {
            rectTransform.DOKill();
        }
    }

#if UNITY_EDITOR
    protected override void OnValidate()
    {
        base.OnValidate();
        _styleTargetsCached = false;
        if (Application.isPlaying) return;

        UnityEditor.EditorApplication.delayCall += () =>
        {
            if (this == null) return;
            if (button == null) TryGetComponent(out button);
            if (rectTransform == null) TryGetComponent(out rectTransform);
            UIPlatformUtility.ApplyTypography(textLabel, textStyle);
        };
    }
#endif

    private void UpdateLabelText(string value)
    {
        if (textLabel != null && textLabel.text != value)
        {
            textLabel.text = value;
        }
    }

    public void SetLocalizedLabel(LocalizedString newLabel)
    {
        if (localizedLabel != null)
        {
            localizedLabel.StringChanged -= UpdateLabelText;
        }

        localizedLabel = newLabel;

        if (localizedLabel != null && !localizedLabel.IsEmpty)
        {
            localizedLabel.StringChanged += UpdateLabelText;
            localizedLabel.RefreshString();
        }
    }

    public void SetInteractable(bool state)
    {
        isInteractable = state;
        if (button != null) button.interactable = state;
    }

    #region Pointer & Navigation Events
    public void OnPointerEnter(PointerEventData eventData)
    {
        if (!CanInteract || !enableHoverEffects) return;
        isHovered = true;
        ApplyVisualState(true);
        CursorController.instance?.SetCursorState(CursorState.Hover);
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        if (!CanInteract || !enableHoverEffects) return;
        isHovered = false;
        ApplyVisualState(isSelected);
        CursorController.instance?.SetCursorState(CursorState.DefaultRounded);
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        if (!CanInteract || !enableHoverEffects || eventData.button != PointerEventData.InputButton.Left) return;
        if (rectTransform == null) return;

        rectTransform.DOKill();
        Vector3 pressScale = (changeSizeWhenSelected ? selectedScale : originalScale) * pressScaleModifier;
        rectTransform.DOScale(pressScale, tweenDuration * 0.5f).SetEase(Ease.OutBack).SetUpdate(true);
    }

    public void OnPointerUp(PointerEventData eventData)
    {
        if (!CanInteract || !enableHoverEffects || eventData.button != PointerEventData.InputButton.Left) return;

        GameObject hitObj = eventData.pointerCurrentRaycast.gameObject;
        isHovered = hitObj != null && (hitObj == gameObject || hitObj.transform.IsChildOf(transform));
        ApplyVisualState(isHovered || isSelected);
    }

    public void OnSelect(BaseEventData eventData)
    {
        if (!CanInteract || !enableHoverEffects) return;
        ApplyVisualState(true);
    }

    public void OnDeselect(BaseEventData eventData)
    {
        if (!enableHoverEffects) return;
        ApplyVisualState(isSelected);
    }
    #endregion

    #region Logic & Setters
    private void HandleOnClick()
    {
        if (!CanInteract) return;
        OnClick?.Invoke();
    }

    public void SetSelected(bool state)
    {
        isSelected = state;
        ApplyVisualState(isSelected);
    }

    public void SetLabel(LocalizedString newLabel)
    {
        SetLocalizedLabel(newLabel);
    }

    private void RebuildStyleTargetsIfNeeded()
    {
        if (_styleTargetsCached && Application.isPlaying) return;

        _styleTargets.Clear();
        AddStyleTarget(spriteColorChanger);
        AddStyleTarget(fontColorChangerLabel);
        AddStyleTarget(spriteChanger);
        AddStyleTarget(fontChangerLabel);

        if (extraStyleChangers != null)
        {
            for (int i = 0; i < extraStyleChangers.Length; i++)
            {
                if (extraStyleChangers[i] is IThemeStyleable styleable)
                {
                    AddStyleTarget(styleable);
                }
            }
        }

        _styleTargetsCached = true;
    }

    private void AddStyleTarget(IThemeStyleable target)
    {
        if (target != null && !_styleTargets.Contains(target))
        {
            _styleTargets.Add(target);
        }
    }

    private void ApplyVisualState(bool showAsSelected)
    {
        if (rectTransform != null)
        {
            rectTransform.DOKill();

            if (changeSizeWhenSelected)
            {
                rectTransform.DOSizeDelta(showAsSelected ? selectedSizeDelta : originalSizeDelta, tweenDuration).SetEase(tweenEase).SetUpdate(true);
                rectTransform.DOScale(showAsSelected ? selectedScale : originalScale, tweenDuration).SetEase(tweenEase).SetUpdate(true);
            }
            else
            {
                rectTransform.DOScale(originalScale, tweenDuration).SetEase(tweenEase).SetUpdate(true);
            }
        }

        RebuildStyleTargetsIfNeeded();
        int stateIndex = showAsSelected ? 1 : 0;

        for (int i = 0; i < _styleTargets.Count; i++)
        {
            _styleTargets[i].ApplyTheme(stateIndex, tweenDuration);
        }
    }
    #endregion
}
