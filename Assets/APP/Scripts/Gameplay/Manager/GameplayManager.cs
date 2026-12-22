using System;
using System.Collections.Generic;
using Modules;
using UnityEngine;
using VContainer;
using VContainer.Unity;

public enum CurrentTutorial
{
    None,
    First,
    Second
}

public class GameplayManager : IInitializable, IDisposable
{
    private readonly PlayerProgressionData playerProgressionData;
    private readonly SceneLoader sceneLoader;
    private readonly ActiveArtefactData activeArtefactData;
    private readonly InputSystemService inputSystemService;
    private readonly GameConfigData config;
    private readonly TutorialService tutorialService;
    private readonly List<Light> firstDirectionalLight;


    private readonly GameplayToolUIManager gameplayToolUIManager;
    private readonly ObjectPanningService objectPanningService;

    private ArtefactData artefactData;
    public bool isTutorialAvailable;
    public Vector3 finalRotation;
    public float finalScaleMultiplier;
    public float clueTreshold;
    public float zoomValue;
    private string targetScene = "MainMenu";
    public float overallProgress;

    public CurrentTutorial currentTutorial = CurrentTutorial.None;

    [Inject]
    public GameplayManager(PlayerProgressionData playerProgressionData,
    ActiveArtefactData activeArtefactData,
    SceneLoader sceneLoader,
    InputSystemService inputSystemService,
    string targetScene,
    TutorialService tutorialService,
     List<Light> firstDirectionalLight,
    GameConfigData config,
    GameplayToolUIManager gameplayToolUIManager,
    ObjectPanningService objectPanningService)
    {
        this.playerProgressionData = playerProgressionData;
        this.activeArtefactData = activeArtefactData;
        this.sceneLoader = sceneLoader;
        this.inputSystemService = inputSystemService;
        this.targetScene = targetScene;
        this.config = config;
        this.tutorialService = tutorialService;
        this.firstDirectionalLight = firstDirectionalLight;
        this.gameplayToolUIManager = gameplayToolUIManager;
        this.objectPanningService = objectPanningService;

        InitializeSession();
    }

    public void Initialize()
    {
        GameplayUIManager.OnGameFinished += HandleGameFinished;
        GameplayUIManager.OnGameWrapped += HandleGameWrapped;
        LoadingEvents.OnLoadingFinished += HandleLoadingFinished;
        InteractionEvents.OnTabPerformed += HandleTabPerformed;
        InteractionEvents.OnTabCanceled += HandleTabCanceled;

        GameplayUIManager.OnOverallProgressUpdated += HandleOveralProgressUpdated;
    }

    public void Dispose()
    {
        GameplayUIManager.OnGameFinished -= HandleGameFinished;
        GameplayUIManager.OnGameWrapped -= HandleGameWrapped;
        LoadingEvents.OnLoadingFinished -= HandleLoadingFinished;
        InteractionEvents.OnTabPerformed -= HandleTabPerformed;
        InteractionEvents.OnTabCanceled -= HandleTabCanceled;

        GameplayUIManager.OnOverallProgressUpdated -= HandleOveralProgressUpdated;
    }

    private void HandleOveralProgressUpdated(float overall)
    {
        overallProgress = overall;
    }

    private void HandleTabPerformed()
    {
        if (overallProgress >= clueTreshold)
        {
            foreach (var light in firstDirectionalLight)
            {
                light.enabled = false;
            }
            if (tutorialService.CurrentStage == 1 && tutorialService.CurrentModule == 0)
            {
                tutorialService.CompleteAndAdvance(false);
            }
        }
    }

    private void HandleTabCanceled()
    {
        if (overallProgress >= clueTreshold)
        {
            foreach (var light in firstDirectionalLight)
            {
                light.enabled = true;
            }
        }
    }


    private void HandleGameFinished(bool isCompleted)
    {
        string loadingText = isCompleted
            ? config.displayArtefactString.GetLocalizedString()
            : config.returnToMenuString.GetLocalizedString();

        StartSceneTransition(loadingText);
    }

    private void HandleGameWrapped()
    {
        foreach (var light in firstDirectionalLight)
        {
            if (light.enabled) continue;
            light.enabled = true;
        }

        if (tutorialService != null)
        {
            tutorialService.TriggerHighlight(false, ToolType.Chisel);
            tutorialService.TriggerHighlight(false, ToolType.Brush);
        }

        SaveObjectCompletion();
    }

