using UnityEngine;
using System.Collections.Generic;
using System.Linq;
using Modules;

#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.Localization;
using UnityEngine.Localization;
using UnityEngine.Localization.Tables;
#endif

[CreateAssetMenu(fileName = nameof(ArtefactDatabase), menuName = "App/Database/Artefact Database")]
public class ArtefactDatabase : BaseDatabase<ArtefactData>
{
    [System.Serializable]
    public class ArtefactPair : DatabaseItemPair<ArtefactData>
    {
        public ArtefactPair(string key, ArtefactData value)
        {
            this.key = key;
            this.value = value;
        }
    }

    [Header("Artefacts")]
    [SerializeField] private List<ArtefactPair> items = new List<ArtefactPair>();

    private readonly Dictionary<string, ArtefactData> lookup = new Dictionary<string, ArtefactData>();

#if UNITY_EDITOR
    public override void Setup()
    {
        Clear();

        string[] guids = AssetDatabase.FindAssets("t:ArtefactData", searchFolders);
        foreach (string guid in guids)
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            ArtefactData item = AssetDatabase.LoadAssetAtPath<ArtefactData>(path);

            if (item == null || item.BaseData.Exclude)
                continue;

            Add(item);
        }

        Sort();
    }
#endif

    public override ArtefactData[] GetAllItems()
    {
        ArtefactData[] arr = new ArtefactData[items.Count];
        for (int i = 0; i < items.Count; i++)
        {
            arr[i] = items[i]?.Value;
        }
        return arr;
    }

    public override ArtefactData GetItem(int index)
    {
        if (index < 0 || index >= items.Count)
            return null;
        return items[index]?.Value;
    }

    public override ArtefactData GetItem(string id)
    {
        if (string.IsNullOrEmpty(id))
            return null;

        EnsureIndex();
        if (lookup.TryGetValue(id, out var val))
            return val;

        return null;
    }

    public override ArtefactData GetRandom()
    {
        if (items == null || items.Count == 0)
            return null;
        int idx = UnityEngine.Random.Range(0, items.Count);
        return items[idx]?.Value;
    }

    public List<ArtefactData> GetAllArtefactDatas()
    {
        return GetAllItems().ToList();
    }

#if UNITY_EDITOR
    protected override void Add(ArtefactData value)
    {
        if (value == null)
            return;

        var key = GetKey(value);
        if (string.IsNullOrEmpty(key))
            return;

        for (int i = 0; i < items.Count; i++)
        {
            if (items[i] != null && items[i].Key == key)
                return;
        }

        items.Add(new ArtefactPair(key, value));
        if (!lookup.ContainsKey(key))
            lookup.Add(key, value);
    }

    protected override void Clear()
    {
        items.Clear();
        lookup.Clear();
    }

    protected override void Sort()
    {
        items.Sort((a, b) =>
        {
            if (a == null && b == null) return 0;
            if (a == null) return 1;
            if (b == null) return -1;
            return string.Compare(a.Key, b.Key, System.StringComparison.Ordinal);
        });

        RebuildIndex();
    }
#endif

    private static string GetKey(ArtefactData data)
    {
        return data != null && data.BaseData != null ? data.BaseData.Id : null;
    }

    private void EnsureIndex()
    {
        if (lookup.Count == items.Count)
            return;
        RebuildIndex();
    }

    private void RebuildIndex()
    {
        lookup.Clear();
        for (int i = 0; i < items.Count; i++)
        {
            var p = items[i];
            if (p == null || p.Value == null)
                continue;
            var key = p.Key;
            if (string.IsNullOrEmpty(key))
                key = GetKey(p.Value);
            if (string.IsNullOrEmpty(key))
                continue;
            if (!lookup.ContainsKey(key))
                lookup.Add(key, p.Value);
        }
    }
}

#if UNITY_EDITOR
[CustomEditor(typeof(ArtefactDatabase))]
public class ArtefactDatabaseEditor : Editor
{
    private ArtefactDatabase script;
    private StringTableCollection targetCollection;
    private int selectedLocaleIndex = 0;

