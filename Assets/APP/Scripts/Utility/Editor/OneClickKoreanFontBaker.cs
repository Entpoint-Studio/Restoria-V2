using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.Localization;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;

public class OneClickKoreanFontBaker : EditorWindow
{
    [SerializeField] private List<TMP_FontAsset> koreanFallbackFonts = new List<TMP_FontAsset>();

    private const string PrefsKey = "OneClickKoreanFontBaker_FontGUIDs";

    private SerializedObject serializedObject;
    private string statusMessage = "";
    private MessageType statusType = MessageType.Info;

    [MenuItem("Tools/Bake Korean Fallback Fonts")]
    public static void ShowWindow()
    {
        var window = GetWindow<OneClickKoreanFontBaker>("Korean Fallback Baker");
        window.minSize = new Vector2(380, 300);
    }

    private void OnEnable()
    {
        serializedObject = new SerializedObject(this);
        LoadSavedFontList();
    }

    private void OnDisable()
    {
        SaveFontList();
    }

    private void OnGUI()
    {
        serializedObject.Update();

        EditorGUILayout.Space(8);
        EditorGUILayout.HelpBox(
            "Scans ALL Localization String Tables (every language) for Korean characters and bakes ONLY those Korean glyphs into your Static fallback font assets.",
            MessageType.Info);

        EditorGUILayout.Space(6);
        EditorGUI.BeginChangeCheck();
        EditorGUILayout.PropertyField(
            serializedObject.FindProperty("koreanFallbackFonts"),
            new GUIContent("Korean Fallback Fonts"),
            true);
        if (EditorGUI.EndChangeCheck())
        {
            serializedObject.ApplyModifiedProperties();
            SaveFontList();
        }

        EditorGUILayout.Space(14);

        int validCount = koreanFallbackFonts.Count(f => f != null);
        GUI.backgroundColor = validCount > 0 ? new Color(0.25f, 0.75f, 0.4f) : Color.gray;
        using (new EditorGUI.DisabledScope(validCount == 0))
        {
            if (GUILayout.Button($"BAKE KOREAN FALLBACK FONTS ({validCount})", GUILayout.Height(42)))
            {
                serializedObject.ApplyModifiedProperties();
                SaveFontList();
                BakeAll();
            }
        }
        GUI.backgroundColor = Color.white;

        if (!string.IsNullOrEmpty(statusMessage))
        {
            EditorGUILayout.Space(10);
            EditorGUILayout.HelpBox(statusMessage, statusType);
        }

        serializedObject.ApplyModifiedProperties();
    }

    private static bool IsKoreanCharacter(char c)
    {
        return (c >= '\uAC00' && c <= '\uD7A3') || // Hangul Syllables (가 - 힣)
               (c >= '\u3130' && c <= '\u318F') || // Hangul Compatibility Jamo (ㄱ - ㆎ)
               (c >= '\u1100' && c <= '\u11FF') || // Hangul Jamo
               (c >= '\uA960' && c <= '\uA97F') || // Hangul Jamo Extended-A
               (c >= '\uD7B0' && c <= '\uD7FF') || // Hangul Jamo Extended-B
               c == '\u20A9' || c == '\uFFE6';     // Korean Won currency symbols (₩)
    }

