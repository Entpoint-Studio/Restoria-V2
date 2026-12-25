using DG.Tweening;
using MoreMountains.Feedbacks;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Localization;
using VContainer;
using Modules.SavingSystems;

public class ArtefactDetailController : MonoBehaviour
{
    [Header("Main References")]
    [SerializeField] private GameObject root;
    [SerializeField] private CanvasGroup canvasGroupRoot;
    [SerializeField] private ButtonInputInstructionUI buttonBack;

    [Header("Sub-Controllers")]
    [SerializeField] private JournalController journalController;

    [Header("Text Wall (Post-Restoration)")]
    [SerializeField] private CanvasGroup wallTextGroup;
    [SerializeField] private TMP_Text wallTitleText;
    [SerializeField] private TMP_Text wallDescText;
    [SerializeField] private RectTransform sectionContainer;
    [SerializeField] private ScrollRect wallScrollRect;
    [SerializeField] private ArtefactInfoSectionItem infoSectionPrefab;
    [SerializeField] private Button buttonReplay;
    [SerializeField] private Button buttonContinueStory;

    [Header("Text Instructions")]
    [SerializeField] private TMP_Text instructionText;
    [SerializeField] private LocalizedString localizedInstructOpenBox;
    [SerializeField] private LocalizedString localizedInstructPeelNote;

    [Header("Fallback Instructions (Used if Localization is Empty)")]
    [SerializeField] private string fallbackInstructOpenBox = "Click the journal to open";
    [SerializeField] private string fallbackInstructPeelNote = "Peel the sticky notes";

    [Header("Feedbacks")]
    [SerializeField] private MMF_Player wallTextRevealFeedback;

    [Header("Animation Timings")]
    [SerializeField] private float backButtonUnlockDelay = 1.5f;
    [SerializeField] private float wallTextFadeDuration = 0.5f;
    [SerializeField] private float closeMenuDuration = 0.3f;

    private ArtefactData currentArtefactData;
    private Artefact3DItem current3DItem;
    private ActiveArtefactData activeArtefactData;
    private readonly System.Collections.Generic.List<ArtefactInfoSectionItem> spawnedSections = new();

    private bool isCompleted;
    private bool isClosing = false;
    private InputSystemService input;
    private PlayerProgressionData playerProgressionData;
    private ProjectSavingSystem projectSavingSystem;
    private bool isWaitingForPostCompletionCredits = false;
    private int creditsClosedFrame = -1;

    // Localization handlers
    private LocalizedString.ChangeHandler titleChangeHandler;
    private LocalizedString.ChangeHandler descChangeHandler;
    private LocalizedString.ChangeHandler openBoxChangeHandler;
    private LocalizedString.ChangeHandler peelNoteChangeHandler;
    public bool IsOpen => root != null && root.activeSelf;

    private void Awake()
    {
        buttonBack.OnClick += OnBackClicked;
        buttonReplay.onClick.AddListener(OnReplayClicked);
        buttonContinueStory.onClick.AddListener(OnContinueStoryClicked);
        MainMenuEvents.OnCloseCredits += HandleCreditsClosed;

        root.SetActive(false);
        StickyNote3DItem.OnNotePeeled += HandleNotePeeled;

        if (journalController != null)
        {
            journalController.OnBookOpened += HandleJournalOpenedFromClick;
        }
    }

    private void OnEnable()
    {
        openBoxChangeHandler = LocalizationFallbackHelper.SubscribeWithFallback(
            localizedInstructOpenBox,
            fallbackInstructOpenBox,
            UpdateInstructionText);

        peelNoteChangeHandler = LocalizationFallbackHelper.SubscribeWithFallback(
            localizedInstructPeelNote,
            fallbackInstructPeelNote,
            UpdateInstructionText);
    }

    private void OnDisable()
    {
        LocalizationFallbackHelper.Unsubscribe(localizedInstructOpenBox, openBoxChangeHandler);
        LocalizationFallbackHelper.Unsubscribe(localizedInstructPeelNote, peelNoteChangeHandler);
        openBoxChangeHandler = null;
        peelNoteChangeHandler = null;
    }

