using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Users;
using UnityEngine.Localization;
using UnityEngine.UI;
using DG.Tweening;

public class InputInstructionUI : MonoBehaviour
{
#if UNITY_EDITOR
    [Header("Editor Preview")]
    [Tooltip("Editor-only: Toggle to preview Gamepad vs Keyboard icons without entering Play Mode.")]
    [SerializeField] private bool editorPreviewController = false;
#endif

    [Header("Data")]
    [SerializeField] protected InputActionReference inputAction;
    [SerializeField] protected LocalizedString localizedInfo;

    [Header("Prefix Settings (Optional Text Before Key Icon)")]
    [Tooltip("Shows the Prefix text object in front of InstructionPlaceholder (e.g., 'Hold', 'Press', 'Tap').")]
    [SerializeField] protected bool showPrefix = false;
    [SerializeField] protected TMP_Text textPrefix;
    [Tooltip("Localized string for Prefix (e.g., 'Hold' or 'Press'). Ignored if Custom Text is enabled or if left empty.")]
    [SerializeField] protected LocalizedString localizedPrefix;

    [Header("Hold Progress Settings")]
    [SerializeField] protected bool isHolding = false;
    [Tooltip("Parent object of the hold bar (outline + fill). Automatically shown/hidden based on 'isHolding'.")]
    [SerializeField] protected GameObject holdProgressContainer;
    [Tooltip("UI Image set to 'Filled -> Horizontal -> Left'.")]
    [SerializeField] protected Image holdFillImage;
    [Tooltip("If true, automatically tracks the bound InputAction for hold/press completion. Turn off for passive control hints or external progress.")]
    [SerializeField] protected bool listenToInputAction = true;
    [SerializeField] protected float holdDuration = 1.2f;
    [Tooltip("How fast the bar drains per second if released early (in normalized 0-1 units/sec). Set 0 for instant reset.")]
    [SerializeField] protected float holdDecayRate = 3f;
    [Tooltip("Legacy fallback: prepends '(Hold) ' to TextDescription when isHolding is true.")]
    [SerializeField] protected bool showHoldPrefixInText = false;
    [SerializeField] protected bool ignoreTimeScale = true;

    [Header("Auto-Hide On Idle (Credits / Cutscenes)")]
    [Tooltip("If enabled, hides via CanvasGroup when idle and fades in when any key, button, mouse, or touch input is detected.")]
    [SerializeField] protected bool hideUntilAnyInput = false;
    [SerializeField] protected CanvasGroup canvasGroup;
    [Tooltip("If true, starts completely hidden (alpha 0) on OnEnable. If false, starts visible and fades out after idleHideDelay.")]
    [SerializeField] protected bool startHiddenOnEnable = true;
    [Tooltip("Seconds without any input before fading back out.")]
    [SerializeField] protected float idleHideDelay = 3f;
    [SerializeField] protected float fadeDuration = 0.25f;
    [Tooltip("Minimum mouse delta (in pixels) required to count as activity so tiny desk vibrations don't wake the prompt.")]
    [SerializeField] protected float mouseWakeThreshold = 4f;
    [Tooltip("For non-hold prompts: if hidden, the very first key press only wakes up the UI instead of immediately triggering the action.")]
    [SerializeField] protected bool requireVisibleToTriggerTap = true;

    [Header("Platform Typography")]
    [SerializeField] private TypographyStyle textStyle = TypographyStyle.PrimaryButton;
    [Tooltip("If true, applies the same TypographyStyle font size to Prefix as TextDescription.")]
    [SerializeField] private bool applyTypographyToPrefix = true;

    [Header("Theme / Style Settings")]
    [Tooltip("If enabled, uses the alternate visual dark mode/light mode style (index 1).")]
    [SerializeField] protected bool useAlternateStyle = false;
    [SerializeField] protected bool applyAlternateStyleOnStart = true;
    [SerializeField] protected float themeTransitionDuration = 0.2f;
    [Tooltip("Automatically discovers all child IThemeStyleable components (Color, Font, Sprite, Outline changers) without manual wiring.")]
    [SerializeField] protected bool autoDiscoverChildThemeChangers = false;
    [SerializeField] protected TextColorChanger textPrefixColorChanger;
    [SerializeField] protected TextFontChanger textPrefixFontChanger;
    [SerializeField] protected TextColorChanger textDescriptionColorChanger;
    [SerializeField] protected TextFontChanger textDescriptionFontChanger;
    [SerializeField] protected SpriteColorChanger spriteInstructionBgColorChanger;
    [SerializeField] protected TextColorChanger textInstructionColorChanger;
    [SerializeField] protected TextFontChanger textInstructionFontChanger;
    [SerializeField] protected SpriteColorChanger holdOutlineColorChanger;
    [SerializeField] protected SpriteColorChanger holdFillColorChanger;
    [Tooltip("Optional extra IThemeStyleable components for custom theme extensions (Open/Closed Principle).")]
    [SerializeField] protected MonoBehaviour[] extraThemeChangers;

