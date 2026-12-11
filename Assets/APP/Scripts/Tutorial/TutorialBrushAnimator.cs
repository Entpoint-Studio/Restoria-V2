using UnityEngine;
using UnityEngine.UI;
using DG.Tweening;
using VContainer;

public class TutorialBrushAnimator : TutorialAnimatorBase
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
    [Tooltip("If true, elevates and points to brushUIRect. If false, uses the original brush3DTransform.")]
    [SerializeField] private bool useUITarget = true;

    [Header("UI Target (Highlight Over Overlay)")]
    [Tooltip("Assign the Brush UI button here (e.g., Tool_1 or Tool_3 from CanvasTool)")]
    [SerializeField] private RectTransform brushUIRect;
    [Tooltip("CanvasTutorialOverlay is Order 10, so 11 places this UI right on top of it")]
    [SerializeField] private int highlightSortingOrder = 11;
    [SerializeField] private string highlightSortingLayer = "Default";

    [Header("3D Targets (Dynamic Positioning)")]
    [Tooltip("Drag the actual 3D Brush GameObject from your scene here")]
    [SerializeField] private Transform brush3DTransform;
    [Tooltip("Adjust this to nudge the target dot (0,0 is dead center)")]
    [SerializeField] private Vector2 targetDirtOffset = new Vector2(-40f, 0f);

    [Header("UI Elements")]
    [Tooltip("Pivot MUST be X:0, Y:0.5 for the stretch to work!")]
    [SerializeField] private RectTransform dottedLine;
    [SerializeField] private RectTransform targetCircleDot;

    [Header("Animation Settings")]
    [SerializeField] private float moveDuration = 1.2f;

    private static readonly Vector2 ScrubPunchOffset = new Vector2(40f, 0f);

    private ToolService toolService;

    // Cached sequence & position tracking
    private Sequence brushSequence;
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
    private Canvas brushOverrideCanvas;
    private GraphicRaycaster brushOverrideRaycaster;
    private bool isSortingElevated;
    private bool isOverlayShown;

    // Inject the ToolService so we can force the player to drop the Chisel
    [Inject]
    public void ConstructChild(ToolService toolService)
    {
        this.toolService = toolService;
    }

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

        if (brushUIRect != null)
        {
            Canvas toolCanvas = brushUIRect.GetComponentInParent<Canvas>();
            toolUICam = (toolCanvas != null && toolCanvas.renderMode != RenderMode.ScreenSpaceOverlay)
                ? toolCanvas.worldCamera
                : tutorialUICam;
        }
    }

    protected override void OnEnable()
    {
        base.OnEnable();

        if (toolService != null)
        {
            toolService.ForceReturnTool();
        }

        HideUIElements();
        StartTutorialSequence(true);
    }

    // NOTE: Base OnDisable() is intentionally NOT shadowed!
    // TutorialAnimatorBase.OnDisable() unsubscribes events and calls StopAnimation() -> KillSequence() + HideUIElements().

    private void OnDestroy()
    {
        if (brushSequence != null)
        {
            brushSequence.Kill();
            brushSequence = null;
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

                if (!useUITarget && brush3DTransform != null)
                    overlayController.ShowOverlay(brush3DTransform);
            }

            if (useUITarget)
            {
                ElevateBrushUISorting();
            }

            // Force the Brush outline to turn on
            TutorialService.OnTutorialHighlightOn?.Invoke(ToolType.Brush);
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

        // 1. Start Position (UI Brush Button or 3D Brush)
        if (useUITarget && brushUIRect != null)
        {
            Vector2 brushScreen = RectTransformUtility.WorldToScreenPoint(toolUICam, brushUIRect.position);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(lineParentRect, brushScreen, tutorialUICam, out cachedStartPos);
        }
        else if (mainCam != null && brush3DTransform != null)
        {
            Vector2 brushScreen = mainCam.WorldToScreenPoint(brush3DTransform.position);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(lineParentRect, brushScreen, tutorialUICam, out cachedStartPos);
        }

        // 2. End Position (3D Coin Inspect Point)
        if (mainCam != null && inspectPoint != null)
        {
            Vector2 coinScreen = mainCam.WorldToScreenPoint(inspectPoint.position);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(lineParentRect, coinScreen, tutorialUICam, out cachedEndPos);
            cachedEndPos += targetDirtOffset;
        }
    }

    private void ElevateBrushUISorting()
    {
        if (brushUIRect == null) return;

        if (brushOverrideCanvas == null && !brushUIRect.TryGetComponent(out brushOverrideCanvas))
        {
            brushOverrideCanvas = brushUIRect.gameObject.AddComponent<Canvas>();
        }

        if (brushOverrideRaycaster == null && !brushUIRect.TryGetComponent(out brushOverrideRaycaster))
        {
            brushOverrideRaycaster = brushUIRect.gameObject.AddComponent<GraphicRaycaster>();
        }

        brushOverrideRaycaster.enabled = !isFirstPhase;

        if (!isSortingElevated)
        {
            brushOverrideCanvas.overrideSorting = true;
            brushOverrideCanvas.sortingLayerName = highlightSortingLayer;
            brushOverrideCanvas.sortingOrder = highlightSortingOrder;
            isSortingElevated = true;
        }
    }

    private void RestoreBrushUISorting()
    {
        if (brushOverrideRaycaster != null) brushOverrideRaycaster.enabled = true;

        if (!isSortingElevated) return;

        if (brushOverrideCanvas != null) brushOverrideCanvas.overrideSorting = false;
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
        RestoreBrushUISorting();
    }

    protected override void KillSequence()
    {
        // Pause & rewind instead of destroying so idle-timeout replays allocate 0 bytes!
        if (brushSequence != null && brushSequence.IsActive())
        {
            brushSequence.Pause();
            brushSequence.Rewind();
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

        if (brushSequence != null && brushSequence.IsActive() && !positionsChanged)
        {
            ResetVisualState();
            brushSequence.Restart();
            return;
        }

        // Only destroy and rebuild if it's the very first run OR the player zoomed/moved the coin
        if (brushSequence != null)
        {
            brushSequence.Kill();
            brushSequence = null;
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

        brushSequence = DOTween.Sequence()
            .SetAutoKill(false)
            .SetLink(gameObject, LinkBehaviour.KillOnDestroy);

        // 1. INITIAL DELAY & POINT CURSOR
        brushSequence.AppendInterval(0.3f);
        brushSequence.AppendCallback(() =>
        {
            if (uiCursorImage != null) uiCursorImage.sprite = cursorPointSprite;
        });
        brushSequence.AppendInterval(0.3f);

        // 2. CLICK AND GRAB THE BRUSH
        brushSequence.AppendCallback(() =>
        {
            if (physicalMouseImage != null) physicalMouseImage.sprite = mouseLeftClickSprite;
            if (uiCursorImage != null) uiCursorImage.sprite = cursorGrabSprite;
            if (clickIndicator != null) clickIndicator.SetActive(true);
        });
        brushSequence.AppendInterval(0.2f);

        // 3. SHOW THE TARGET DOT
        if (targetCircleDot != null)
        {
            brushSequence.Append(targetCircleDot.DOScale(Vector3.one, 0.2f).SetEase(Ease.OutBack));
        }

        // 4. START MOVE
        brushSequence.AppendCallback(() =>
        {
            if (clickIndicator != null) clickIndicator.SetActive(false);
        });

        if (uiCursorRect != null)
        {
            brushSequence.Append(uiCursorRect.DOAnchorPos(cachedEndPos, moveDuration).SetEase(Ease.InOutSine));
        }

        if (dottedLine != null)
        {
            brushSequence.Join(dottedLine.DOSizeDelta(new Vector2(totalDistance, defaultLineHeight), moveDuration).SetEase(Ease.InOutSine));
        }

        // 5. ARRIVE AT COIN & SCRUB (Horizontal brushing motion)
        brushSequence.AppendCallback(() =>
        {
            if (physicalMouseImage != null) physicalMouseImage.sprite = mouseLeftClickSprite;
            if (clickIndicator != null) clickIndicator.SetActive(true);
        });

        if (uiCursorRect != null)
        {
            // Horizontal back-and-forth punch to simulate sweeping dust
            brushSequence.Append(uiCursorRect.DOPunchAnchorPos(ScrubPunchOffset, 0.6f, 6, 0.5f));
        }

        brushSequence.AppendCallback(() =>
        {
            if (physicalMouseImage != null) physicalMouseImage.sprite = mouseDefaultSprite;
            if (clickIndicator != null) clickIndicator.SetActive(false);
        });

        // 6. CLEANUP 
        if (targetCircleDot != null)
        {
            brushSequence.Append(targetCircleDot.DOScale(Vector3.zero, 0.2f));
        }

        brushSequence.AppendInterval(0.5f);
        brushSequence.OnComplete(OnSequenceLoopComplete);
        brushSequence.Play();
    }
}