    private void OnDestroy()
    {
        StopDetailAnalytics();
        buttonBack.OnClick -= OnBackClicked;
        buttonReplay.onClick.RemoveListener(OnReplayClicked);
        buttonContinueStory.onClick.RemoveListener(OnContinueStoryClicked);
        MainMenuEvents.OnCloseCredits -= HandleCreditsClosed;
        StickyNote3DItem.OnNotePeeled -= HandleNotePeeled;

        if (journalController != null)
        {
            journalController.OnBookOpened -= HandleJournalOpenedFromClick;
        }

        if (this.input != null)
        {
            this.input.OnUIKeycodeEscapePerformed -= OnUIKeycodeEscapePerformed;
            this.input.OnUIKeycodeRPerformed -= OnUIKeycodeRPerformed;
            this.input.OnUIKeycodeEnterPerformed -= OnUIKeycodeEnterPerformed;
        }

        LocalizationFallbackHelper.Unsubscribe(localizedInstructOpenBox, openBoxChangeHandler);
        LocalizationFallbackHelper.Unsubscribe(localizedInstructPeelNote, peelNoteChangeHandler);
        UnsubscribeArtefactData();
    }

    public void SetServices(InputSystemService input, PlayerProgressionData playerProgressionData, ProjectSavingSystem projectSavingSystem)
    {
        if (this.input != null)
        {
            this.input.OnUIKeycodeEscapePerformed -= OnUIKeycodeEscapePerformed;
            this.input.OnUIKeycodeRPerformed -= OnUIKeycodeRPerformed;
            this.input.OnUIKeycodeEnterPerformed -= OnUIKeycodeEnterPerformed;
        }
        this.input = input;
        this.playerProgressionData = playerProgressionData;
        this.projectSavingSystem = projectSavingSystem;
        journalController.SetInputSystemService(this.input);
        if (this.input != null)
        {
            this.input.OnUIKeycodeEscapePerformed += OnUIKeycodeEscapePerformed;
            this.input.OnUIKeycodeRPerformed += OnUIKeycodeRPerformed;
            this.input.OnUIKeycodeEnterPerformed += OnUIKeycodeEnterPerformed;
        }
    }

    private void UnsubscribeArtefactData()
    {
        if (currentArtefactData != null)
        {
            LocalizationFallbackHelper.Unsubscribe(currentArtefactData.LocalizedItemName, titleChangeHandler);
            LocalizationFallbackHelper.Unsubscribe(currentArtefactData.LocalizedItemDescription, descChangeHandler);
            titleChangeHandler = null;
            descChangeHandler = null;
        }
    }

    private void UpdateWallTitleText(string value) { if (wallTitleText != null) wallTitleText.text = value; }
    private void UpdateWallDescText(string value) { if (wallDescText != null) wallDescText.text = value; }
    private void UpdateInstructionText(string value) { if (instructionText != null) instructionText.text = value; }

    private void RefreshWallTexts()
    {
        if (currentArtefactData == null) return;

        LocalizationFallbackHelper.RefreshWithFallback(
            currentArtefactData.LocalizedItemName,
            currentArtefactData.BaseData.ItemName,
            UpdateWallTitleText);

        LocalizationFallbackHelper.RefreshWithFallback(
            currentArtefactData.LocalizedItemDescription,
            currentArtefactData.BaseData.ItemDescription,
            UpdateWallDescText);

        PopulateInfoSections();
    }