    private void BakeAll()
    {
        HashSet<char> koreanChars = new HashSet<char>();
        int tablesCount = 0;

        var collections = LocalizationEditorSettings.GetStringTableCollections();
        foreach (var col in collections)
        {
            if (col == null) continue;
            foreach (var table in col.StringTables)
            {
                if (table == null) continue;
                tablesCount++;

                foreach (var entry in table.Values)
                {
                    if (entry == null || string.IsNullOrEmpty(entry.Value)) continue;

                    foreach (char c in entry.Value)
                    {
                        if (IsKoreanCharacter(c))
                        {
                            koreanChars.Add(c);
                        }
                    }
                }
            }
        }

        if (koreanChars.Count == 0)
        {
            statusType = MessageType.Warning;
            statusMessage = $"Scanned {tablesCount} StringTable(s), but didn't find any Korean characters.";
            return;
        }

        string charactersToBake = new string(koreanChars.OrderBy(c => (int)c).ToArray());

        List<string> warnings = new List<string>();
        var bakedTargets = new List<TMP_FontAsset>();

        try
        {
            var targets = koreanFallbackFonts.Where(f => f != null).Distinct().ToList();
            for (int i = 0; i < targets.Count; i++)
            {
                TMP_FontAsset fontAsset = targets[i];
                EditorUtility.DisplayProgressBar("Baking Korean Fallback Fonts", $"Baking {fontAsset.name}...", (float)i / targets.Count);

                Font sourceFont = FindSourceFont(fontAsset);
                if (sourceFont == null)
                {
                    warnings.Add($"{fontAsset.name}: Could not find original .ttf/.otf source font. Set it to Dynamic once, assign Source Font File, then bake again.");
                    continue;
                }

                string ttfPath = AssetDatabase.GetAssetPath(sourceFont);
                if (AssetImporter.GetAtPath(ttfPath) is TrueTypeFontImporter importer && !importer.includeFontData)
                {
                    warnings.Add($"{sourceFont.name}: Enable 'Include Font Data' on this font file in the Project Inspector.");
                    continue;
                }

                BakeSingleFont(fontAsset, sourceFont, charactersToBake, warnings);
                bakedTargets.Add(fontAsset);
            }

            // Flush all dirty font & sub-texture changes to disk at once (avoids NativeFormatImporter inconsistency warnings)
            EditorUtility.DisplayProgressBar("Baking Korean Fallback Fonts", "Saving font assets...", 0.95f);
            AssetDatabase.SaveAssets();

            // Refresh live TMP components in Scene/Game views AFTER disk serialization finishes
            foreach (var fontAsset in bakedTargets)
            {
                TMPro_EventManager.ON_FONT_PROPERTY_CHANGED(true, fontAsset);
            }
        }
        finally
        {
            EditorUtility.ClearProgressBar();
        }

        if (warnings.Count == 0)
        {
            statusType = MessageType.Info;
            statusMessage = $"Done! Found {charactersToBake.Length} unique Korean character(s) across {tablesCount} StringTable(s) and baked them into {bakedTargets.Count} Static fallback font(s).\nCharacters: {charactersToBake}";
            Debug.Log($"[Korean Fallback Baker] {statusMessage}");
        }
        else
        {
            statusType = MessageType.Warning;
            statusMessage = $"Baked {bakedTargets.Count} font(s) with issues:\n• " + string.Join("\n• ", warnings);
            Debug.LogWarning($"[Korean Fallback Baker] {statusMessage}");
        }
    }