    [Header("Display Rules")]
    [Tooltip("Check this to manually type the text in the Inspector. The script will stop trying to auto-update it with Localized Strings.")]
    [SerializeField] protected bool customText;
    [Tooltip("Hides this entire UI prompt if the player is using a Keyboard & Mouse.")]
    [SerializeField] protected bool hideEverythingIfNotController;
    [Tooltip("Hides this entire UI prompt if the player is using a Gamepad/Controller.")]
    [SerializeField] protected bool hideEverythingIfController;
    [Tooltip("Hides the button graphic/icon on Mobile devices, leaving ONLY the text description visible.")]
    [SerializeField] protected bool hideInputIconOnMobile;
    [Tooltip("Hides the background panel and text description, displaying ONLY the raw button icon.")]
    [SerializeField] protected bool iconOnly;

    [Header("Component")]
    [SerializeField] protected TMP_Text textInput;
    [SerializeField] protected Image imageInput;
    [SerializeField] protected TMP_Text textInfo;
    [SerializeField] protected GamePadIconManager gamePadIconManager;
    [SerializeField] protected BetterContentSizeFitter contentSizeFitter;
    [SerializeField] protected HorizontalLayoutGroup horizontalLayoutGroup;

    public Action OnTriggered;
    public Action<float> OnHoldProgress;

    protected PlayerInput playerInput;
    protected bool usingController;
    protected Action<bool> onUsingController;

    // Hold state flags
    protected bool isActionHeld;
    protected bool isExternalHoldActive;

    // Single-Responsibility Collaborators
    private readonly HoldInteractionController _holdController = new HoldInteractionController();
    private readonly IdleCanvasFadeController _idleFadeController = new IdleCanvasFadeController();
    private readonly List<IThemeStyleable> _themeTargets = new List<IThemeStyleable>(10);
    private bool _themeTargetsCached;

    // Cached references & dirty-tracking
    private string _currentTranslatedInfo = "";
    private string _currentTranslatedPrefix = "";
    private string _lastAppliedInfoText;
    private string _lastAppliedPrefixText;
    private Image _cachedBgImage;
    private Image _cachedLayoutBgImage;
    private RectOffset _cachedDefaultPadding;

    // Lazy-initialized at method call time (safe from Unity MonoBehaviour constructor rules)
    private RectOffset _zeroPadding;
    private RectOffset ZeroPadding => _zeroPadding ??= new RectOffset(0, 0, 0, 0);

    public bool ShowPrefix => showPrefix;
    public bool IsHolding => isHolding;
    public bool UsingController => usingController;
    public bool UseAlternateStyle => useAlternateStyle;
    public float CurrentHoldProgress => _holdController.Progress;
    public bool IsCurrentlyHoldingInput => isActionHeld || isExternalHoldActive;
    public bool IsPromptAwake => !hideUntilAnyInput || _idleFadeController.IsAwake;

    protected virtual void Awake()
    {
        CacheComponents();
        playerInput = UIPlatformUtility.ResolvePrimaryPlayerInput(playerInput);

        InputUser.onChange += HandleOnInputChanged;

        ApplyTypographyStyles();
        SetupUI();
        ResetHoldState();

        if (applyAlternateStyleOnStart)
        {
            ApplyThemeStyle(instant: true);
        }
    }

    private void CacheComponents()
    {
        if (_cachedBgImage == null) TryGetComponent(out _cachedBgImage);
        if (canvasGroup == null) TryGetComponent(out canvasGroup);

        if (horizontalLayoutGroup != null)
        {
            if (_cachedLayoutBgImage == null)
            {
                horizontalLayoutGroup.TryGetComponent(out _cachedLayoutBgImage);
            }
            if (_cachedDefaultPadding == null)
            {
                RectOffset p = horizontalLayoutGroup.padding;
                _cachedDefaultPadding = new RectOffset(p.left, p.right, p.top, p.bottom);
            }
        }
    }

