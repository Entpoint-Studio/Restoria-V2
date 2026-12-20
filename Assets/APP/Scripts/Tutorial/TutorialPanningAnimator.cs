using UnityEngine;
using DG.Tweening;

public class TutorialPanningAnimator : TutorialAnimatorBase
{
    [Header("UI Elements")]
    [SerializeField] private RectTransform shiftKeyIcon;
    [SerializeField] private RectTransform radiatingLines;
    [SerializeField] private CanvasGroup radiatingLinesCanvasGroup;
    [SerializeField] private RectTransform mouseIcon;

    [Header("Panning Settings")]
    [SerializeField] private Vector2 mouseMoveOffset = new Vector2(120f, 60f);
    [SerializeField] private float moveDuration = 1.0f;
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
        if (shiftKeyIcon != null) shiftKeyIcon.gameObject.SetActive(true);
        if (radiatingLines != null) radiatingLines.gameObject.SetActive(true);
        if (mouseIcon != null) mouseIcon.gameObject.SetActive(true);

        if (overlayController != null)
        {
            overlayController.ShowOverlay(null);
        }

        PlayPanningAnimation();
    }

    protected override void HideUIElements()
    {
        if (shiftKeyIcon != null) shiftKeyIcon.gameObject.SetActive(false);
        if (radiatingLines != null) radiatingLines.gameObject.SetActive(false);
        if (mouseIcon != null) mouseIcon.gameObject.SetActive(false);

        if (overlayController != null) overlayController.HideOverlay();
    }

    protected override void KillSequence()
    {
        hintSequence?.Kill();
    }

    private void PlayPanningAnimation()
    {
        KillSequence();

        shiftKeyIcon.localScale = Vector3.one;
        radiatingLines.localScale = Vector3.one * 0.8f;
        if (radiatingLinesCanvasGroup != null) radiatingLinesCanvasGroup.alpha = 0f;
        if (mouseIcon != null) mouseIcon.anchoredPosition = initialMousePos;

        hintSequence = DOTween.Sequence();

        hintSequence.AppendInterval(0.5f);

        hintSequence.Append(shiftKeyIcon.DOScale(new Vector3(0.85f, 0.85f, 1f), 0.15f).SetEase(Ease.OutQuad));

        hintSequence.Join(radiatingLines.DOScale(1.1f, 0.15f).SetEase(Ease.OutBack));
        if (radiatingLinesCanvasGroup != null)
        {
            hintSequence.Join(radiatingLinesCanvasGroup.DOFade(1f, 0.1f));
        }

        if (mouseIcon != null)
        {
            hintSequence.Append(mouseIcon.DOAnchorPos(initialMousePos + mouseMoveOffset, moveDuration).SetEase(Ease.InOutSine));
        }

        hintSequence.Append(shiftKeyIcon.DOScale(Vector3.one, 0.2f).SetEase(Ease.OutBounce));

        if (radiatingLinesCanvasGroup != null)
        {
            hintSequence.Join(radiatingLinesCanvasGroup.DOFade(0f, 0.3f));
        }
        hintSequence.Join(radiatingLines.DOScale(0.8f, 0.3f));

        if (mouseIcon != null)
        {
            hintSequence.Join(mouseIcon.DOAnchorPos(initialMousePos, 0.3f).SetEase(Ease.InOutQuad));
        }

        hintSequence.SetLoops(-1).SetUpdate(true);
    }
}