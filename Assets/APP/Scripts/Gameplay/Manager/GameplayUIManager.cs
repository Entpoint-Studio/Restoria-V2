using System;
using System.Collections.Generic;
using UnityEngine;
using VContainer;
using Modules;
using System.Collections;
using UnityEngine.InputSystem;
using DG.Tweening;

public class GameplayUIManager : MonoBehaviour
{
    [SerializeField] private Canvas clipboardCanvas;
    [SerializeField] private GameObject toDoListObject;
    [SerializeField] private CanvasGroup toDoListCanvasGroup;
    [SerializeField] private List<ProgressBarUI> progressBars;

    [Header("Cameras")]
    [SerializeField] private Camera endCamera;

    [Header("Controllers")]
    [SerializeField] private MainUIController mainUIController;
    [SerializeField] private EndgameUIController endgameController;
    [SerializeField] private PauseController pauseController;
    [SerializeField] private SettingsController settingsController;
    [SerializeField] private PopUpConfirmationController quitConfirmationController;
    [SerializeField] private ToolUIController toolUIController;

    [Header("Tutorial Canvas Configuration")]
    [SerializeField] private GameObject tutorialDesktopRoot;
    [SerializeField] private GameObject tutorialMobileRoot;

    [Header("Settings")]
    [SerializeField] private float delayUntilAutoWrappedUp = 1.5f;
    [SerializeField] private float wrapUpThreshold = 95f;
    private bool isHintShown = false;

    private CleaningService cleaningService;
    private FragmentService fragmentService;
    private InputSystemService input;
    private TutorialService tutorialService;
    private GameplayManager gameplayManager;

    private bool canWrapUp;
    private bool isAutoWrapUpTriggered = false;
    private bool isGamePaused = false;

    public static event Action OnGameWrapped;
    public static event Action<bool> OnGameFinished;
    public static event Action<float> OnOverallProgressUpdated;

    [Inject]
    public void Construct(
        CleaningService cleaningService,
        FragmentService fragmentService,
        InputSystemService input,
        TutorialService tutorialService,
        IObjectResolver container,
        GameplayManager gameplayManager)
    {
        this.cleaningService = cleaningService;
        this.fragmentService = fragmentService;
        this.input = input;
        this.tutorialService = tutorialService;
        this.gameplayManager = gameplayManager;

        fragmentService.OnProgressUpdate += HandleProgressUpdate;
        cleaningService.OnHardCleaningUpdate += HandleHardCleaningUpdate;
        cleaningService.OnHardCleaningTutorialFinished += HandleHardCleaningTutorialFinished;
        cleaningService.OnSurfaceCleaningUpdate += HandleSurfaceCleaningUpdate;
        tutorialService.OnTutorialStateChanged += UpdateUIVisibility;

        this.input.OnPlayerKeycodeEscapePerformed += OnPlayerKeycodeEscapePerformed;
        this.input.OnUIKeycodeEscapePerformed += OnUIKeycodeEscapePerformed;

        container.Inject(settingsController);
        container.Inject(endgameController);
        container.Inject(mainUIController);
    }

    private void Awake()
    {
        if (toDoListCanvasGroup != null) toDoListCanvasGroup.alpha = 0f;
        if (toDoListObject != null)
        {
            toDoListObject.SetActive(false);
        }

        mainUIController.OnWrapUp += OnWrapUp;
        mainUIController.OnPauseRequest += PauseGame;
        endgameController.OnFinishedGame += OnFinishedGame;

        pauseController.OnResume += OnResume;
        pauseController.OnOpenSettings += OnOpenSettings;
        pauseController.OnBackToMenu += OnBackToMenu;

        quitConfirmationController.OnConfirm += OnConfirmQuit;
        quitConfirmationController.OnCancel += OnCancelQuit;

        settingsController.OnSettingsClosed += OnSettingsClosed;

        mainUIController.SetActive(true);
    }