    private void ApplyTypographyStyles()
    {
        UIPlatformUtility.ApplyTypography(textInfo, textStyle);
        if (applyTypographyToPrefix && textPrefix != null)
        {
            UIPlatformUtility.ApplyTypography(textPrefix, textStyle);
        }
    }

    protected virtual void OnEnable()
    {
        if (localizedInfo != null && !localizedInfo.IsEmpty)
        {
            localizedInfo.StringChanged += OnLocalizedStringChanged;
            localizedInfo.RefreshString();
        }

        if (localizedPrefix != null && !localizedPrefix.IsEmpty)
        {
            localizedPrefix.StringChanged += OnLocalizedPrefixChanged;
            localizedPrefix.RefreshString();
        }

        ResetHoldState();
        InitializeAutoHideState();
        RefreshPrefixVisibility();
        RefreshHoldBarVisibility();
        RefreshLayout();
    }

    protected virtual void OnDisable()
    {
        if (localizedInfo != null)
        {
            localizedInfo.StringChanged -= OnLocalizedStringChanged;
        }

        if (localizedPrefix != null)
        {
            localizedPrefix.StringChanged -= OnLocalizedPrefixChanged;
        }

        if (canvasGroup != null) canvasGroup.DOKill();
        ResetHoldState();
    }

    protected virtual void OnDestroy()
    {
        InputUser.onChange -= HandleOnInputChanged;
        if (canvasGroup != null) canvasGroup.DOKill();
    }

    protected virtual void Update()
    {
        if (!Application.isPlaying) return;

        // Fast early-out for purely static display badges & passive control hints
        if (!hideUntilAnyInput && !listenToInputAction && !isHolding && _holdController.Progress <= 0f)
        {
            return;
        }

        float dt = ignoreTimeScale ? Time.unscaledDeltaTime : Time.deltaTime;
        bool wasAwakeBeforeFrame = IsPromptAwake;

        if (hideUntilAnyInput)
        {
            bool keepAwake = IsCurrentlyHoldingInput || _holdController.Progress > 0f;
            _idleFadeController.Tick(
                hideUntilAnyInput,
                canvasGroup,
                keepAwake,
                mouseWakeThreshold,
                idleHideDelay,
                fadeDuration,
                dt,
                ignoreTimeScale);
        }

        UpdateInputActionState(wasAwakeBeforeFrame);

        if (isHolding)
        {
            bool activelyHolding = CanProcessInput() && !IsCompletelyHiddenByRules() && IsCurrentlyHoldingInput;
            bool allowDecay = listenToInputAction || isExternalHoldActive || holdDecayRate > 0f;

            if (_holdController.Tick(activelyHolding, allowDecay, holdDuration, holdDecayRate, dt, holdFillImage, OnHoldProgress))
            {
                HandleActionTriggered();
            }
        }
    }

    protected virtual void OnLocalizedStringChanged(string value)
    {
        if (_currentTranslatedInfo == value) return;
        _currentTranslatedInfo = value;
        UpdateTextDisplay();
    }

    protected virtual void OnLocalizedPrefixChanged(string value)
    {
        if (_currentTranslatedPrefix == value) return;
        _currentTranslatedPrefix = value;
        UpdatePrefixTextDisplay();
    }

    protected virtual void HandleOnInputChanged(InputUser user, InputUserChange change, InputDevice device)
    {
        if (change == InputUserChange.ControlsChanged ||
            change == InputUserChange.ControlSchemeChanged ||
            change == InputUserChange.DevicePaired ||
            change == InputUserChange.DeviceUnpaired)
        {
            SetupUI();
        }
    }

#if UNITY_EDITOR
    protected virtual void OnValidate()
    {
        _themeTargetsCached = false;
        if (Application.isPlaying) return;

        UnityEditor.EditorApplication.delayCall += () =>
        {
            if (this == null) return;
            CacheComponents();
            ApplyTypographyStyles();
            SetupUI();
            ApplyThemeStyle(instant: true);

            if (canvasGroup != null && !Application.isPlaying)
            {
                canvasGroup.alpha = 1f;
            }
        };
    }
#endif