    private static void BakeSingleFont(TMP_FontAsset fontAsset, Font sourceFont, string charactersToBake, List<string> warnings)
    {
        string assetPath = AssetDatabase.GetAssetPath(fontAsset);
        int width = fontAsset.atlasWidth > 0 ? fontAsset.atlasWidth : 1024;
        int height = fontAsset.atlasHeight > 0 ? fontAsset.atlasHeight : 1024;
        int pointSize = fontAsset.faceInfo.pointSize > 0 ? Mathf.RoundToInt(fontAsset.faceInfo.pointSize) : 42;

        FontEngine.InitializeFontEngine();
        if (FontEngine.LoadFontFace(sourceFont, pointSize) == FontEngineError.Success)
            fontAsset.faceInfo = FontEngine.GetFaceInfo();

        SerializedObject so = new SerializedObject(fontAsset);
        SetProp(so, "m_AtlasPopulationMode", (int)AtlasPopulationMode.Dynamic);
        SetObjProp(so, "m_SourceFontFile", sourceFont);
        SetObjProp(so, "m_SourceFontFile_EditorRef", sourceFont);
        so.ApplyModifiedPropertiesWithoutUndo();

        // ClearFontAssetData already resets & clears atlasTextures[0] internally
        fontAsset.ClearFontAssetData(setAtlasSizeToZero: true);

        if (fontAsset.atlasTextures != null && fontAsset.atlasTextures.Length > 0 && fontAsset.atlasTextures[0] != null)
        {
            Texture2D mainAtlas = fontAsset.atlasTextures[0];
            if (mainAtlas.width != width || mainAtlas.height != height)
            {
                mainAtlas.Reinitialize(width, height, TextureFormat.Alpha8, false);
                mainAtlas.SetPixels32(new Color32[width * height]);
                mainAtlas.Apply(false, false);
            }
        }

        fontAsset.ReadFontAssetDefinition();

        bool allFit = fontAsset.TryAddCharacters(charactersToBake, out string missing, includeFontFeatures: true);
        if (!allFit && !string.IsNullOrEmpty(missing))
        {
            warnings.Add($"{fontAsset.name}: {missing.Length} char(s) didn't fit in the atlas or aren't in the .ttf ({missing})");
        }

        HashSet<Texture2D> activeAtlases = new HashSet<Texture2D>();
        if (fontAsset.atlasTextures != null)
        {
            for (int t = 0; t < fontAsset.atlasTextures.Length; t++)
            {
                Texture2D tex = fontAsset.atlasTextures[t];
                if (tex == null) continue;

                tex.name = t == 0 ? $"{fontAsset.name} Atlas" : $"{fontAsset.name} Atlas {t}";
                activeAtlases.Add(tex);

                if (!AssetDatabase.IsSubAsset(tex) && string.IsNullOrEmpty(AssetDatabase.GetAssetPath(tex)))
                    AssetDatabase.AddObjectToAsset(tex, fontAsset);

                EditorUtility.SetDirty(tex);
            }
        }

        // Remove any orphaned multi-atlas overflow sub-textures from previous bakes
        foreach (var sub in AssetDatabase.LoadAllAssetsAtPath(assetPath))
        {
            if (sub is Texture2D oldTex && !activeAtlases.Contains(oldTex))
            {
                DestroyImmediate(oldTex, allowDestroyingAssets: true);
            }
        }

        if (fontAsset.material != null && fontAsset.atlasTexture != null)
        {
            fontAsset.material.mainTexture = fontAsset.atlasTexture;
            EditorUtility.SetDirty(fontAsset.material);
        }

        // Lock back to Static & clear runtime sourceFontFile reference
        AssetDatabase.TryGetGUIDAndLocalFileIdentifier(sourceFont, out string fontGuid, out long _);
        var settings = fontAsset.creationSettings;
        settings.sourceFontFileGUID = fontGuid;
        fontAsset.creationSettings = settings;

        fontAsset.atlasPopulationMode = AtlasPopulationMode.Static;
        SerializedObject lockSo = new SerializedObject(fontAsset);
        SetProp(lockSo, "m_AtlasPopulationMode", (int)AtlasPopulationMode.Static);
        SetObjProp(lockSo, "m_SourceFontFile", null);
        SetObjProp(lockSo, "m_SourceFontFile_EditorRef", sourceFont);
        SetStrProp(lockSo, "m_SourceFontFileGUID", fontGuid);
        lockSo.ApplyModifiedPropertiesWithoutUndo();

        fontAsset.ReadFontAssetDefinition();
        EditorUtility.SetDirty(fontAsset);
    }

    private static Font FindSourceFont(TMP_FontAsset asset)
    {
        if (asset.sourceFontFile != null) return asset.sourceFontFile;

        if (!string.IsNullOrEmpty(asset.creationSettings.sourceFontFileGUID))
        {
            var f = AssetDatabase.LoadAssetAtPath<Font>(AssetDatabase.GUIDToAssetPath(asset.creationSettings.sourceFontFileGUID));
            if (f != null) return f;
        }

        var so = new SerializedObject(asset);
        var editorRef = so.FindProperty("m_SourceFontFile_EditorRef");
        if (editorRef != null && editorRef.objectReferenceValue is Font ef) return ef;

        var guidProp = so.FindProperty("m_SourceFontFileGUID");
        if (guidProp != null && !string.IsNullOrEmpty(guidProp.stringValue))
            return AssetDatabase.LoadAssetAtPath<Font>(AssetDatabase.GUIDToAssetPath(guidProp.stringValue));

        return null;
    }

    private void SaveFontList()
    {
        var guids = koreanFallbackFonts
            .Where(f => f != null)
            .Select(f => AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(f)))
            .Where(g => !string.IsNullOrEmpty(g));
        EditorPrefs.SetString(PrefsKey, string.Join(";", guids));
    }

    private void LoadSavedFontList()
    {
        if (koreanFallbackFonts.Count > 0) return;
        string raw = EditorPrefs.GetString(PrefsKey, "");
        if (string.IsNullOrEmpty(raw)) return;

        foreach (string guid in raw.Split(';'))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (!string.IsNullOrEmpty(path))
            {
                var asset = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(path);
                if (asset != null) koreanFallbackFonts.Add(asset);
            }
        }
    }

    private static void SetProp(SerializedObject so, string name, int val) { var p = so.FindProperty(name); if (p != null) p.intValue = val; }
    private static void SetStrProp(SerializedObject so, string name, string val) { var p = so.FindProperty(name); if (p != null) p.stringValue = val; }
    private static void SetObjProp(SerializedObject so, string name, UnityEngine.Object val) { var p = so.FindProperty(name); if (p != null) p.objectReferenceValue = val; }
}