    private const string PrefCollectionGuid = "ArtefactLocSync_CollectionGUID";
    private const string PrefLocaleCode = "ArtefactLocSync_LocaleCode";

    private void OnEnable()
    {
        script = (ArtefactDatabase)target;

        string savedGuid = EditorPrefs.GetString(PrefCollectionGuid, string.Empty);
        if (!string.IsNullOrEmpty(savedGuid))
        {
            string path = AssetDatabase.GUIDToAssetPath(savedGuid);
            targetCollection = AssetDatabase.LoadAssetAtPath<StringTableCollection>(path);
        }

        if (targetCollection != null && targetCollection.StringTables != null)
        {
            string savedCode = EditorPrefs.GetString(PrefLocaleCode, "en");
            for (int i = 0; i < targetCollection.StringTables.Count; i++)
            {
                if (targetCollection.StringTables[i] != null &&
                    targetCollection.StringTables[i].LocaleIdentifier.Code == savedCode)
                {
                    selectedLocaleIndex = i;
                    break;
                }
            }
        }
    }

    public override void OnInspectorGUI()
    {
        base.OnInspectorGUI();
        serializedObject.Update();

        EditorGUILayout.Space(8);
        if (GUILayout.Button("Setup Database", GUILayout.Height(26)))
        {
            script.Setup();
            EditorUtility.SetDirty(script);
        }

        DrawLocalizationSyncSection();

        serializedObject.ApplyModifiedProperties();
    }

    private void DrawLocalizationSyncSection()
    {
        EditorGUILayout.Space(12);
        EditorGUILayout.LabelField("Localization Two-Way Sync", EditorStyles.boldLabel);

        EditorGUI.BeginChangeCheck();
        targetCollection = (StringTableCollection)EditorGUILayout.ObjectField(
            "String Table Collection",
            targetCollection,
            typeof(StringTableCollection),
            false);

        if (EditorGUI.EndChangeCheck() && targetCollection != null)
        {
            string path = AssetDatabase.GetAssetPath(targetCollection);
            EditorPrefs.SetString(PrefCollectionGuid, AssetDatabase.AssetPathToGUID(path));
        }

        if (targetCollection == null)
        {
            EditorGUILayout.HelpBox("Assign a StringTableCollection to enable 1-click localization syncing.", MessageType.Info);
            return;
        }

        var tables = targetCollection.StringTables;
        if (tables == null || tables.Count == 0)
        {
            EditorGUILayout.HelpBox("This StringTableCollection has no Locale StringTables.", MessageType.Warning);
            return;
        }

        string[] localeOptions = new string[tables.Count];
        for (int i = 0; i < tables.Count; i++)
        {
            string code = tables[i].LocaleIdentifier.Code;
            localeOptions[i] = $"{tables[i].LocaleIdentifier} ({code})";
        }

        selectedLocaleIndex = Mathf.Clamp(selectedLocaleIndex, 0, tables.Count - 1);
        int newIndex = EditorGUILayout.Popup("Target / Fallback Locale", selectedLocaleIndex, localeOptions);
        if (newIndex != selectedLocaleIndex)
        {
            selectedLocaleIndex = newIndex;
            EditorPrefs.SetString(PrefLocaleCode, tables[selectedLocaleIndex].LocaleIdentifier.Code);
        }

        StringTable activeTable = tables[selectedLocaleIndex];

        EditorGUILayout.Space(6);

        if (GUILayout.Button("1. Sync Fallback -> Localization Table (Auto-Key & Push)", GUILayout.Height(30)))
        {
            PushFallbackToTable(activeTable);
        }

        if (GUILayout.Button("2. Sync Localization Table -> Fallback (Pull from Table/CSV)", GUILayout.Height(30)))
        {
            PullTableToFallback(activeTable);
        }

        if (GUILayout.Button("3. Clean Orphaned Artefact Keys Only (Safe for UI)", GUILayout.Height(26)))
        {
            CleanOrphanedArtefactKeys();
        }
    }