    private void HandleLoadingFinished()
    {
        if (artefactData != null)
        {
            AudioEvents.TriggerPlayBGMGameplay(artefactData.CustomGameplayBGM);
        }
    }

    private void SaveObjectCompletion()
    {
        if (playerProgressionData == null || activeArtefactData == null) return;

        string currentArtefactId = playerProgressionData.CurrentActiveArtefactId;

        if (!string.IsNullOrEmpty(currentArtefactId))
        {
            activeArtefactData.CompleteArtefact(currentArtefactId);
        }
    }

    public void StartSceneTransition(string loadingMessage)
    {
        Time.timeScale = 1f;

        CursorController.instance?.UnlockCursorState();
        CursorController.instance?.ClearOverrideCursor();
        CursorController.instance?.SetCursorState(CursorState.DefaultRounded);

        _ = sceneLoader.LoadSceneAsync(targetScene, config.minLoadingScreenDuration, loadingMessage);
    }

    private void InitializeSession()
    {
        gameplayToolUIManager.InitializeTools();

        if (inputSystemService != null)
        {
            inputSystemService.ChangeInputState(InputStateType.Player);
        }

        if (playerProgressionData != null && activeArtefactData != null)
        {
            string targetId = playerProgressionData.CurrentActiveArtefactId;
            if (!string.IsNullOrEmpty(targetId))
            {
                artefactData = activeArtefactData.GetArtefactDatabase().GetItem(targetId);
                finalRotation = artefactData.FinalRotation;

                finalScaleMultiplier = artefactData.FinalScaleMultiplier;
                if (finalScaleMultiplier <= 0f) finalScaleMultiplier = 1f;

#if UNITY_STANDALONE
                clueTreshold = artefactData.ClueTreshold;
#elif UNITY_IOS || UNITY_ANDROID || UNITY_EDITOR
                clueTreshold = 50f;
#endif
                zoomValue = artefactData.ZoomValue;
                var ToolType = artefactData.AllowedToolTypes;
                // clueTreshold 

                List<ArtefactFragmentData> artefactFragments = artefactData.ArtefactFragmentDatas;
                for (int i = 0; i < artefactFragments.Count; i++)
                {
                    ArtefactFragmentData artefact = artefactFragments[i];
                    Spawn(artefact.Prefab, artefact.SpawnTransform.Position, artefact.SpawnTransform.Rotation);
                }

                // gameplayToolManager.SetToolVisibility(ToolType, true);
                // gameplayToolUIManager.SetToolVisibility(ToolType, true);


                isTutorialAvailable = CheckTutorialAvailability(1);
                // gameplayToolManager.IsTutorialAvailable = isTutorialAvailable;
                gameplayToolUIManager.IsTutorialAvailable = isTutorialAvailable;

                if (!isTutorialAvailable)
                {
                    // gameplayToolManager.SetToolVisibility(ToolType, true);
                    gameplayToolUIManager.SetToolVisibility(ToolType, true);
                }
            }
        }
    }

    private void Spawn(GameObject prefab, Vector3 position, Vector3 rotation)
    {
        if (prefab == null) return;
        Quaternion rot = Quaternion.Euler(rotation);
        GameObject obj = UnityEngine.Object.Instantiate(prefab, position, rot);
    }

    public bool CheckTutorialAvailability(int whichTutorial)
    {
        string targetId = playerProgressionData.CurrentActiveArtefactId;
        artefactData = activeArtefactData.GetArtefactDatabase().GetItem(targetId);
        bool tutorialAvailable = false;

        switch (whichTutorial)
        {
            case 1:
                tutorialAvailable = artefactData.BaseData.Id == config.tutorialItemId;
                if (tutorialAvailable)
                {
                    isTutorialAvailable = tutorialAvailable;
                }
                break;
            case 2:
                tutorialAvailable = artefactData.BaseData.Id == config.tutorialSecondItemId;
                if (tutorialAvailable)
                {
                    isTutorialAvailable = tutorialAvailable;
                }
                break;
        }

        // isTutorialAvailable = tutorialAvailable;
        return tutorialAvailable;
    }
}