    #region Auto-Hide On Idle API
    private void InitializeAutoHideState()
    {
        _idleFadeController.Initialize(hideUntilAnyInput, canvasGroup, startHiddenOnEnable, idleHideDelay, ignoreTimeScale);
    }

    public void SetHideUntilAnyInput(bool enabled, bool startHidden = true)
    {
        hideUntilAnyInput = enabled;
        startHiddenOnEnable = startHidden;
        InitializeAutoHideState();
    }

    public void WakeUpPrompt()
    {
        _idleFadeController.WakeUp(hideUntilAnyInput, canvasGroup, idleHideDelay, fadeDuration, ignoreTimeScale);
    }
    #endregion

    #region Theme / Style Logic (Open/Closed via IThemeStyleable)
    public virtual void SetAlternateStyle(bool isAlternate, bool instant = false)
    {
        useAlternateStyle = isAlternate;
        ApplyThemeStyle(instant);
    }

    public void InvalidateThemeCache()
    {
        _themeTargetsCached = false;
    }

    private void RebuildThemeTargetsIfNeeded()
    {
        if (_themeTargetsCached && Application.isPlaying) return;

        _themeTargets.Clear();

        AddUniqueThemeTarget(textPrefixColorChanger);
        AddUniqueThemeTarget(textPrefixFontChanger);
        AddUniqueThemeTarget(textDescriptionColorChanger);
        AddUniqueThemeTarget(textDescriptionFontChanger);
        AddUniqueThemeTarget(spriteInstructionBgColorChanger);
        AddUniqueThemeTarget(textInstructionColorChanger);
        AddUniqueThemeTarget(textInstructionFontChanger);
        AddUniqueThemeTarget(holdOutlineColorChanger);
        AddUniqueThemeTarget(holdFillColorChanger);

        if (extraThemeChangers != null)
        {
            for (int i = 0; i < extraThemeChangers.Length; i++)
            {
                if (extraThemeChangers[i] is IThemeStyleable styleable)
                {
                    AddUniqueThemeTarget(styleable);
                }
            }
        }

        if (autoDiscoverChildThemeChangers)
        {
            IThemeStyleable[] discovered = GetComponentsInChildren<IThemeStyleable>(true);
            for (int i = 0; i < discovered.Length; i++)
            {
                AddUniqueThemeTarget(discovered[i]);
            }
        }

        _themeTargetsCached = true;
    }

    private void AddUniqueThemeTarget(IThemeStyleable target)
    {
        if (target != null && !_themeTargets.Contains(target))
        {
            _themeTargets.Add(target);
        }
    }

    protected virtual void ApplyThemeStyle(bool instant)
    {
        RebuildThemeTargetsIfNeeded();

        int stateIndex = useAlternateStyle ? 1 : 0;
        float duration = (!Application.isPlaying || instant) ? 0f : themeTransitionDuration;

        for (int i = 0; i < _themeTargets.Count; i++)
        {
            _themeTargets[i].ApplyTheme(stateIndex, duration);
        }
    }
    #endregion

    #region Prefix Logic
    public virtual void SetShowPrefix(bool visible)
    {
        if (showPrefix == visible) return;
        showPrefix = visible;
        RefreshPrefixVisibility();
        RefreshLayout();
    }

    public virtual void ForceSetLocalizedPrefix(bool visible, LocalizedString newLocalizedPrefix)
    {
        showPrefix = visible;

        if (localizedPrefix != null) localizedPrefix.StringChanged -= OnLocalizedPrefixChanged;

        localizedPrefix = newLocalizedPrefix;
        _lastAppliedPrefixText = null;

        if (localizedPrefix != null && !localizedPrefix.IsEmpty)
        {
            localizedPrefix.StringChanged += OnLocalizedPrefixChanged;
            localizedPrefix.RefreshString();
        }

        RefreshPrefixVisibility();
        RefreshLayout();
    }

    protected void RefreshPrefixVisibility()
    {
        if (textPrefix == null) return;

        bool mobileHidesKeyPrompt = hideInputIconOnMobile && UIPlatformUtility.IsMobilePlatform();
        bool shouldShow = showPrefix &&
                          !iconOnly &&
                          !IsCompletelyHiddenByRules() &&
                          !mobileHidesKeyPrompt;

        SetActiveIfDifferent(textPrefix.gameObject, shouldShow);

        if (shouldShow)
        {
            UpdatePrefixTextDisplay(triggerLayoutRefresh: false);
        }
    }

