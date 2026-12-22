using UnityEngine;
using DG.Tweening;

public class TutorialResetPanningAnimator : TutorialAnimatorBase
{
    [Header("UI Elements")]
    [SerializeField] private RectTransform shiftKeyIcon;
    [SerializeField] private RectTransform radiatingLines;
    [SerializeField] private CanvasGroup radiatingLinesCanvasGroup;
    [SerializeField] private RectTransform doubleTapText;

    [Header("Timing")]
    [SerializeField] private int initialLoopCount = 2;

    private Sequence hintSequence;

    protected override void OnEnable()
    {
        base.OnEnable();

        InteractionEvents.OnPanningReset += HandlePanningReset;

        HideUIElements();

        if (!isTaskCompleted)
        {
            StartTutorialSequence(false);
        }
    }

    protected override void OnDisable()
    {
        base.OnDisable();
        InteractionEvents.OnPanningReset -= HandlePanningReset;
    }

    private void HandlePanningReset()
    {
        CompleteTutorial();
    }

    protected override void SetupUIAndPlayAnimation()
    {
        if (shiftKeyIcon != null) shiftKeyIcon.gameObject.SetActive(true);
        if (radiatingLines != null) radiatingLines.gameObject.SetActive(true);
        if (doubleTapText != null) doubleTapText.gameObject.SetActive(true);

        if (overlayController != null)
        {
            overlayController.ShowOverlay(null);
        }

        PlayResetPanningAnimation();
    }

    protected override void HideUIElements()
    {
        if (shiftKeyIcon != null) shiftKeyIcon.gameObject.SetActive(false);
        if (radiatingLines != null) radiatingLines.gameObject.SetActive(false);
        if (doubleTapText != null) doubleTapText.gameObject.SetActive(false);

        if (overlayController != null) overlayController.HideOverlay();
    }

    protected override void KillSequence()
    {
        hintSequence?.Kill();
        hintSequence = null;
    }

    private void PlayResetPanningAnimation()
    {
        KillSequence();

        if (shiftKeyIcon != null) shiftKeyIcon.localScale = Vector3.one;
        if (radiatingLines != null) radiatingLines.localScale = Vector3.one * 0.8f;
        if (radiatingLinesCanvasGroup != null) radiatingLinesCanvasGroup.alpha = 0f;
        if (doubleTapText != null) doubleTapText.localScale = Vector3.one;

        hintSequence = DOTween.Sequence();
        hintSequence.AppendInterval(0.6f);
        AppendTap(hintSequence);
        hintSequence.AppendInterval(0.08f);
        AppendTap(hintSequence, popText: true);
        hintSequence.AppendInterval(0.5f);

        int loops = isFirstPhase ? Mathf.Max(1, initialLoopCount) : 1;

        hintSequence
            .SetLoops(loops)
            .SetUpdate(true)
            .OnComplete(() =>
            {
                if (isFirstPhase)
                {
                    currentLoopCount = 2; // Langsung akhiri fase awal & sembunyikan
                }
                OnSequenceLoopComplete();
            });
    }

    private void AppendTap(Sequence seq, bool popText = false)
    {
        if (shiftKeyIcon != null)
        {
            seq.Append(shiftKeyIcon.DOScale(new Vector3(0.85f, 0.85f, 1f), 0.1f).SetEase(Ease.OutQuad));
        }

        if (radiatingLines != null)
        {
            seq.Join(radiatingLines.DOScale(1.1f, 0.1f).SetEase(Ease.OutBack));
        }

        if (radiatingLinesCanvasGroup != null)
        {
            seq.Join(radiatingLinesCanvasGroup.DOFade(1f, 0.08f));
        }

        if (popText && doubleTapText != null)
        {
            seq.Join(doubleTapText.DOScale(1.25f, 0.1f).SetEase(Ease.OutBack));
        }

        if (shiftKeyIcon != null)
        {
            seq.Append(shiftKeyIcon.DOScale(Vector3.one, 0.12f).SetEase(Ease.OutQuad));
        }

        if (radiatingLinesCanvasGroup != null)
        {
            seq.Join(radiatingLinesCanvasGroup.DOFade(0f, 0.15f));
        }

        if (radiatingLines != null)
        {
            seq.Join(radiatingLines.DOScale(0.8f, 0.15f));
        }

        if (popText && doubleTapText != null)
        {
            seq.Join(doubleTapText.DOScale(Vector3.one, 0.15f).SetEase(Ease.OutQuad));
        }
    }
}