    private void PushFallbackToTable(StringTable table)
    {
        SharedTableData sharedData = targetCollection.SharedData;
        var artefacts = script.GetAllArtefactDatas();
        int updatedCount = 0;

        var candidateOrphanKeys = new HashSet<string>();

        void RecordDroppedKey(LocalizedString oldRef, LocalizedString newRef)
        {
            if (!MatchesCollection(oldRef, sharedData)) return;

            var oldEntry = sharedData.GetEntryFromReference(oldRef.TableEntryReference);
            if (oldEntry == null || string.IsNullOrEmpty(oldEntry.Key)) return;

            if (MatchesCollection(newRef, sharedData))
            {
                var newEntry = sharedData.GetEntryFromReference(newRef.TableEntryReference);
                if (newEntry != null && newEntry.Id == oldEntry.Id)
                    return;
            }

            candidateOrphanKeys.Add(oldEntry.Key);
        }

        RecordCollectionUndo(sharedData, "Sync Fallback to Localization Table");

        foreach (var artefact in artefacts)
        {
            if (artefact == null) continue;

            string id = (artefact.BaseData != null && !string.IsNullOrEmpty(artefact.BaseData.Id))
                ? artefact.BaseData.Id
                : artefact.name;

            Undo.RecordObject(artefact, "Auto-Assign Artefact Localization Keys");

            string fallbackName = artefact.BaseData != null ? artefact.BaseData.ItemName : string.Empty;
            string fallbackDesc = artefact.BaseData != null ? artefact.BaseData.ItemDescription : string.Empty;

            LocalizedString oldNameLoc = artefact.LocalizedItemName;
            LocalizedString nameLoc = SyncSingleEntryToTable(
                table, sharedData, oldNameLoc, $"{id}_Name", fallbackName);
            RecordDroppedKey(oldNameLoc, nameLoc);

            LocalizedString oldDescLoc = artefact.LocalizedItemDescription;
            LocalizedString descLoc = SyncSingleEntryToTable(
                table, sharedData, oldDescLoc, $"{id}_Desc", fallbackDesc);
            RecordDroppedKey(oldDescLoc, descLoc);

            artefact.EditorSetLocalizedRefs(nameLoc, descLoc);

            // --- Sync Grouped Sticky Notes ---
            if (artefact.StickyNotes != null)
            {
                for (int i = 0; i < artefact.StickyNotes.Count; i++)
                {
                    var note = artefact.StickyNotes[i];
                    if (note == null) continue;

                    LocalizedString oldNoteLoc = note.LocalizedText;
                    LocalizedString newNoteLoc = SyncSingleEntryToTable(
                        table, sharedData, oldNoteLoc, $"{id}_Note_{i}", note.Text);
                    RecordDroppedKey(oldNoteLoc, newNoteLoc);

                    note.EditorSetLocalizedRef(newNoteLoc);
                }
            }

            // --- Sync InfoSections & ArtefactInfos ---
            if (artefact.InfoSections != null)
            {
                for (int s = 0; s < artefact.InfoSections.Count; s++)
                {
                    var section = artefact.InfoSections[s];
                    if (section == null || section.ArtefactInfos == null) continue;

                    for (int k = 0; k < section.ArtefactInfos.Count; k++)
                    {
                        var info = section.ArtefactInfos[k];
                        if (info == null) continue;

                        string titleKey = GetSharedOrDefaultKey(
                            "Artefact_Label_",
                            info.Title,
                            $"{id}_Sec_{s}_Info_{k}_Title",
                            info.UseSharedTitleKey);

                        LocalizedString oldTitleLoc = info.LocalizedTitle;
                        LocalizedString infoTitleLoc = SyncSingleEntryToTable(
                            table,
                            sharedData,
                            oldTitleLoc,
                            titleKey,
                            info.Title,
                            forceDefaultKey: info.UseSharedTitleKey);
                        RecordDroppedKey(oldTitleLoc, infoTitleLoc);

                        string descKey = GetSharedOrDefaultKey(
                            "Artefact_Desc_",
                            info.Description,
                            $"{id}_Sec_{s}_Info_{k}_Desc",
                            info.UseSharedDescriptionKey);

                        LocalizedString oldInfoDescLoc = info.LocalizedDescription;
                        LocalizedString infoDescLoc = SyncSingleEntryToTable(
                            table,
                            sharedData,
                            oldInfoDescLoc,
                            descKey,
                            info.Description,
                            forceDefaultKey: info.UseSharedDescriptionKey);
                        RecordDroppedKey(oldInfoDescLoc, infoDescLoc);

                        info.EditorSetLocalizedRefs(infoTitleLoc, infoDescLoc);
                    }
                }
            }

            EditorUtility.SetDirty(artefact);
            updatedCount++;
        }

        // --- Pass 2: Remove dropped keys only if NO artefact still references them ---
        int removedKeysCount = 0;
        if (candidateOrphanKeys.Count > 0)
        {
            HashSet<long> activeEntryIds = CollectActiveArtefactEntryIds(artefacts, sharedData);

            foreach (string key in candidateOrphanKeys)
            {
                var entry = sharedData.GetEntry(key);
                if (entry != null && !activeEntryIds.Contains(entry.Id))
                {
                    targetCollection.RemoveEntry(key);
                    removedKeysCount++;
                }
            }
        }

        EditorUtility.SetDirty(sharedData);
        if (removedKeysCount > 0)
            MarkAllTablesDirty();
        else
            EditorUtility.SetDirty(table);

        AssetDatabase.SaveAssets();

        Debug.Log($"[Localization Sync] Pushed fallback texts & auto-assigned keys for {updatedCount} artefacts into '{table.name}'. Auto-removed {removedKeysCount} cleared/unreferenced key(s).");
    }