    private IEnumerator Start()
    {
        mainUIController.ShowButtonWrap(false);
        endCamera.enabled = false;

        SetupClueThresholdIcons();

        bool isMobile = Application.isMobilePlatform;
#if UNITY_EDITOR && (UNITY_IOS || UNITY_ANDROID)
        isMobile = true;
#endif
        if (tutorialDesktopRoot != null) tutorialDesktopRoot.SetActive(!isMobile);
        if (tutorialMobileRoot != null) tutorialMobileRoot.SetActive(isMobile);

        yield return new WaitForSeconds(1f);

        if (gameplayManager.isTutorialAvailable)
        {
            //TUTORIAL [DRAG]
            tutorialService.StartTutorial(0, 0);
        }
        else
        {
            if (toDoListObject != null)
            {
                toDoListObject.SetActive(true);

                if (toDoListCanvasGroup != null)
                {
                    toDoListCanvasGroup.alpha = 0f;
                    toDoListCanvasGroup.DOFade(1f, 1f).SetEase(Ease.OutQuad);
                }
            }
        }

        toolUIController.SetActive(true);

        HandleAssembleAvailability();
    }

    private void OnDestroy()
    {
        fragmentService.OnProgressUpdate -= HandleProgressUpdate;

        input.OnPlayerKeycodeEscapePerformed -= OnPlayerKeycodeEscapePerformed;
        input.OnUIKeycodeEscapePerformed -= OnUIKeycodeEscapePerformed;

        mainUIController.OnWrapUp -= OnWrapUp;
        mainUIController.OnPauseRequest -= PauseGame;
        endgameController.OnFinishedGame -= OnFinishedGame;

        pauseController.OnResume -= OnResume;
        pauseController.OnOpenSettings -= OnOpenSettings;
        pauseController.OnBackToMenu -= OnBackToMenu;

        quitConfirmationController.OnConfirm -= OnConfirmQuit;
        quitConfirmationController.OnCancel -= OnCancelQuit;

        settingsController.OnSettingsClosed -= OnSettingsClosed;

        fragmentService.OnProgressUpdate -= HandleProgressUpdate;
        cleaningService.OnHardCleaningUpdate -= HandleHardCleaningUpdate;
        cleaningService.OnHardCleaningTutorialFinished -= HandleHardCleaningTutorialFinished;
        cleaningService.OnSurfaceCleaningUpdate -= HandleSurfaceCleaningUpdate;
        tutorialService.OnTutorialStateChanged -= UpdateUIVisibility;
    }

    private void Update()
    {
        if (Debug.isDebugBuild)
        {
            // [DEBUG CHEAT] Press F1 to instantly show the Wrap Up button
            if (Keyboard.current != null && Keyboard.current.f1Key.wasPressedThisFrame)
            {
                // AppLogger.Log("[Cheat] F1 Pressed! Forcing Wrap Up button to appear.");

                // Bypass the normal progress checks
                canWrapUp = true;
                isAutoWrapUpTriggered = false; // Ensure auto-wrap doesn't conflict

                // Force the UI controller to show and enable the button
                if (mainUIController != null)
                {
                    mainUIController.EnableWrapUp(true);
                    mainUIController.ShowButtonWrap(true);
                }
            }
        }
    }

    private void SetupClueThresholdIcons()
    {
        if (gameplayManager == null) return;

        for (int i = 0; i < progressBars.Count; i++)
        {
            ProgressBarUI bar = progressBars[i];
            if (bar.ProgressType == ProgressType.Dust)
            {
                bar.SetClueThresholdPosition(gameplayManager.clueTreshold);
            }
            else
            {
                bar.HideClueThresholdIcon();
            }
        }
    }

    private void UpdateProgress(ProgressType type, float value)
    {
        for (int i = 0; i < progressBars.Count; i++)
        {
            if (progressBars[i].ProgressType == type)
            {
                if (!progressBars[i].gameObject.activeSelf) continue;

                progressBars[i].SetValue(value);
                CheckOverallProgress();
                break;
            }
        }
    }

    private void HandleAssembleAvailability()
    {
        if (fragmentService.GetPieceCount() <= 1)
        {
            for (int i = 0; i < progressBars.Count; i++)
            {
                if (progressBars[i].ProgressType == ProgressType.Assemble)
                {
                    progressBars[i].gameObject.SetActive(false);
                    break;
                }
            }
        }
    }