    private void UpdatePrefixTextDisplay(bool triggerLayoutRefresh = true)
    {
        if (textPrefix == null) return;

        if (!customText && localizedPrefix != null && !localizedPrefix.IsEmpty)
        {
            if (Application.isPlaying)
            {
                string resolved = !string.IsNullOrEmpty(_currentTranslatedPrefix)
                    ? _currentTranslatedPrefix
                    : LocalizationFallbackHelper.GetText(localizedPrefix, textPrefix.text);

                if (_lastAppliedPrefixText != resolved)
                {
                    _lastAppliedPrefixText = resolved;
                    textPrefix.text = resolved;
                    textPrefix.ForceMeshUpdate();
                }
            }
#if UNITY_EDITOR
            else
            {
                string preview = ResolveEditorPreviewText(localizedPrefix);
                if (!string.IsNullOrEmpty(preview) && textPrefix.text != preview)
                {
                    textPrefix.text = preview;
                    UnityEditor.EditorUtility.SetDirty(textPrefix);
                }
                textPrefix.ForceMeshUpdate();
            }
#endif
        }

        if (triggerLayoutRefresh)
        {
            RefreshLayout();
        }
    }
    #endregion

    #region Hold & InputAction Logic
    protected virtual bool CanProcessInput() => true;

    protected void SetExternalHoldInput(bool holding)
    {
        if (isExternalHoldActive == holding) return;

        isExternalHoldActive = holding;
        if (holding || !isActionHeld)
        {
            _holdController.ReleaseLatch();
        }
        OnHoldInputStateChanged();
    }

    public void SetExternalHold(bool holding)
    {
        SetExternalHoldInput(holding);
    }

    private void UpdateInputActionState(bool wasAwakeBeforeFrame)
    {
        if (!listenToInputAction || !CanProcessInput() || inputAction == null || inputAction.action == null || IsCompletelyHiddenByRules())
        {
            if (isActionHeld)
            {
                isActionHeld = false;
                OnHoldInputStateChanged();
            }
            return;
        }

        InputAction action = inputAction.action;

        if (!isHolding)
        {
            if (action.WasPressedThisFrame())
            {
                if (hideUntilAnyInput && requireVisibleToTriggerTap && !wasAwakeBeforeFrame)
                {
                    WakeUpPrompt();
                    return;
                }
                HandleActionTriggered();
            }
            return;
        }

        bool currentlyPressed = action.IsPressed();
        if (currentlyPressed != isActionHeld)
        {
            isActionHeld = currentlyPressed;
            if (!isActionHeld && !isExternalHoldActive)
            {
                _holdController.ReleaseLatch();
            }
            OnHoldInputStateChanged();
        }
    }

    public void SetExternalHoldProgress(float normalizedProgress)
    {
        _holdController.SetExternalProgress(normalizedProgress, holdFillImage, OnHoldProgress);
        if (_holdController.Progress > 0f)
        {
            WakeUpPrompt();
        }
    }

    public virtual void ResetHoldState()
    {
        isActionHeld = false;
        isExternalHoldActive = false;
        _holdController.Reset(holdFillImage, OnHoldProgress);
    }

    protected virtual void OnHoldInputStateChanged() { }

    protected virtual void HandleActionTriggered()
    {
        OnTriggered?.Invoke();
    }

    protected void RefreshHoldBarVisibility()
    {
        if (holdProgressContainer != null)
        {
            bool shouldShowHoldBar = isHolding && !IsCompletelyHiddenByRules();
            SetActiveIfDifferent(holdProgressContainer, shouldShowHoldBar);
        }
    }
    #endregion

    #region Public Configuration Setters
    public virtual void RegisterCallback(Action<bool> onUsingController)
    {
        this.onUsingController = onUsingController;
    }

    public virtual void ForceSetInputAction(InputActionReference action)
    {
        if (inputAction == action) return;
        inputAction = action;
        ResetHoldState();
        SetupUI();
    }

    public virtual void SetIsHolding(bool holding)
    {
        if (isHolding == holding) return;
        isHolding = holding;
        ResetHoldState();
        _lastAppliedInfoText = null;
        SetupUI();
    }

