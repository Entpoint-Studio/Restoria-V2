using UnityEngine;
using UnityEngine.UI;
using DG.Tweening;

public class TutorialChiselAnimator : TutorialAnimatorBase
{
    [Header("UI Hand Cursor")]
    [SerializeField] private RectTransform uiCursorRect;
    [SerializeField] private Image uiCursorImage;
    [SerializeField] private Sprite cursorDefaultSprite;
    [SerializeField] private Sprite cursorPointSprite;
    [SerializeField] private Sprite cursorGrabSprite;

    [Header("Physical Mouse Indicator")]
    [SerializeField] private Image physicalMouseImage;
    [SerializeField] private Sprite mouseDefaultSprite;
    [SerializeField] private Sprite mouseLeftClickSprite;
    [SerializeField] private GameObject clickIndicator;

    [Header("Target Mode")]
    [Tooltip("If true, elevates and points to chiselUIRect. If false, uses the original chisel3DTransform.")]
    [SerializeField] private bool useUITarget = true;

    [Header("UI Target (Highlight Over Overlay)")]
    [Tooltip("Assign the Chisel UI button here (e.g., Tool_2 from CanvasTool)")]
    [SerializeField] private RectTransform chiselUIRect;
    [Tooltip("CanvasTutorialOverlay is Order 10, so 11 places this UI right on top of it")]
    [SerializeField] private int highlightSortingOrder = 11;
    [SerializeField] private string highlightSortingLayer = "Default";

    [Header("3D Targets (Dynamic Positioning)")]
    [SerializeField] private Transform chisel3DTransform;
    [Tooltip("Moves the dot to the left! (-40 is slightly left of center)")]
    [SerializeField] private Vector2 targetDirtOffset = new Vector2(-40f, 0f);

    [Header("UI Elements")]
    [Tooltip("Pivot MUST be X:0, Y:0.5 for the stretch to work!")]
    [SerializeField] private RectTransform dottedLine;
    [SerializeField] private RectTransform targetCircleDot;

    [Header("Animation Settings")]
    [SerializeField] private float moveDuration = 1.2f;

    private static readonly Vector2 TapPunchOffset = new Vector2(15f, -15f);

    // Cached sequence & position tracking
    private Sequence chiselSequence;
    private float defaultLineHeight;
    private Vector2 cachedStartPos;
    private Vector2 cachedEndPos;
    private Vector2 builtStartPos;
    private Vector2 builtEndPos;

    // Pre-cached GameObjects & Hierarchy references
    private GameObject uiCursorGO;
    private GameObject dottedLineGO;
    private GameObject targetDotGO;
    private RectTransform lineParentRect;
    private Camera tutorialUICam;
    private Camera toolUICam;

    // Cached state & UI override components
    private Canvas chiselOverrideCanvas;
    private GraphicRaycaster chiselOverrideRaycaster;
    private bool isSortingElevated;
    private bool isOverlayShown;

    private void Awake()
    {
        if (uiCursorRect != null) uiCursorGO = uiCursorRect.gameObject;
        if (targetCircleDot != null) targetDotGO = targetCircleDot.gameObject;

        if (dottedLine != null)
        {
            dottedLineGO = dottedLine.gameObject;
            defaultLineHeight = dottedLine.sizeDelta.y;
            lineParentRect = dottedLine.parent as RectTransform;

            Canvas tutorialCanvas = dottedLine.GetComponentInParent<Canvas>();
            if (tutorialCanvas != null && tutorialCanvas.renderMode != RenderMode.ScreenSpaceOverlay)
            {
                tutorialUICam = tutorialCanvas.worldCamera;
            }
        }

        if (chiselUIRect != null)
        {
            Canvas toolCanvas = chiselUIRect.GetComponentInParent<Canvas>();
            toolUICam = (toolCanvas != null && toolCanvas.renderMode != RenderMode.ScreenSpaceOverlay)
                ? toolCanvas.worldCamera
                : tutorialUICam;
        }
    }

    protected override void OnEnable()
    {
        base.OnEnable();
        HideUIElements();
        StartTutorialSequence(true);
    }

    // NOTE: Base OnDisable() is intentionally NOT shadowed!
    // TutorialAnimatorBase.OnDisable() unsubscribes events and calls StopAnimation() -> KillSequence() + HideUIElements().

    private void OnDestroy()
    {
        if (chiselSequence != null)
        {
            chiselSequence.Kill();
            chiselSequence = null;
        }
    }