    private void CheckOverallProgress()
    {
        float total = 0f;
        float minProgress = float.MaxValue;
        int count = 0;
        float surfaceProgress = 0;

        foreach (var progress in progressBars)
        {
            if (!progress.gameObject.activeSelf) continue;
            int value = progress.GetValue();
            if (progress.ProgressType == ProgressType.Dust) surfaceProgress = value;
            if (progress)
            {
                total += value;
                if (value < minProgress) minProgress = value;
            }
            count++;
        }

        if (count == 0) return;

        OnOverallProgressUpdated?.Invoke(surfaceProgress);
        canWrapUp = minProgress >= wrapUpThreshold;
        bool isFullyCompleted = minProgress >= 99f;

        bool shouldShowHintToggle = surfaceProgress >= gameplayManager.clueTreshold;

        if (!isHintShown && shouldShowHintToggle)
        {
            AudioEvents.TriggerPlayCustomSFX(Modules.SoundSystems.AudioKey.SFX_Hint);
            mainUIController.ShowHintInfoTemporarily();
            isHintShown = true;
        }

        if (shouldShowHintToggle)
        {
            //TUTORIAL [HINT]
            // if (gameplayManager.isTutorialAvailable)
            // {
            //     if (tutorialService.CurrentStage == 1 && tutorialService.CurrentModule == 0)
            //         tutorialService.StartTutorial(1, 0);
            // }
            // else
            // {
            if (gameplayManager.CheckTutorialAvailability(1) && tutorialService.CurrentStage < 2)
            {
                tutorialService.LockTutorialState();
            }
            // }
        }

        mainUIController.ShowHintToggle(shouldShowHintToggle);

        bool showButton = canWrapUp && !isFullyCompleted && !isAutoWrapUpTriggered;
        mainUIController.EnableWrapUp(showButton);
        mainUIController.ShowButtonWrap(showButton);

        // 2. TRIGGER TUTORIAL
        if (canWrapUp)
        {
            if (tutorialService.CurrentStage == 1 && tutorialService.CurrentModule == 1)
            {
                tutorialService.StartTutorial(1, 1);
            }
        }

        if (isFullyCompleted && !isAutoWrapUpTriggered)
        {
            isAutoWrapUpTriggered = true;
            mainUIController.ShowButtonWrap(false);

            DG.Tweening.DOVirtual.DelayedCall(delayUntilAutoWrappedUp, () =>
            {
                if (mainUIController != null && mainUIController.IsActive)
                {
                    // AppLogger.Log("Manggil auto onwrap");
                    OnWrapUp();
                }
            });
        }
    }

    private void PauseGame()
    {
        if (!isGamePaused)
        {
            isGamePaused = true;
            Time.timeScale = 0f;

            toolUIController.SetActive(false);
            pauseController.SetActive(true);

            if (input != null)
            {
                input.ChangeInputState(InputStateType.UI);
            }
        }
    }


    private void HandleProgressUpdate(float progress)
    {
        // AppLogger.Log("Assemble should be");
        UpdateProgress(ProgressType.Assemble, progress);
    }

    private void HandleHardCleaningUpdate(float progress)
    {
        UpdateProgress(ProgressType.Mud, progress);

        // Wait until progress > 0 (meaning at least 1 chunk is fully destroyed)
        // Change to "progress >= 1f" if you want them to destroy ALL chunks before the brush tutorial!
        //         if (tutorialService.CurrentStage == 0 && tutorialService.CurrentModule == 3 && progress > 0f)
        //         {
        //             //TUTORIAL [CHISEL]
        //             tutorialService.CompleteAndAdvance(true);
        // #if UNITY_EDITOR || UNITY_IOS || UNITY_ANDROID
        //             tutorialService.TriggerHighlight(false, ToolType.Chisel);
        // #endif
        //             tutorialService.TriggerHighlight(true, ToolType.Brush);
        //         }
    }

    private void HandleHardCleaningTutorialFinished()
    {
        if (tutorialService.CurrentStage == 0 && tutorialService.CurrentModule == 3)
        {
            //TUTORIAL [CHISEL]
            tutorialService.CompleteAndAdvance(true);
#if UNITY_EDITOR || UNITY_IOS || UNITY_ANDROID
            tutorialService.TriggerHighlight(false, ToolType.Chisel);
#endif
            tutorialService.TriggerHighlight(true, ToolType.Brush);
        }
    }

    private void HandleSurfaceCleaningUpdate(float progress)
    {
        UpdateProgress(ProgressType.Dust, progress);
        // Wait until they have scrubbed away at least 5% of the dust
        if (tutorialService.CurrentStage == 0 && tutorialService.CurrentModule == 4 && progress >= 0.15f)
        {
#if UNITY_EDITOR || UNITY_IOS || UNITY_ANDROID
            tutorialService.TriggerHighlight(false, ToolType.Brush);
#endif
            //TUTORIAL [PROGRESS BAR]
            tutorialService.CompleteAndAdvance(true);
        }
    }