    public virtual void ForceSetLocalizedText(bool isHolding, LocalizedString newLocalizedInfo)
    {
        this.isHolding = isHolding;

        if (localizedInfo != null) localizedInfo.StringChanged -= OnLocalizedStringChanged;

        localizedInfo = newLocalizedInfo;
        _lastAppliedInfoText = null;

        if (localizedInfo != null && !localizedInfo.IsEmpty)
        {
            localizedInfo.StringChanged += OnLocalizedStringChanged;
            localizedInfo.RefreshString();
        }

        ResetHoldState();
        SetupUI();
    }

    public virtual void SetHideEverythingIfNotController(bool isHidden)
    {
        if (hideEverythingIfNotController == isHidden) return;
        hideEverythingIfNotController = isHidden;
        SetupUI();
    }

    public virtual void SetHideEverythingIfController(bool isHidden)
    {
        if (hideEverythingIfController == isHidden) return;
        hideEverythingIfController = isHidden;
        SetupUI();
    }

    public virtual void SetHideInputIconOnMobile(bool isHidden)
    {
        if (hideInputIconOnMobile == isHidden) return;
        hideInputIconOnMobile = isHidden;
        SetupUI();
    }
    #endregion

    #region Visual & Layout Setup
    protected bool IsCompletelyHiddenByRules()
    {
        return (usingController && hideEverythingIfController) ||
               (!usingController && hideEverythingIfNotController);
    }

    public virtual void SetupUI()
    {
        if (inputAction == null || inputAction.action == null)
        {
            UpdateTextDisplay(triggerLayoutRefresh: false);
            RefreshPrefixVisibility();
            RefreshHoldBarVisibility();
            RefreshLayout();
            return;
        }

        CacheComponents();
        UpdateControllerStatus();

        if (IsCompletelyHiddenByRules())
        {
            if (_cachedBgImage != null) _cachedBgImage.enabled = false;
            SetActiveIfDifferent(horizontalLayoutGroup != null ? horizontalLayoutGroup.gameObject : null, false);
            SetActiveIfDifferent(textInfo != null ? textInfo.gameObject : null, false);
            RefreshPrefixVisibility();
            RefreshHoldBarVisibility();
            return;
        }

        if (_cachedBgImage != null) _cachedBgImage.enabled = !iconOnly;
        SetActiveIfDifferent(textInfo != null ? textInfo.gameObject : null, !iconOnly);
        SetActiveIfDifferent(horizontalLayoutGroup != null ? horizontalLayoutGroup.gameObject : null, true);

        if (imageInput != null && imageInput.transform.parent != null)
        {
            SetActiveIfDifferent(imageInput.transform.parent.gameObject, true);
        }

        UpdateTextDisplay(triggerLayoutRefresh: false);

        if (hideInputIconOnMobile && UIPlatformUtility.IsMobilePlatform())
        {
            SetActiveIfDifferent(horizontalLayoutGroup != null ? horizontalLayoutGroup.gameObject : null, true);
            SetActiveIfDifferent(textInfo != null ? textInfo.gameObject : null, !iconOnly);

            if (imageInput != null)
            {
                SetActiveIfDifferent(imageInput.gameObject, false);
                if (imageInput.transform.parent != null)
                {
                    SetActiveIfDifferent(imageInput.transform.parent.gameObject, false);
                }
            }
            SetActiveIfDifferent(textInput != null ? textInput.gameObject : null, false);
        }
        else
        {
            UpdateInputIconAndBindingText();
        }

        RefreshPrefixVisibility();
        RefreshHoldBarVisibility();
        UpdateDoubleIcons();
        RefreshLayout();
    }

    private void UpdateControllerStatus()
    {
#if UNITY_EDITOR
        if (!Application.isPlaying)
        {
            usingController = editorPreviewController;
            return;
        }
#endif

        playerInput = UIPlatformUtility.ResolvePrimaryPlayerInput(playerInput);
        if (playerInput == null) return;

        usingController = UIPlatformUtility.IsUsingController(playerInput);
        onUsingController?.Invoke(usingController);
    }