    private void PopulateInfoSections()
    {
        // 1. Clean up previous sections
        for (int i = 0; i < spawnedSections.Count; i++)
        {
            if (spawnedSections[i] != null)
                Destroy(spawnedSections[i].gameObject);
        }
        spawnedSections.Clear();

        if (currentArtefactData == null || currentArtefactData.InfoSections == null ||
            infoSectionPrefab == null || sectionContainer == null)
        {
            return;
        }

        // 2. Spawn each section and its inner ArtefactInfo items
        foreach (var sectionData in currentArtefactData.InfoSections)
        {
            if (sectionData.ArtefactInfos == null || sectionData.ArtefactInfos.Count == 0)
                continue;

            ArtefactInfoSectionItem sectionInstance = Instantiate(infoSectionPrefab, sectionContainer);
            sectionInstance.Setup(sectionData);
            spawnedSections.Add(sectionInstance);
        }

        // 3. Force layout rebuild so nested Vertical/Horizontal LayoutGroups size accurately
        LayoutRebuilder.ForceRebuildLayoutImmediate(sectionContainer);

        if (wallScrollRect != null)
        {
            wallScrollRect.verticalNormalizedPosition = 1f;
        }
    }

    public void OpenDetail(ArtefactData artefactData, ActiveArtefactData activeData, Artefact3DItem item3D, bool forceShowBook = false)
    {
        AnalyticsEvents.TriggerStoryReadStopped("ArtefactDetail_WallText");
        UnsubscribeArtefactData();
        isClosing = false;
        currentArtefactData = artefactData;
        AnalyticsEvents.TriggerScreenOpened("ArtefactDetail");
        activeArtefactData = activeData;
        current3DItem = item3D;

        isCompleted = activeArtefactData.IsArtefactCompleted(currentArtefactData.BaseData.Id);
        bool isStoryRead = activeArtefactData.IsStoryRead(currentArtefactData.BaseData.Id);

        titleChangeHandler = LocalizationFallbackHelper.SubscribeWithFallback(
            currentArtefactData.LocalizedItemName,
            currentArtefactData.BaseData.ItemName,
            UpdateWallTitleText);
        descChangeHandler = LocalizationFallbackHelper.SubscribeWithFallback(
            currentArtefactData.LocalizedItemDescription,
            currentArtefactData.BaseData.ItemDescription,
            UpdateWallDescText);

        bool hasNotesRemaining = !isCompleted && !isStoryRead;
        if (current3DItem != null) current3DItem.SetDetailMode(true, hasNotesRemaining);

        wallTextGroup.DOKill();
        wallTextGroup.alpha = 0f;
        wallTextGroup.gameObject.SetActive(false);

        canvasGroupRoot.DOKill();
        root.SetActive(true);
        canvasGroupRoot.alpha = 1f;

        journalController.SetBookHiddenInstant();

        if (isCompleted)
        {
            instructionText.gameObject.SetActive(false);

            if (forceShowBook) // Just finished gameplay!
            {
                if (buttonBack != null) buttonBack.Button.interactable = false;
                DOVirtual.DelayedCall(backButtonUnlockDelay, () => { if (buttonBack != null) buttonBack.Button.interactable = true; });

                buttonBack.SetAlternateStyle(false);

                // Animate = false
                journalController.SetupPostRestoration(currentArtefactData, OnJournalContinueClicked, false);
                journalController.OpenBookFull();
            }
            else // Reopened from the Main Menu
            {
                if (buttonBack != null) buttonBack.Button.interactable = true;

                buttonBack.SetAlternateStyle(true);

                // Animate = true (Skip typing!)
                journalController.SetupPostRestoration(currentArtefactData, OnJournalContinueClicked, true);
                journalController.HideBookToPeek();

                wallTextGroup.gameObject.SetActive(true);
                RefreshWallTexts();
                StartWallStoryAnalytics();

                if (wallTextRevealFeedback != null) wallTextRevealFeedback.PlayFeedbacks();
                else wallTextGroup.DOFade(1, wallTextFadeDuration);
            }
        }
        else
        {
            if (isStoryRead) // Reopened from menu, pre-restoration
            {
                instructionText.gameObject.SetActive(true);
                LocalizationFallbackHelper.RefreshWithFallback(
                    localizedInstructOpenBox,
                    fallbackInstructOpenBox,
                    UpdateInstructionText);

                buttonBack.SetAlternateStyle(true);

                // Skip typing
                journalController.SetupPreRestoration(currentArtefactData, OnJournalRestoreClicked, true);
                journalController.HideBookToPeek();
            }
            else // First time
            {
                instructionText.gameObject.SetActive(true);
                LocalizationFallbackHelper.RefreshWithFallback(
                    localizedInstructPeelNote,
                    fallbackInstructPeelNote,
                    UpdateInstructionText);

                buttonBack.SetAlternateStyle(true);

                // Animate
                journalController.SetupPreRestoration(currentArtefactData, OnJournalRestoreClicked, false);
            }
        }
    }