    private void OnPlayerKeycodeEscapePerformed()
    {
        PauseGame();
    }

    private void OnUIKeycodeEscapePerformed()
    {
        if (isGamePaused && pauseController.IsActive)
        {
            OnResume();
        }
    }

    private void OnWrapUp()
    {
        if (endgameController.IsActive) return;
        endCamera.enabled = true;

        if (tutorialService.CurrentStage == 1 && tutorialService.CurrentModule == 1)
        {
            tutorialService.CompleteStage();
        }

        if (cleaningService != null)
        {
            cleaningService.ForceCleanAll();
        }

        mainUIController.SetActive(false);
        endgameController.SetActive(true);

        if (input != null)
        {
            input.ChangeInputState(InputStateType.UI);
        }

        toolUIController.SetActive(false);
        OnGameWrapped?.Invoke();
        AudioEvents.TriggerPlayCustomSFX(Modules.SoundSystems.AudioKey.SFX_Finish);
    }

    private void OnFinishedGame()
    {
        OnGameFinished?.Invoke(true);
        tutorialService.CompleteStage();
    }

    private void OnResume()
    {
        isGamePaused = false;
        Time.timeScale = 1f;
        pauseController.SetActive(false);

        // SHOW TOOL UI DI SINI SAJA
        toolUIController.SetActive(true);

        if (endgameController.IsActive)
        {
            if (input != null) input.ChangeInputState(InputStateType.UI);
        }
        else
        {
            if (input != null) input.ChangeInputState(InputStateType.Player);
        }
    }

    private void OnOpenSettings()
    {
        if (settingsController.IsActive)
            return;

        pauseController.SetActive(false);
        settingsController.SetActive(true);
    }

    private void OnBackToMenu()
    {
        if (quitConfirmationController.IsActive)
            return;

        pauseController.SetActive(false);

        quitConfirmationController.SetActive(true);
    }

    private void OnConfirmQuit()
    {
        quitConfirmationController.SetActive(false);

        if (endgameController.IsActive)
        {
            OnFinishedGame();
        }
        else
        {
            OnGameFinished?.Invoke(false);
        }
    }

    private void OnCancelQuit()
    {
        quitConfirmationController.SetActive(false);

        if (isGamePaused)
        {
            pauseController.SetActive(true);
        }
    }

    private void OnSettingsClosed()
    {
        if (isGamePaused)
        {
            pauseController.SetActive(true);
        }
    }

    public void ShowTipPoint(bool isShowing)
    {
        mainUIController.ShowTipPoint(isShowing);
    }

    public void SetTipPointPosition(Vector2 screenPosition)
    {
        if (mainUIController != null)
        {
            mainUIController.SetTipPosition(screenPosition);
        }
    }

    public void OnToDoListHovered()
    {
        if (!gameplayManager.isTutorialAvailable) return;

        // If we are on the To-Do List tutorial (Stage 0, Module 5), finish the stage!
        if (tutorialService.CurrentStage == 0 && tutorialService.CurrentModule == 5)
        {
            tutorialService.CompleteStage();
        }
    }

    private void UpdateUIVisibility(int stage, int module)
    {
        if (!gameplayManager.isTutorialAvailable) return;
        // 1. VISIBILITY: Hidden before Module 5. Visible during and after Module 5.
        bool shouldBeVisible = stage > 0 || (stage == 0 && module >= 5);


        if (toDoListObject != null)
        {
            if (shouldBeVisible && !toDoListObject.activeSelf)
            {
                toDoListObject.SetActive(true);
                toDoListCanvasGroup?.DOFade(1f, 0.5f).SetEase(Ease.OutQuad); // Smooth fade in
            }
            else if (!shouldBeVisible && toDoListObject.activeSelf)
            {
                toDoListObject.SetActive(false);
            }
        }

        // 2. LAYERING: On top ONLY during its specific tutorial (Stage 0, Module 5). Behind otherwise.
        if (clipboardCanvas != null)
        {
            if (stage == 0 && module == 5)
            {
                // It is the To-Do list's turn! Pop it OVER the dark mask (Order 10)
                clipboardCanvas.sortingOrder = 11;
            }
            else
            {
                // It is another tutorial's turn. Push it BEHIND the dark mask.
                clipboardCanvas.sortingOrder = 5;
            }
        }
    }
}