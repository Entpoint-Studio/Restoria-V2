using System;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using DG.Tweening;

public class ButtonInputInstructionUI : InputInstructionUI,
    IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler,
    ISelectHandler, IDeselectHandler, ISubmitHandler
{
    [Header("Button")]
    [SerializeField] protected Button button;
    public Button Button => button;

    public Action OnClick;

    [Header("Hover & Press Scale Settings")]
    [SerializeField] private RectTransform animatedTextRect;
    [SerializeField] private float hoverScale = 1.05f;
    [SerializeField] private float pressScaleModifier = 0.95f;
    [SerializeField] private float tweenDuration = 0.2f;
    [SerializeField] private Ease tweenEase = Ease.OutQuad;

    private Vector3 _originalScale = Vector3.one;
    private bool _isHovered;

    protected override void Awake()
    {
        themeTransitionDuration = tweenDuration;

        base.Awake();

        if (button == null) TryGetComponent(out button);

        if (button != null)
        {
            button.onClick.AddListener(HandleOnButtonClicked);
        }

        CacheAnimatedRect();
    }

    protected override void OnDisable()
    {
        base.OnDisable();

        if (_isHovered)
        {
            CursorController.instance?.SetCursorState(CursorState.DefaultRounded);
        }

        _isHovered = false;

        if (animatedTextRect != null)
        {
            animatedTextRect.DOKill();
            animatedTextRect.localScale = _originalScale;
        }
    }

    protected override void OnDestroy()
    {
        base.OnDestroy();

        if (button != null) button.onClick.RemoveListener(HandleOnButtonClicked);
        if (animatedTextRect != null) animatedTextRect.DOKill();
    }

#if UNITY_EDITOR
    protected override void OnValidate()
    {
        themeTransitionDuration = tweenDuration;
        base.OnValidate();

        if (Application.isPlaying) return;

        UnityEditor.EditorApplication.delayCall += () =>
        {
            if (this == null) return;
            if (button == null) TryGetComponent(out button);
            if (animatedTextRect == null && textInfo != null) animatedTextRect = textInfo.rectTransform;
        };
    }
#endif

    private void CacheAnimatedRect()
    {
        if (animatedTextRect == null && textInfo != null)
        {
            animatedTextRect = textInfo.rectTransform;
        }

        if (animatedTextRect != null)
        {
            _originalScale = animatedTextRect.localScale;
        }
    }

    protected override bool CanProcessInput() => IsInteractable();

    protected override void OnHoldInputStateChanged()
    {
        UpdateScaleTween();
    }

    protected override void HandleActionTriggered()
    {
        base.HandleActionTriggered();
        PlayQuickPunchScale();
        OnClick?.Invoke();
    }

    private void HandleOnButtonClicked()
    {
        if (!IsInteractable() || isHolding) return;
        OnClick?.Invoke();
    }

    private bool IsInteractable() => button == null || button.interactable;

    #region Pointer & Navigation Events
    public void OnPointerEnter(PointerEventData eventData)
    {
        if (!IsInteractable()) return;
        _isHovered = true;
        UpdateScaleTween();
        CursorController.instance?.SetCursorState(CursorState.Hover);
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        if (!IsInteractable()) return;
        _isHovered = false;
        SetExternalHoldInput(false);
        UpdateScaleTween();
        CursorController.instance?.SetCursorState(CursorState.DefaultRounded);
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        if (!IsInteractable() || eventData.button != PointerEventData.InputButton.Left) return;
        SetExternalHoldInput(true);
        UpdateScaleTween();
    }

    public void OnPointerUp(PointerEventData eventData)
    {
        if (!IsInteractable() || eventData.button != PointerEventData.InputButton.Left) return;

        GameObject hitObj = eventData.pointerCurrentRaycast.gameObject;
        _isHovered = hitObj != null && (hitObj == gameObject || hitObj.transform.IsChildOf(transform));

        SetExternalHoldInput(false);
        UpdateScaleTween();
    }

    public void OnSelect(BaseEventData eventData)
    {
        if (!IsInteractable()) return;
        _isHovered = true;
        UpdateScaleTween();
    }

    public void OnDeselect(BaseEventData eventData)
    {
        _isHovered = false;
        SetExternalHoldInput(false);
        UpdateScaleTween();
    }

    public void OnSubmit(BaseEventData eventData)
    {
        if (!IsInteractable() || isHolding) return;
        PlayQuickPunchScale();
    }
    #endregion

    private void UpdateScaleTween()
    {
        if (animatedTextRect == null) return;

        bool isPressed = IsCurrentlyHoldingInput;

        animatedTextRect.DOKill();
        Vector3 targetScale = _originalScale;
        if (_isHovered) targetScale *= hoverScale;
        if (isPressed) targetScale *= pressScaleModifier;

        if (!Application.isPlaying)
        {
            animatedTextRect.localScale = targetScale;
            return;
        }

        animatedTextRect.DOScale(targetScale, tweenDuration)
            .SetEase(isPressed ? Ease.OutBack : tweenEase)
            .SetUpdate(ignoreTimeScale);
    }

    private void PlayQuickPunchScale()
    {
        if (animatedTextRect == null || !Application.isPlaying) return;

        animatedTextRect.DOKill();
        Vector3 baseTarget = _isHovered ? _originalScale * hoverScale : _originalScale;
        animatedTextRect.localScale = baseTarget * pressScaleModifier;
        animatedTextRect.DOScale(baseTarget, tweenDuration)
            .SetEase(Ease.OutBack)
            .SetUpdate(ignoreTimeScale);
    }
}