    private void HandleNotePeeled(StickyNote3DItem peeledNote)
    {
        if (current3DItem == null) return;

        bool hasNotesLeft = current3DItem.CheckUnpeeledNotes();
        if (hasNotesLeft)
        {
            current3DItem.SetDetailMode(true, true);
        }
        else
        {
            AnalyticsEvents.TriggerFunnelStep("sticky_notes_peeled", currentArtefactData.BaseData.Id);
            current3DItem.SetDetailMode(true, false);
            activeArtefactData.MarkStoryRead(currentArtefactData.BaseData.Id);
            instructionText.gameObject.SetActive(false);

            buttonBack.Button.interactable = false;
            DOVirtual.DelayedCall(backButtonUnlockDelay, () => { if (buttonBack != null) buttonBack.Button.interactable = true; });
            buttonBack.SetAlternateStyle(false);

            // Just unlocked: Animate
            journalController.SetupPreRestoration(currentArtefactData, OnJournalRestoreClicked, false);
            journalController.OpenBookFull();
        }
    }

    private void HandleJournalOpenedFromClick()
    {
        if (buttonBack != null) buttonBack.SetAlternateStyle(false);
    }

    private void OnJournalRestoreClicked()
    {
        StopDetailAnalytics();
        MainMenuEvents.TriggerArtefactPlay(currentArtefactData);
    }

    private void OnJournalContinueClicked()
    {
        // --- 1. FIRST-TIME GAME COMPLETION -> ROLL CREDITS FIRST, THEN SHOW WALL DETAIL ---
        if (activeArtefactData.AreAllArtefactsCompleted() && !playerProgressionData.HasFinishedGame)
        {
            playerProgressionData.MarkGameFinished();
            AnalyticsEvents.TriggerFunnelStep("game_finished", currentArtefactData?.BaseData.Id);
            projectSavingSystem.SaveAll();

            isWaitingForPostCompletionCredits = true;

            // Tuck the journal into peek state and temporarily hide Detail UI while Credits play
            journalController.HideBookToPeek();
            canvasGroupRoot.DOKill();
            canvasGroupRoot.alpha = 0f;
            canvasGroupRoot.interactable = false;
            canvasGroupRoot.blocksRaycasts = false;

            // Roll the credits! (Detail stays open underneath; camera stays focused on the artefact)
            MainMenuEvents.TriggerOpenCredits();
            return;
        }

        // --- 2. NORMAL BEHAVIOR (Or Replaying the Last Level) ---
        RevealPostRestorationWallText();
    }

    private void HandleCreditsClosed()
    {
        if (!isWaitingForPostCompletionCredits) return;
        isWaitingForPostCompletionCredits = false;
        creditsClosedFrame = Time.frameCount; // Ignore input events on this exact frame

        canvasGroupRoot.DOKill();
        canvasGroupRoot.alpha = 1f;
        canvasGroupRoot.interactable = true;
        canvasGroupRoot.blocksRaycasts = true;

        RevealPostRestorationWallText();
    }

    private void RevealPostRestorationWallText()
    {
        journalController.HideBookToPeek();
        if (buttonBack != null)
        {
            buttonBack.Button.interactable = true;
            buttonBack.SetAlternateStyle(true);
        }

        wallTextGroup.DOKill();
        wallTextGroup.alpha = 0f;
        wallTextGroup.gameObject.SetActive(true);
        RefreshWallTexts();
        StartWallStoryAnalytics();

        if (wallTextRevealFeedback != null) wallTextRevealFeedback.PlayFeedbacks();
        else wallTextGroup.DOFade(1f, wallTextFadeDuration);
    }