    protected override void SetupUIAndPlayAnimation()
    {
        if (uiCursorGO != null) uiCursorGO.SetActive(true);
        if (dottedLineGO != null) dottedLineGO.SetActive(true);

        Transform inspectPoint = assemblyService != null ? assemblyService.GetInspectPoint() : null;

        // Avoid re-triggering overlay fade/MMF feedbacks on Loop 2 of isFirstPhase
        if (!isOverlayShown)
        {
            if (overlayController != null)
            {
                if (inspectPoint != null)
                    overlayController.ShowOverlay(inspectPoint);

                if (!useUITarget && chisel3DTransform != null)
                    overlayController.ShowOverlay(chisel3DTransform);
            }

            if (useUITarget)
            {
                ElevateChiselUISorting();
            }

            TutorialService.OnTutorialHighlightOn?.Invoke(ToolType.Chisel);
            isOverlayShown = true;
        }

        CalculateTargetPositions(inspectPoint);

        if (targetCircleDot != null)
        {
            targetDotGO.SetActive(true);
            targetCircleDot.anchoredPosition = cachedEndPos;
            targetCircleDot.localScale = Vector3.zero;
        }

        PlayOrRebuildSequence();
    }

    private void CalculateTargetPositions(Transform inspectPoint)
    {
        if (lineParentRect == null) return;

        // 1. Start Position (UI Tool Button or 3D Tool)
        if (useUITarget && chiselUIRect != null)
        {
            Vector2 chiselScreen = RectTransformUtility.WorldToScreenPoint(toolUICam, chiselUIRect.position);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(lineParentRect, chiselScreen, tutorialUICam, out cachedStartPos);
        }
        else if (mainCam != null && chisel3DTransform != null)
        {
            Vector2 chiselScreen = mainCam.WorldToScreenPoint(chisel3DTransform.position);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(lineParentRect, chiselScreen, tutorialUICam, out cachedStartPos);
        }

        // 2. End Position (3D Coin Inspect Point)
        if (mainCam != null && inspectPoint != null)
        {
            Vector2 coinScreen = mainCam.WorldToScreenPoint(inspectPoint.position);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(lineParentRect, coinScreen, tutorialUICam, out cachedEndPos);
            cachedEndPos += targetDirtOffset;
        }
    }

    private void ElevateChiselUISorting()
    {
        if (chiselUIRect == null) return;

        if (chiselOverrideCanvas == null && !chiselUIRect.TryGetComponent(out chiselOverrideCanvas))
        {
            chiselOverrideCanvas = chiselUIRect.gameObject.AddComponent<Canvas>();
        }

        if (chiselOverrideRaycaster == null && !chiselUIRect.TryGetComponent(out chiselOverrideRaycaster))
        {
            chiselOverrideRaycaster = chiselUIRect.gameObject.AddComponent<GraphicRaycaster>();
        }

        chiselOverrideRaycaster.enabled = !isFirstPhase;

        if (!isSortingElevated)
        {
            chiselOverrideCanvas.overrideSorting = true;
            chiselOverrideCanvas.sortingLayerName = highlightSortingLayer;
            chiselOverrideCanvas.sortingOrder = highlightSortingOrder;
            isSortingElevated = true;
        }
    }

    private void RestoreChiselUISorting()
    {
        if (chiselOverrideRaycaster != null) chiselOverrideRaycaster.enabled = true;

        if (!isSortingElevated) return;

        if (chiselOverrideCanvas != null) chiselOverrideCanvas.overrideSorting = false;
        isSortingElevated = false;
    }

    protected override void HideUIElements()
    {
        if (uiCursorGO != null) uiCursorGO.SetActive(false);
        if (dottedLineGO != null) dottedLineGO.SetActive(false);
        if (clickIndicator != null) clickIndicator.SetActive(false);
        if (targetDotGO != null) targetDotGO.SetActive(false);

        // Note: TutorialAnimatorBase.StopAnimation() already calls overlayController.HideOverlay()
        // Only call HideOverlay here if HideUIElements was called standalone (e.g., in OnEnable)
        if (!isAnimationPlaying && isOverlayShown && overlayController != null)
        {
            overlayController.HideOverlay();
        }

        isOverlayShown = false;
        RestoreChiselUISorting();
    }

    protected override void KillSequence()
    {
        // Pause & rewind instead of destroying so idle-timeout replays allocate 0 bytes!
        if (chiselSequence != null && chiselSequence.IsActive())
        {
            chiselSequence.Pause();
            chiselSequence.Rewind();
        }
    }

