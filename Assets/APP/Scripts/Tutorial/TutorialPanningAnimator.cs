using UnityEngine;
using DG.Tweening;

public class TutorialPanningAnimator : TutorialAnimatorBase
{
    [Header("UI Elements")]
    [SerializeField] private RectTransform mouseIcon;
    [SerializeField] private RectTransform clickIcon;
    [SerializeField] private CanvasGroup clickCanvasGroup;

    [Header("Panning Settings")]
    [SerializeField] private Vector2 mouseMoveOffset = new Vector2(120f, 60f);
    [SerializeField] private float moveDuration = 0.8f;
    [SerializeField] private float requiredPanDistance = 250f;

    private Sequence hintSequence;
    private Vector2 initialMousePos;
    private float accumulatedPanDistance;

    private void Awake()
    {
        if (mouseIcon != null) initialMousePos = mouseIcon.anchoredPosition;
    }

    protected override void OnEnable()
    {
        base.OnEnable();
        accumulatedPanDistance = 0f;

        InteractionEvents.OnPanningPerformed += HandlePanningPerformed;

        StartTutorialSequence(false);
    }

    protected override void OnDisable()
    {
        base.OnDisable();
        InteractionEvents.OnPanningPerformed -= HandlePanningPerformed;
    }

    private void HandlePanningPerformed(Vector2 delta)
    {
        accumulatedPanDistance += delta.magnitude;

        if (accumulatedPanDistance >= requiredPanDistance)
        {
            CompleteTutorial();
        }
    }

    protected override void SetupUIAndPlayAnimation()
    {
        if (mouseIcon != null) mouseIcon.gameObject.SetActive(true);
        if (clickIcon != null) clickIcon.gameObject.SetActive(true);

        if (overlayController != null)
        {
            overlayController.ShowOverlay(null);
        }

        PlayPanningAnimation();
    }

    protected override void HideUIElements()
    {
        if (mouseIcon != null) mouseIcon.gameObject.SetActive(false);
        if (clickIcon != null) clickIcon.gameObject.SetActive(false);

        if (overlayController != null) overlayController.HideOverlay();
    }

    protected override void KillSequence()
    {
        hintSequence?.Kill();
    }

    private void PlayPanningAnimation()
    {
        KillSequence();

        if (mouseIcon != null)
        {
            mouseIcon.anchoredPosition = initialMousePos;
            mouseIcon.localScale = Vector3.one;
        }

        if (clickIcon != null) clickIcon.localScale = Vector3.one * 0.6f;
        if (clickCanvasGroup != null) clickCanvasGroup.alpha = 0f;

        hintSequence = DOTween.Sequence();

        hintSequence.AppendInterval(0.4f);

        if (mouseIcon != null)
        {
            hintSequence.Append(mouseIcon.DOScale(0.92f, 0.15f).SetEase(Ease.OutQuad));
        }

        if (clickIcon != null)
        {
            hintSequence.Join(clickIcon.DOScale(1f, 0.15f).SetEase(Ease.OutBack));
        }

        if (clickCanvasGroup != null)
        {
            hintSequence.Join(clickCanvasGroup.DOFade(1f, 0.12f));
        }

        hintSequence.AppendInterval(0.15f);

        if (mouseIcon != null)
        {
            hintSequence.Append(mouseIcon.DOAnchorPos(initialMousePos + mouseMoveOffset, moveDuration).SetEase(Ease.InOutSine));
            hintSequence.Append(mouseIcon.DOAnchorPos(initialMousePos - mouseMoveOffset, moveDuration * 1.2f).SetEase(Ease.InOutSine));
        }

        if (mouseIcon != null)
        {
            hintSequence.Append(mouseIcon.DOScale(Vector3.one, 0.2f).SetEase(Ease.OutBack));
        }

        if (clickCanvasGroup != null)
        {
            hintSequence.Join(clickCanvasGroup.DOFade(0f, 0.2f));
        }

        if (clickIcon != null)
        {
            hintSequence.Join(clickIcon.DOScale(0.6f, 0.2f).SetEase(Ease.InQuad));
        }

        if (mouseIcon != null)
        {
            hintSequence.Append(mouseIcon.DOAnchorPos(initialMousePos, 0.35f).SetEase(Ease.InOutQuad));
        }

        hintSequence.SetLoops(-1).SetUpdate(true);
    }
}