    private void OnBackClicked()
    {
        if (journalController != null && journalController.IsAnimating) return;

        if (journalController.CurrentState == JournalState.Opened)
        {
            journalController.HideBookToPeek();
            buttonBack.SetAlternateStyle(true);

            if (isCompleted)
            {
                wallTextGroup.gameObject.SetActive(true);
                RefreshWallTexts();
                StartWallStoryAnalytics();
                wallTextGroup.DOFade(1, wallTextFadeDuration);
            }
            else
            {
                instructionText.gameObject.SetActive(true);
                LocalizationFallbackHelper.RefreshWithFallback(
                    localizedInstructOpenBox,
                    fallbackInstructOpenBox,
                    UpdateInstructionText);
            }
        }
        else
        {
            if (isClosing) return;
            isClosing = true;

            if (current3DItem != null)
            {
                current3DItem.SetDetailMode(false, false);
                current3DItem.Initialize(activeArtefactData);
            }

            CloseDetail();
            MainMenuEvents.TriggerCloseArtefactDetail();
            journalController.HideBookCompletely();
        }
    }

    private void OnReplayClicked()
    {
        StopDetailAnalytics();
        MainMenuEvents.TriggerArtefactPlay(currentArtefactData);
    }

    private void OnContinueStoryClicked()
    {
        if (isClosing) return;
        isClosing = true;

        if (current3DItem != null)
        {
            current3DItem.SetDetailMode(false, false);
            current3DItem.Initialize(activeArtefactData);
        }

        CloseDetail();
        MainMenuEvents.TriggerCloseArtefactDetail();
        journalController.HideBookCompletely();
    }

    public void CloseDetail()
    {
        StopDetailAnalytics();
        canvasGroupRoot.DOKill();
        canvasGroupRoot.DOFade(0f, closeMenuDuration).OnComplete(() =>
        {
            if (isClosing) root.SetActive(false);
        });
    }

    private void OnUIKeycodeEscapePerformed()
    {
        if (isWaitingForPostCompletionCredits || Time.frameCount == creditsClosedFrame) return;
        if (!IsOpen) return;
        if (journalController != null && journalController.IsAnimating) return;

        if (buttonBack != null && buttonBack.Button.interactable && buttonBack.gameObject.activeInHierarchy)
        {
            OnBackClicked();
        }
    }

    private void OnUIKeycodeRPerformed()
    {
        if (isWaitingForPostCompletionCredits || Time.frameCount == creditsClosedFrame) return;
        if (!IsOpen) return;
        if (journalController != null && journalController.CurrentState == JournalState.Opened) return;

        if (wallTextGroup != null && wallTextGroup.gameObject.activeInHierarchy &&
            buttonReplay != null && buttonReplay.interactable)
        {
            OnReplayClicked();
        }
    }

    private void OnUIKeycodeEnterPerformed()
    {
        if (isWaitingForPostCompletionCredits || Time.frameCount == creditsClosedFrame) return;
        if (!IsOpen) return;
        if (journalController != null && journalController.CurrentState == JournalState.Opened) return;

        if (wallTextGroup != null && wallTextGroup.gameObject.activeInHierarchy &&
            buttonContinueStory != null && buttonContinueStory.interactable)
        {
            OnContinueStoryClicked();
        }
    }

    #region Analytics
    private void StartWallStoryAnalytics()
    {
        if (currentArtefactData != null && !string.IsNullOrEmpty(currentArtefactData.BaseData.Id))
        {
            AnalyticsEvents.TriggerStoryReadStarted(currentArtefactData.BaseData.Id, "ArtefactDetail_WallText");
        }
    }

    private void StopDetailAnalytics()
    {
        AnalyticsEvents.TriggerStoryReadStopped("ArtefactDetail_WallText");
        AnalyticsEvents.TriggerScreenClosed("ArtefactDetail");
    }
    #endregion
}