    private void ResetVisualState()
    {
        if (physicalMouseImage != null) physicalMouseImage.sprite = mouseDefaultSprite;
        if (clickIndicator != null) clickIndicator.SetActive(false);
        if (targetCircleDot != null) targetCircleDot.localScale = Vector3.zero;
        if (uiCursorImage != null) uiCursorImage.sprite = cursorDefaultSprite;
        if (uiCursorRect != null) uiCursorRect.anchoredPosition = cachedStartPos;

        if (dottedLine != null)
        {
            dottedLine.anchoredPosition = cachedStartPos;
            dottedLine.sizeDelta = new Vector2(0f, defaultLineHeight);
        }
    }

    private void PlayOrRebuildSequence()
    {
        // Check if camera zoom/rotation or screen resolution shifted the positions since last build
        bool positionsChanged = (cachedStartPos - builtStartPos).sqrMagnitude > 0.01f ||
                                (cachedEndPos - builtEndPos).sqrMagnitude > 0.01f;

        if (chiselSequence != null && chiselSequence.IsActive() && !positionsChanged)
        {
            ResetVisualState();
            chiselSequence.Restart();
            return;
        }

        // Only destroy and rebuild if it's the very first run OR the player zoomed/moved the coin
        if (chiselSequence != null)
        {
            chiselSequence.Kill();
            chiselSequence = null;
        }

        builtStartPos = cachedStartPos;
        builtEndPos = cachedEndPos;

        ResetVisualState();

        float totalDistance = Vector2.Distance(cachedStartPos, cachedEndPos);
        if (dottedLine != null)
        {
            Vector2 direction = cachedEndPos - cachedStartPos;
            float angle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
            dottedLine.localRotation = Quaternion.Euler(0f, 0f, angle);
        }

        chiselSequence = DOTween.Sequence()
            .SetAutoKill(false)
            .SetLink(gameObject, LinkBehaviour.KillOnDestroy);

        // 1. INITIAL DELAY & POINT CURSOR
        chiselSequence.AppendInterval(0.3f);
        chiselSequence.AppendCallback(() =>
        {
            if (uiCursorImage != null) uiCursorImage.sprite = cursorPointSprite;
        });
        chiselSequence.AppendInterval(0.3f);

        // 2. CLICK AND GRAB THE CHISEL
        chiselSequence.AppendCallback(() =>
        {
            if (physicalMouseImage != null) physicalMouseImage.sprite = mouseLeftClickSprite;
            if (uiCursorImage != null) uiCursorImage.sprite = cursorGrabSprite;
            if (clickIndicator != null) clickIndicator.SetActive(true);
        });
        chiselSequence.AppendInterval(0.2f);

        // 3. SHOW THE TARGET DOT
        if (targetCircleDot != null)
        {
            chiselSequence.Append(targetCircleDot.DOScale(Vector3.one, 0.2f).SetEase(Ease.OutBack));
        }

        // 4. START MOVE
        chiselSequence.AppendCallback(() =>
        {
            if (clickIndicator != null) clickIndicator.SetActive(false);
        });

        if (uiCursorRect != null)
        {
            chiselSequence.Append(uiCursorRect.DOAnchorPos(cachedEndPos, moveDuration).SetEase(Ease.InOutSine));
        }

        if (dottedLine != null)
        {
            chiselSequence.Join(dottedLine.DOSizeDelta(new Vector2(totalDistance, defaultLineHeight), moveDuration).SetEase(Ease.InOutSine));
        }

        // 5. ARRIVE AT COIN & TAP
        chiselSequence.AppendCallback(() =>
        {
            if (physicalMouseImage != null) physicalMouseImage.sprite = mouseLeftClickSprite;
            if (clickIndicator != null) clickIndicator.SetActive(true);
        });

        if (uiCursorRect != null)
        {
            chiselSequence.Append(uiCursorRect.DOPunchAnchorPos(TapPunchOffset, 0.35f, 15, 1f));
        }

        chiselSequence.AppendCallback(() =>
        {
            if (physicalMouseImage != null) physicalMouseImage.sprite = mouseDefaultSprite;
            if (clickIndicator != null) clickIndicator.SetActive(false);
        });

        // 6. CLEANUP
        if (targetCircleDot != null)
        {
            chiselSequence.Append(targetCircleDot.DOScale(Vector3.zero, 0.2f));
        }

        chiselSequence.AppendInterval(0.5f);
        chiselSequence.OnComplete(OnSequenceLoopComplete);
        chiselSequence.Play();
    }
}