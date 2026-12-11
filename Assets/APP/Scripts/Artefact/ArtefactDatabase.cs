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

        Undo.RecordObjects(new Object[] { table, sharedData }, "Sync Fallback to Localization Table");

        foreach (var artefact in artefacts)
        {
            if (artefact == null) continue;

            string id = (artefact.BaseData != null && !string.IsNullOrEmpty(artefact.BaseData.Id))
                ? artefact.BaseData.Id
                : artefact.name;

            Undo.RecordObject(artefact, "Auto-Assign Artefact Localization Keys");

            string fallbackName = artefact.BaseData != null ? artefact.BaseData.ItemName : string.Empty;
            string fallbackDesc = artefact.BaseData != null ? artefact.BaseData.ItemDescription : string.Empty;

            LocalizedString nameLoc = SyncSingleEntryToTable(
                table,
                sharedData,
                artefact.LocalizedItemName,
                $"{id}_Name",
                fallbackName);

            LocalizedString descLoc = SyncSingleEntryToTable(
                table,
                sharedData,
                artefact.LocalizedItemDescription,
                $"{id}_Desc",
                fallbackDesc);

            string[] fallbackNotes = artefact.StickyNoteTexts ?? System.Array.Empty<string>();
            LocalizedString[] existingLocNotes = artefact.LocalizedStickyNoteTexts ?? System.Array.Empty<LocalizedString>();
            LocalizedString[] newLocNotes = new LocalizedString[fallbackNotes.Length];

            for (int i = 0; i < fallbackNotes.Length; i++)
            {
                LocalizedString currentLoc = i < existingLocNotes.Length ? existingLocNotes[i] : null;
                newLocNotes[i] = SyncSingleEntryToTable(
                    table,
                    sharedData,
                    currentLoc,
                    $"{id}_Note_{i}",
                    fallbackNotes[i]);
            }

            artefact.EditorSetLocalizedRefs(nameLoc, descLoc, newLocNotes);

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

                        string titleKey = GetInfoTitleKey(id, s, k, info);

                        // Pass forceDefaultKey: info.UseSharedTitleKey so old duplicate keys
                        // automatically migrate to the shared InfoLabel_* key
                        LocalizedString infoTitleLoc = SyncSingleEntryToTable(
                            table,
                            sharedData,
                            info.LocalizedTitle,
                            titleKey,
                            info.Title,
                            forceDefaultKey: info.UseSharedTitleKey);

                        LocalizedString infoDescLoc = SyncSingleEntryToTable(
                            table,
                            sharedData,
                            info.LocalizedDescription,
                            $"{id}_Sec_{s}_Info_{k}_Desc",
                            info.Description);

                        info.EditorSetLocalizedRefs(infoTitleLoc, infoDescLoc);
                    }
                }
            }

            EditorUtility.SetDirty(artefact);
            updatedCount++;
        }

        EditorUtility.SetDirty(sharedData);
        EditorUtility.SetDirty(table);
        AssetDatabase.SaveAssets();

        Debug.Log($"[Localization Sync] Pushed fallback texts & auto-assigned keys for {updatedCount} artefacts into '{table.name}'.");
    }

    private LocalizedString SyncSingleEntryToTable(
        StringTable table,
        SharedTableData sharedData,
        LocalizedString existingRef,
        string defaultKey,
        string fallbackValue,
        bool forceDefaultKey = false)
    {
        string keyToUse = defaultKey;
        if (!forceDefaultKey &&
            existingRef != null && !existingRef.IsEmpty &&
            existingRef.TableReference.TableCollectionNameGuid == sharedData.TableCollectionNameGuid)
        {
            var existingSharedEntry = sharedData.GetEntryFromReference(existingRef.TableEntryReference);
            if (existingSharedEntry != null && !string.IsNullOrEmpty(existingSharedEntry.Key))
            {
                keyToUse = existingSharedEntry.Key;
            }
        }

        var sharedEntry = sharedData.GetEntry(keyToUse) ?? sharedData.AddKey(keyToUse);

        string safeValue = fallbackValue ?? string.Empty;
        var tableEntry = table.GetEntry(sharedEntry.Id);
        if (tableEntry == null)
        {
            table.AddEntry(sharedEntry.Id, safeValue);
        }
        else if (tableEntry.Value != safeValue)
        {
            tableEntry.Value = safeValue;
        }

        return new LocalizedString(sharedData.TableCollectionName, sharedEntry.Id);
    }

    private void PullTableToFallback(StringTable table)
    {
        SharedTableData sharedData = targetCollection.SharedData;
        var artefacts = script.GetAllArtefactDatas();
        int updatedCount = 0;

        foreach (var artefact in artefacts)
        {
            if (artefact == null) continue;

            string id = (artefact.BaseData != null && !string.IsNullOrEmpty(artefact.BaseData.Id))
                ? artefact.BaseData.Id
                : artefact.name;

            string curName = artefact.BaseData != null ? artefact.BaseData.ItemName : string.Empty;
            string curDesc = artefact.BaseData != null ? artefact.BaseData.ItemDescription : string.Empty;

            string newName = ReadEntryFromTable(table, sharedData, artefact.LocalizedItemName, $"{id}_Name", curName);
            string newDesc = ReadEntryFromTable(table, sharedData, artefact.LocalizedItemDescription, $"{id}_Desc", curDesc);

            int noteCount = Mathf.Max(
                artefact.StickyNoteTexts != null ? artefact.StickyNoteTexts.Length : 0,
                artefact.LocalizedStickyNoteTexts != null ? artefact.LocalizedStickyNoteTexts.Length : 0);

            string[] newNotes = new string[noteCount];
            for (int i = 0; i < noteCount; i++)
            {
                string currentFallback = (artefact.StickyNoteTexts != null && i < artefact.StickyNoteTexts.Length)
                    ? artefact.StickyNoteTexts[i]
                    : string.Empty;

                LocalizedString currentLoc = (artefact.LocalizedStickyNoteTexts != null && i < artefact.LocalizedStickyNoteTexts.Length)
                    ? artefact.LocalizedStickyNoteTexts[i]
                    : null;

                newNotes[i] = ReadEntryFromTable(table, sharedData, currentLoc, $"{id}_Note_{i}", currentFallback);
            }

            Undo.RecordObject(artefact, "Pull Localization Table to Fallback");
            artefact.EditorSetFallbackTexts(newName, newDesc, newNotes);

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

                        string expectedTitleKey = GetInfoTitleKey(id, s, k, info);

                        string newInfoTitle = ReadEntryFromTable(
                            table,
                            sharedData,
                            info.LocalizedTitle,
                            expectedTitleKey,
                            info.Title);

                        string newInfoDesc = ReadEntryFromTable(
                            table,
                            sharedData,
                            info.LocalizedDescription,
                            $"{id}_Sec_{s}_Info_{k}_Desc",
                            info.Description);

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

    private static string GetInfoTitleKey(string artefactId, int secIdx, int infoIdx, ArtefactInfo info)
    {
        if (info != null && info.UseSharedTitleKey && !string.IsNullOrWhiteSpace(info.Title))
        {
            var sb = new System.Text.StringBuilder();
            bool lastWasUnderscore = false;

            foreach (char c in info.Title.Trim())
            {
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
                // Punctuation like ':' or '.' is stripped cleanly
            }

            string sanitized = sb.ToString().Trim('_');
            if (!string.IsNullOrEmpty(sanitized))
            {
                return $"Artefact_Label_{sanitized}";
            }
        }

        // Fallback to per-artefact key if UseSharedTitleKey is false or Title is empty
        return $"{artefactId}_Sec_{secIdx}_Info_{infoIdx}_Title";
    }

    private void CleanOrphanedArtefactKeys()
    {
        SharedTableData sharedData = targetCollection.SharedData;
        var artefacts = script.GetAllArtefactDatas();

        // 1. Collect all valid Artefact ID prefixes & currently active entry IDs
        var artefactPrefixes = new HashSet<string>();
        var activeEntryIds = new HashSet<long>();

        void TrackRef(LocalizedString loc)
        {
            if (loc != null && !loc.IsEmpty)
            {
                var entry = sharedData.GetEntryFromReference(loc.TableEntryReference);
                if (entry != null) activeEntryIds.Add(entry.Id);
            }
        }

        foreach (var artefact in artefacts)
        {
            if (artefact == null) continue;
            string id = (artefact.BaseData != null && !string.IsNullOrEmpty(artefact.BaseData.Id))
                ? artefact.BaseData.Id
                : artefact.name;

            artefactPrefixes.Add($"{id}_");

            TrackRef(artefact.LocalizedItemName);
            TrackRef(artefact.LocalizedItemDescription);

            if (artefact.LocalizedStickyNoteTexts != null)
            {
                foreach (var noteLoc in artefact.LocalizedStickyNoteTexts)
                    TrackRef(noteLoc);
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

        // 2. Find keys that belong ONLY to Artefacts (by prefix) AND are no longer referenced
        var keysToRemove = new List<string>();
        foreach (var entry in sharedData.Entries)
        {
            if (activeEntryIds.Contains(entry.Id)) continue;

            bool isArtefactKey = entry.Key.StartsWith("Artefact_Label_", System.StringComparison.Ordinal) ||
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

        foreach (string key in keysToRemove)
        {
            targetCollection.RemoveEntry(key);
        }

        EditorUtility.SetDirty(sharedData);
        foreach (var t in targetCollection.StringTables)
            if (t != null) EditorUtility.SetDirty(t);

        AssetDatabase.SaveAssets();
        Debug.Log($"[Localization Sync] Safely removed {keysToRemove.Count} orphaned artefact keys.");
    }

    private string ReadEntryFromTable(
        StringTable table,
        SharedTableData sharedData,
        LocalizedString locRef,
        string expectedKey,
        string currentFallback)
    {
        StringTableEntry entry = null;

        if (locRef != null && !locRef.IsEmpty)
        {
            var sharedEntry = sharedData.GetEntryFromReference(locRef.TableEntryReference);
            if (sharedEntry != null)
                entry = table.GetEntry(sharedEntry.Id);
        }

        if (entry == null)
        {
            entry = table.GetEntry(expectedKey);
        }

        return (entry != null && !string.IsNullOrEmpty(entry.Value)) ? entry.Value : currentFallback;
    }
}
#endif