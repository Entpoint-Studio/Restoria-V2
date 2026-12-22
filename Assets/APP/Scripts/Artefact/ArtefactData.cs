using System.Collections.Generic;
using UnityEngine;
using Modules.SoundSystems;
using UnityEngine.Localization;

[CreateAssetMenu(fileName = nameof(ArtefactData), menuName = "App/Data/Artefact Data")]
public class ArtefactData : ScriptableObject
{
    [SerializeField] private BaseData baseData;
    public BaseData BaseData => baseData;

    [Header("Story / Journal Data")]
    [SerializeField] private List<ArtefactStickyNote> stickyNotes = new List<ArtefactStickyNote>();
    public List<ArtefactStickyNote> StickyNotes => stickyNotes;

    [Header("Post-Restoration Wall Sections")]
    [SerializeField] private List<ArtefactSectionData> infoSections = new List<ArtefactSectionData>();
    public List<ArtefactSectionData> InfoSections => infoSections;

    [Header("Localization Data")]
    [SerializeField] private LocalizedString localizedItemName;
    public LocalizedString LocalizedItemName => localizedItemName;

    [SerializeField] private LocalizedString localizedItemDescription;
    public LocalizedString LocalizedItemDescription => localizedItemDescription;

    public string GetNameText() => LocalizationFallbackHelper.GetText(localizedItemName, baseData != null ? baseData.ItemName : string.Empty);
    public string GetDescriptionText() => LocalizationFallbackHelper.GetText(localizedItemDescription, baseData != null ? baseData.ItemDescription : string.Empty);

    public string GetStickyNoteText(int index)
    {
        if (stickyNotes == null || index < 0 || index >= stickyNotes.Count || stickyNotes[index] == null)
            return string.Empty;

        return LocalizationFallbackHelper.GetText(stickyNotes[index].LocalizedText, stickyNotes[index].Text);
    }

    [Header("Audio Settings")]
    [SerializeField] private AudioKey customGameplayBGM;
    public AudioKey CustomGameplayBGM => customGameplayBGM;

    [Header("Journal Content (Prefabs)")]
    [SerializeField] private JournalPageAnimator preRestorationPagePrefab;
    public JournalPageAnimator PreRestorationPagePrefab => preRestorationPagePrefab;
    [SerializeField] private JournalPageAnimator[] postRestorationPagePrefabs;
    public JournalPageAnimator[] PostRestorationPagePrefabs => postRestorationPagePrefabs;

    [SerializeField] private bool unlockedByDefault;
    public bool UnlockedByDefault => unlockedByDefault;

    [SerializeField] private ArtefactData[] unlockRequirements;
    public ArtefactData[] UnlockRequirements => unlockRequirements;

    [SerializeField] private ToolType allowedToolTypes;
    public ToolType AllowedToolTypes => allowedToolTypes;

    [SerializeField] private List<ArtefactFragmentData> artefactFragmentDatas;
    public List<ArtefactFragmentData> ArtefactFragmentDatas => artefactFragmentDatas;

    [SerializeField] private Vector3 finalRotation;
    public Vector3 FinalRotation => finalRotation;

    [SerializeField] private float finalScaleMultiplier;
    public float FinalScaleMultiplier => finalScaleMultiplier;

    [SerializeField] private float clueTreshold;
    public float ClueTreshold => clueTreshold;

    [SerializeField] private float zoomValue;
    public float ZoomValue => zoomValue;

    private string artefactGroupId;
    public string ArtefactGroupId => artefactGroupId;

#if UNITY_EDITOR
    private void OnValidate()
    {
        if (baseData != null)
            baseData.SetId(this.name);
    }

    public void EditorSetLocalizedRefs(LocalizedString nameLoc, LocalizedString descLoc)
    {
        localizedItemName = nameLoc;
        localizedItemDescription = descLoc;
    }

    public void EditorSetFallbackTexts(string newName, string newDesc)
    {
        if (baseData == null)
            baseData = new BaseData();

        baseData.SetName(newName);
        baseData.SetDescription(newDesc);
    }
#endif
}

[System.Serializable]
public struct ArtefactFragmentData
{
    [SerializeField] private GameObject prefab;
    public GameObject Prefab => prefab;

    [SerializeField] private CustomTransform spawnTransform;
    public CustomTransform SpawnTransform => spawnTransform;
}

[System.Serializable]
public struct CustomTransform
{
    [SerializeField] private Vector3 rotation;
    public Vector3 Rotation => rotation;

    [SerializeField] private Vector3 position;
    public Vector3 Position => position;
}

[System.Serializable]
public class ArtefactSectionData
{
    [SerializeField] private List<ArtefactInfo> artefactInfos = new List<ArtefactInfo>();
    public List<ArtefactInfo> ArtefactInfos => artefactInfos;
}

[System.Serializable]
public class ArtefactInfo
{
    [SerializeField] private string title;
    public string Title => title;

    [Tooltip("If true, generates a shared localization key based on the title text (e.g. 'InfoLabel_Period') so identical labels share one translation.")]
    [SerializeField] private bool useSharedTitleKey = true;
    public bool UseSharedTitleKey => useSharedTitleKey;
    [SerializeField] private bool useSharedDescriptionKey;
    public bool UseSharedDescriptionKey => useSharedDescriptionKey;

    [TextArea(1, 4)]
    [SerializeField] private string description;
    public string Description => description;

    [Header("Optional Localization")]
    [SerializeField] private LocalizedString localizedTitle;
    public LocalizedString LocalizedTitle => localizedTitle;

    [SerializeField] private LocalizedString localizedDescription;
    public LocalizedString LocalizedDescription => localizedDescription;

#if UNITY_EDITOR
    public void EditorSetLocalizedRefs(LocalizedString titleLoc, LocalizedString descLoc)
    {
        localizedTitle = titleLoc;
        localizedDescription = descLoc;
    }

    public void EditorSetFallbackTexts(string newTitle, string newDesc)
    {
        title = newTitle;
        description = newDesc;
    }
#endif
}

[System.Serializable]
public class ArtefactStickyNote
{
    [TextArea]
    [SerializeField] private string text;
    [SerializeField] private LocalizedString localizedText;

    public string Text => text;
    public LocalizedString LocalizedText => localizedText;

#if UNITY_EDITOR
    public void EditorSetLocalizedRef(LocalizedString loc) => localizedText = loc;
    public void EditorSetFallbackText(string fallback) => text = fallback;
#endif
}