    private void UpdateInputIconAndBindingText()
    {
        InputAction action = inputAction.action;
        int bindingIndex = InputBindingResolver.FindBestBindingIndex(action, playerInput, usingController);

        if (bindingIndex < 0 || bindingIndex >= action.bindings.Count)
            return;

        string displayString = action.GetBindingDisplayString(bindingIndex, out string device, out string key);
        Sprite icon = InputBindingResolver.ResolveIcon(gamePadIconManager, key, device);
        bool hasIcon = icon != null;

        if (usingController)
        {
            SetActiveIfDifferent(horizontalLayoutGroup != null ? horizontalLayoutGroup.gameObject : null, hasIcon);
            if (imageInput != null)
            {
                SetActiveIfDifferent(imageInput.gameObject, hasIcon);
                if (imageInput.sprite != icon) imageInput.sprite = icon;
            }
            SetActiveIfDifferent(textInput != null ? textInput.gameObject : null, false);
        }
        else
        {
            if (imageInput != null)
            {
                SetActiveIfDifferent(imageInput.gameObject, hasIcon);
                if (imageInput.sprite != icon) imageInput.sprite = icon;
            }

            if (textInput != null)
            {
                bool showText = !hasIcon;
                SetActiveIfDifferent(textInput.gameObject, showText);

                if (showText)
                {
                    string formatted = InputBindingResolver.FormatKeyboardDisplayString(displayString);
                    if (textInput.text != formatted)
                    {
                        textInput.text = formatted;
                    }
                }
            }

            if (horizontalLayoutGroup != null)
            {
                if (_cachedLayoutBgImage != null) _cachedLayoutBgImage.enabled = !hasIcon;
                if (_cachedDefaultPadding != null)
                {
                    horizontalLayoutGroup.padding = !hasIcon ? _cachedDefaultPadding : ZeroPadding;
                }
            }
        }
    }

    private void UpdateTextDisplay(bool triggerLayoutRefresh = true)
    {
        if (!customText && textInfo != null)
        {
            if (Application.isPlaying)
            {
                // Don't overwrite existing Inspector text with "" during Awake() before StringChanged fires
                if (!string.IsNullOrEmpty(_currentTranslatedInfo) || localizedInfo == null || localizedInfo.IsEmpty)
                {
                    bool prependHold = isHolding && showHoldPrefixInText;
                    string targetText = prependHold ? $"(Hold) {_currentTranslatedInfo}" : _currentTranslatedInfo;

                    if (_lastAppliedInfoText != targetText)
                    {
                        _lastAppliedInfoText = targetText;
                        textInfo.text = targetText;
                        textInfo.ForceMeshUpdate();
                    }
                }
            }
#if UNITY_EDITOR
            else
            {
                string preview = ResolveEditorPreviewText(localizedInfo);
                if (!string.IsNullOrEmpty(preview))
                {
                    bool prependHold = isHolding && showHoldPrefixInText;
                    string targetPreview = prependHold ? $"(Hold) {preview}" : preview;
                    if (textInfo.text != targetPreview)
                    {
                        textInfo.text = targetPreview;
                        UnityEditor.EditorUtility.SetDirty(textInfo);
                    }
                }
                textInfo.ForceMeshUpdate();
            }
#endif
        }

        if (triggerLayoutRefresh)
        {
            RefreshLayout();
        }
    }

    private void RefreshLayout()
    {
        if (contentSizeFitter != null && gameObject.activeInHierarchy)
        {
            contentSizeFitter.RefreshContent();
        }
    }

    private static void SetActiveIfDifferent(GameObject target, bool active)
    {
        if (target != null && target.activeSelf != active)
        {
            target.SetActive(active);
        }
    }

    public virtual void UpdateDoubleIcons()
    {
    }
    #endregion

    #if UNITY_EDITOR
    private static string ResolveEditorPreviewText(LocalizedString locString)
    {
        if (locString == null || locString.IsEmpty) return null;

        var collection = UnityEditor.Localization.LocalizationEditorSettings.GetStringTableCollection(locString.TableReference);
        if (collection == null) return null;

        UnityEngine.Localization.Tables.StringTable table = null;
        foreach (var t in collection.StringTables)
        {
            if (t == null) continue;
            table = t;
            if (t.LocaleIdentifier.Code.StartsWith("en", StringComparison.OrdinalIgnoreCase))
                break;
        }

        if (table == null) return null;

        var entry = locString.TableEntryReference.ReferenceType == UnityEngine.Localization.Tables.TableEntryReference.Type.Id
            ? table.GetEntry(locString.TableEntryReference.KeyId)
            : table.GetEntry(locString.TableEntryReference.Key);

        return entry?.LocalizedValue;
    }
#endif
}