    private LocalizedString SyncSingleEntryToTable(
    StringTable table,
    SharedTableData sharedData,
    LocalizedString existingRef,
    string defaultKey,
    string fallbackValue,
    bool forceDefaultKey = false)
    {
        if (string.IsNullOrWhiteSpace(fallbackValue))
        {
            return new LocalizedString();
        }

        string keyToUse = null;

        // 1. Preserve existing key when reordering/inserting
        if (!forceDefaultKey && MatchesCollection(existingRef, sharedData))
        {
            var existingSharedEntry = sharedData.GetEntryFromReference(existingRef.TableEntryReference);
            if (existingSharedEntry != null && !string.IsNullOrEmpty(existingSharedEntry.Key))
            {
                keyToUse = existingSharedEntry.Key;
            }
        }

        // 2. Otherwise assign shared key or a collision-free unique key
        if (string.IsNullOrEmpty(keyToUse))
        {
            keyToUse = forceDefaultKey
                ? defaultKey
                : GetUniqueKey(sharedData, defaultKey);
        }

        var sharedEntry = sharedData.GetEntry(keyToUse) ?? sharedData.AddKey(keyToUse);

        var tableEntry = table.GetEntry(sharedEntry.Id);
        if (tableEntry == null)
        {
            table.AddEntry(sharedEntry.Id, fallbackValue);
        }
        else if (tableEntry.Value != fallbackValue)
        {
            tableEntry.Value = fallbackValue;
        }

        return new LocalizedString(sharedData.TableCollectionNameGuid, sharedEntry.Id);
    }

    private static string GetUniqueKey(SharedTableData sharedData, string baseKey)
    {
        if (sharedData.GetEntry(baseKey) == null)
            return baseKey;

        int suffix = 1;
        string candidate;
        do
        {
            candidate = $"{baseKey}_{suffix}";
            suffix++;
        } while (sharedData.GetEntry(candidate) != null);

        return candidate;
    }

    private void PullTableToFallback(StringTable table)
    {
        SharedTableData sharedData = targetCollection.SharedData;
        var artefacts = script.GetAllArtefactDatas();
        int updatedCount = 0;

        foreach (var artefact in artefacts)
        {
            if (artefact == null) continue;

            string curName = artefact.BaseData != null ? artefact.BaseData.ItemName : string.Empty;
            string curDesc = artefact.BaseData != null ? artefact.BaseData.ItemDescription : string.Empty;

            string newName = ReadEntryFromTable(table, sharedData, artefact.LocalizedItemName, curName);
            string newDesc = ReadEntryFromTable(table, sharedData, artefact.LocalizedItemDescription, curDesc);

            Undo.RecordObject(artefact, "Pull Localization Table to Fallback");
            artefact.EditorSetFallbackTexts(newName, newDesc);

            // --- Pull Grouped Sticky Notes ---
            if (artefact.StickyNotes != null)
            {
                for (int i = 0; i < artefact.StickyNotes.Count; i++)
                {
                    var note = artefact.StickyNotes[i];
                    if (note == null) continue;

                    string newNoteText = ReadEntryFromTable(
                        table, sharedData, note.LocalizedText, note.Text);
                    note.EditorSetFallbackText(newNoteText);
                }
            }

            // --- Pull InfoSections & ArtefactInfos ---
            if (artefact.InfoSections != null)
            {
                for (int s = 0; s < artefact.InfoSections.Count; s++)
                {
                    var section = artefact.InfoSections[s];
                    if (section == null || section.ArtefactInfos == null) continue;

                    for (int k = 0; k < section.ArtefactInfos.Count; k++)
                    {
                        var info = section.ArtefactInfos[k];
                        if (info == null) continue;

                        string newInfoTitle = ReadEntryFromTable(
                            table, sharedData, info.LocalizedTitle, info.Title);

                        string newInfoDesc = ReadEntryFromTable(
                            table, sharedData, info.LocalizedDescription, info.Description);

                        info.EditorSetFallbackTexts(newInfoTitle, newInfoDesc);
                    }
                }
            }

            EditorUtility.SetDirty(artefact);
            updatedCount++;
        }

        AssetDatabase.SaveAssets();
        Debug.Log($"[Localization Sync] Pulled translations from '{table.name}' into fallback strings for {updatedCount} artefacts.");
    }

    private static string GetSharedOrDefaultKey(
    string sharedPrefix,
    string text,
    string defaultKey,
    bool useShared,
    int maxLength = 48)
    {
        if (useShared && !string.IsNullOrWhiteSpace(text))
        {
            var sb = new System.Text.StringBuilder();
            bool lastWasUnderscore = false;

            foreach (char c in text.Trim())
            {
                if (sb.Length >= maxLength)
                    break;

                if (char.IsLetterOrDigit(c))
                {
                    sb.Append(c);
                    lastWasUnderscore = false;
                }
                else if (char.IsWhiteSpace(c) || c == '_' || c == '-')
                {
                    if (!lastWasUnderscore && sb.Length > 0)
                    {
                        sb.Append('_');
                        lastWasUnderscore = true;
                    }
                }
            }

            string sanitized = sb.ToString().Trim('_');
            if (!string.IsNullOrEmpty(sanitized))
            {
                return $"{sharedPrefix}{sanitized}";
            }
        }

        return defaultKey;
    }

    private void CleanOrphanedArtefactKeys()
    {
        SharedTableData sharedData = targetCollection.SharedData;
        var artefacts = script.GetAllArtefactDatas();

        var artefactPrefixes = new HashSet<string>();
        foreach (var artefact in artefacts)
        {
            if (artefact == null) continue;
            string id = (artefact.BaseData != null && !string.IsNullOrEmpty(artefact.BaseData.Id))
                ? artefact.BaseData.Id
                : artefact.name;

            artefactPrefixes.Add($"{id}_");
        }

        HashSet<long> activeEntryIds = CollectActiveArtefactEntryIds(artefacts, sharedData);

        var keysToRemove = new List<string>();
        foreach (var entry in sharedData.Entries)
        {
            if (activeEntryIds.Contains(entry.Id)) continue;

            bool isArtefactKey = entry.Key.StartsWith("Artefact_Label_", System.StringComparison.Ordinal) ||
                                 entry.Key.StartsWith("Artefact_Desc_", System.StringComparison.Ordinal) ||
                                 entry.Key.StartsWith("InfoLabel_", System.StringComparison.Ordinal) ||
                                 artefactPrefixes.Any(prefix => entry.Key.StartsWith(prefix, System.StringComparison.Ordinal));

            if (isArtefactKey)
            {
                keysToRemove.Add(entry.Key);
            }
        }

        if (keysToRemove.Count == 0)
        {
            Debug.Log("[Localization Sync] No orphaned artefact keys found.");
            return;
        }

        if (!EditorUtility.DisplayDialog(
            "Remove Orphaned Artefact Keys?",
            $"Found {keysToRemove.Count} unused Artefact keys (all general UI keys are ignored).\n\nExamples:\n- " +
            string.Join("\n- ", keysToRemove.Take(8)) +
            (keysToRemove.Count > 8 ? "\n..." : ""),
            "Remove", "Cancel"))
        {
            return;
        }

        RecordCollectionUndo(sharedData, "Clean Orphaned Artefact Keys");

        foreach (string key in keysToRemove)
        {
            targetCollection.RemoveEntry(key);
        }

        EditorUtility.SetDirty(sharedData);
        MarkAllTablesDirty();

        AssetDatabase.SaveAssets();
        Debug.Log($"[Localization Sync] Safely removed {keysToRemove.Count} orphaned artefact keys.");
    }

    private static HashSet<long> CollectActiveArtefactEntryIds(List<ArtefactData> artefacts, SharedTableData sharedData)
    {
        var activeEntryIds = new HashSet<long>();

        void TrackRef(LocalizedString loc)
        {
            if (MatchesCollection(loc, sharedData))
            {
                var entry = sharedData.GetEntryFromReference(loc.TableEntryReference);
                if (entry != null) activeEntryIds.Add(entry.Id);
            }
        }

        foreach (var artefact in artefacts)
        {
            if (artefact == null) continue;

            TrackRef(artefact.LocalizedItemName);
            TrackRef(artefact.LocalizedItemDescription);

            if (artefact.StickyNotes != null)
            {
                foreach (var note in artefact.StickyNotes)
                {
                    if (note != null) TrackRef(note.LocalizedText);
                }
            }

            if (artefact.InfoSections != null)
            {
                foreach (var sec in artefact.InfoSections)
                {
                    if (sec?.ArtefactInfos == null) continue;
                    foreach (var info in sec.ArtefactInfos)
                    {
                        if (info == null) continue;
                        TrackRef(info.LocalizedTitle);
                        TrackRef(info.LocalizedDescription);
                    }
                }
            }
        }

        return activeEntryIds;
    }

    private static bool MatchesCollection(LocalizedString loc, SharedTableData sharedData)
    {
        if (loc == null || loc.IsEmpty || sharedData == null)
            return false;

        TableReference tableRef = loc.TableReference;
        if (tableRef.ReferenceType == TableReference.Type.Guid)
            return tableRef.TableCollectionNameGuid == sharedData.TableCollectionNameGuid;

        if (tableRef.ReferenceType == TableReference.Type.Name)
            return tableRef.TableCollectionName == sharedData.TableCollectionName;

        return false;
    }



    private void RecordCollectionUndo(SharedTableData sharedData, string undoName)
    {
        var undoTargets = new List<Object> { sharedData };
        foreach (var t in targetCollection.StringTables)
        {
            if (t != null) undoTargets.Add(t);
        }
        Undo.RecordObjects(undoTargets.ToArray(), undoName);
    }

    private void MarkAllTablesDirty()
    {
        foreach (var t in targetCollection.StringTables)
        {
            if (t != null) EditorUtility.SetDirty(t);
        }
    }

    private string ReadEntryFromTable(
        StringTable table,
        SharedTableData sharedData,
        LocalizedString locRef,
        string currentFallback)
    {
        if (!MatchesCollection(locRef, sharedData))
            return currentFallback;

        var sharedEntry = sharedData.GetEntryFromReference(locRef.TableEntryReference);
        if (sharedEntry == null)
            return currentFallback;

        StringTableEntry entry = table.GetEntry(sharedEntry.Id);
        return (entry != null && !string.IsNullOrEmpty(entry.Value)) ? entry.Value : currentFallback;
    }
}
#endif