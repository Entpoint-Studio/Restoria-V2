using System;
using System.Collections.Generic;
using UnityEngine;

#if UNITY_EDITOR
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;
#endif

namespace Modules.SoundSystems
{
    [CreateAssetMenu(fileName = nameof(SoundDatabase), menuName = "App/Sound System/Create Database")]
    public class SoundDatabase : ScriptableObject
    {
        [Header("Sounds")]
        [SerializeField] private List<ItemPairGroup> sounds = new List<ItemPairGroup>();

        [Header("Settings")]
        [SerializeField] private bool randomizePitchForDuplicates;
        public bool RandomizePitchForDuplicates => randomizePitchForDuplicates;

        [SerializeField] private float minPitch = 0.95f;
        public float MinPitch => minPitch;

        [SerializeField] private float maxPitch = 1.05f;
        public float MaxPitch => maxPitch;

        // Runtime O(1) caches
        private Dictionary<string, ItemPair> _stringLookup;
        private Dictionary<AudioKey, ItemPair> _enumLookup;

        private void OnEnable()
        {
            RebuildCache();
        }

        public void RebuildCache()
        {
            _stringLookup = new Dictionary<string, ItemPair>(StringComparer.Ordinal);
            _enumLookup = new Dictionary<AudioKey, ItemPair>();

            if (sounds == null) return;

            for (int i = 0; i < sounds.Count; i++)
            {
                var group = sounds[i];
                if (group?.items == null) continue;

                for (int j = 0; j < group.items.Count; j++)
                {
                    var item = group.items[j];
                    if (item == null || string.IsNullOrEmpty(item.Key)) continue;

                    _stringLookup[item.Key] = item;

                    // Prefer direct integer cast when enumId is already stored; fall back to name parse
                    if (item.EnumId != 0 && Enum.IsDefined(typeof(AudioKey), item.EnumId))
                    {
                        _enumLookup[(AudioKey)item.EnumId] = item;
                    }
                    else if (Enum.TryParse(item.Key, out AudioKey parsedKey) && parsedKey != AudioKey.None)
                    {
                        _enumLookup[parsedKey] = item;
                    }
                }
            }
        }

        public bool TryGet(AudioKey key, out ItemPair result)
        {
            if (key == AudioKey.None)
            {
                result = null;
                return false;
            }

            if (_enumLookup == null) RebuildCache();

            if (_enumLookup.TryGetValue(key, out result))
                return true;

            return TryGet(key.ToString(), out result);
        }

        public ItemPair Get(AudioKey key)
        {
            if (TryGet(key, out ItemPair result))
                return result;

            throw new KeyNotFoundException($"No audioclip with AudioKey '{key}' exists in SoundDatabase.");
        }

        public bool TryGet(string key, out ItemPair result)
        {
            if (string.IsNullOrEmpty(key))
            {
                result = null;
                return false;
            }

            if (_stringLookup == null) RebuildCache();

            return _stringLookup.TryGetValue(key, out result);
        }

        public ItemPair Get(string key)
        {
            if (TryGet(key, out ItemPair result))
                return result;

            throw new KeyNotFoundException($"No audioclip with key '{key}' exists in SoundDatabase.");
        }

        [Serializable]
        public class ItemPairGroup
        {
            public string id;
            public List<ItemPair> items = new List<ItemPair>();
        }

        [Serializable]
        public class ItemPair : IComparable<ItemPair>
        {
            [SerializeField] protected string key;
            public string Key => key;

            [SerializeField] protected AudioClip value;
            public AudioClip Value => value;

            [SerializeField] protected Audio.AudioType type;
            public Audio.AudioType Type => type;

            // Hidden persistent ID so renaming or moving this entry preserves scene/prefab references
            [SerializeField, HideInInspector] private int enumId;
            public int EnumId => enumId;

            public ItemPair(string key, AudioClip value)
            {
                this.key = key;
                this.value = value;
            }

            public int CompareTo(ItemPair other)
            {
                if (other == null) return 1;
                return string.Compare(this.key, other.key, StringComparison.Ordinal);
            }

#if UNITY_EDITOR
            public void SetKey(string newKey)
            {
                this.key = newKey;
            }

            public void SetEnumId(int id)
            {
                this.enumId = id;
            }
#endif
        }

#if UNITY_EDITOR
        private string FormatToEnumName(string input)
        {
            if (string.IsNullOrEmpty(input)) return string.Empty;

            string cleanString = Regex.Replace(input, @"[^a-zA-Z0-9]", " ");
            string[] words = cleanString.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);

            for (int i = 0; i < words.Length; i++)
            {
                string word = words[i];
                string lower = word.ToLowerInvariant();

                if (lower == "ui" || lower == "sfx" || lower == "bgm" || lower == "bg" || lower == "ost" || lower == "vo")
                {
                    words[i] = word.ToUpperInvariant();
                }
                else
                {
                    words[i] = char.ToUpperInvariant(word[0]) + word.Substring(1).ToLowerInvariant();
                }
            }

            string result = string.Join("_", words);

            if (result.Length > 0 && char.IsDigit(result[0]))
            {
                result = "_" + result;
            }

            return result;
        }

        /// <summary>
        /// Deterministic 32-bit FNV-1a hash so every machine & Unity version produces the exact same int.
        /// </summary>
        private static int ComputeStableHash32(string text)
        {
            unchecked
            {
                const uint fnvOffsetBasis = 2166136261u;
                const uint fnvPrime = 16777619u;

                uint hash = fnvOffsetBasis;
                for (int i = 0; i < text.Length; i++)
                {
                    hash ^= text[i];
                    hash *= fnvPrime;
                }

                int result = (int)hash;
                // Keep 0..10000 reserved for None (0) and legacy sequential IDs
                if (result >= 0 && result <= 10000)
                {
                    result += 10001;
                }
                return result;
            }
        }

        private static Dictionary<string, int> GetExistingCompiledEnumValues()
        {
            var existing = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (AudioKey val in Enum.GetValues(typeof(AudioKey)))
            {
                string name = val.ToString();
                if (!existing.ContainsKey(name))
                {
                    existing[name] = (int)val;
                }
            }
            return existing;
        }

        public void GenerateAudioEnum()
        {
            string folderPath = Path.GetDirectoryName(AssetDatabase.GetAssetPath(MonoScript.FromScriptableObject(this)));
            string filePath = Path.Combine(folderPath, "AudioKey.cs");

            Dictionary<string, int> compiledEnumValues = GetExistingCompiledEnumValues();

            var usedNames = new HashSet<string>(StringComparer.Ordinal) { "None" };
            var usedIds = new Dictionary<int, string> { { 0, "None" } };

            bool isModified = false;

            // Flatten valid items while formatting names first
            var validItems = new List<(ItemPair item, string safeKey, string menuPath)>();

            foreach (var group in sounds)
            {
                if (group?.items == null) continue;
                string groupFolder = string.IsNullOrWhiteSpace(group.id) ? "" : group.id.Trim();

                foreach (var item in group.items)
                {
                    if (item == null || string.IsNullOrEmpty(item.Key)) continue;

                    string safeKey = FormatToEnumName(item.Key);
                    if (string.IsNullOrEmpty(safeKey) || safeKey == "None") continue;

                    if (item.Key != safeKey)
                    {
                        item.SetKey(safeKey);
                        isModified = true;
                    }

                    if (!usedNames.Add(safeKey))
                    {
                        Debug.LogWarning($"[SoundDatabase] Duplicate key '{safeKey}' skipped during enum generation.");
                        continue;
                    }

                    string menuPath = !string.IsNullOrEmpty(groupFolder)
                        ? $"{groupFolder}/{safeKey}"
                        : (safeKey.Contains("_") ? $"{safeKey.Substring(0, safeKey.IndexOf('_'))}/{safeKey}" : safeKey);

                    validItems.Add((item, safeKey, menuPath));
                }
            }

            // Pass 1: Lock in items whose name ALREADY matches the compiled enum (protects original items when '+' duplicates an element above/below!)
            var assignedIdsByItem = new Dictionary<ItemPair, int>();
            foreach (var entry in validItems)
            {
                if (entry.item.EnumId != 0 &&
                    compiledEnumValues.TryGetValue(entry.safeKey, out int compiledId) &&
                    compiledId == entry.item.EnumId &&
                    !usedIds.ContainsKey(compiledId))
                {
                    usedIds.Add(compiledId, entry.safeKey);
                    assignedIdsByItem[entry.item] = compiledId;
                }
            }

            // Pass 2: Handle renamed items (keep their stored EnumId), first-time migrated items, and brand-new/duplicated rows
            var entriesToWrite = new List<(string key, int id, string inspectorMenu)>();
            foreach (var entry in validItems)
            {
                if (!assignedIdsByItem.TryGetValue(entry.item, out int finalId))
                {
                    if (entry.item.EnumId != 0 && !usedIds.ContainsKey(entry.item.EnumId))
                    {
                        // Renamed item: its stored EnumId isn't claimed by the original item, so keep it!
                        finalId = entry.item.EnumId;
                    }
                    else if (compiledEnumValues.TryGetValue(entry.safeKey, out int legacyId) && legacyId != 0 && !usedIds.ContainsKey(legacyId))
                    {
                        // First-time migration from legacy AudioKey.cs (captures 1..21)
                        finalId = legacyId;
                    }
                    else
                    {
                        // Brand-new entry (or Inspector '+' duplicate whose cloned EnumId was already claimed in Pass 1)
                        finalId = ComputeStableHash32(entry.safeKey);
                    }

                    if (usedIds.TryGetValue(finalId, out string collidingKey))
                    {
                        Debug.LogError($"[SoundDatabase] Enum ID collision ({finalId}) between '{entry.safeKey}' and '{collidingKey}'! Please rename '{entry.safeKey}' slightly.");
                        return;
                    }

                    usedIds.Add(finalId, entry.safeKey);
                    assignedIdsByItem[entry.item] = finalId;
                }

                if (entry.item.EnumId != finalId)
                {
                    entry.item.SetEnumId(finalId);
                    isModified = true;
                }

                entriesToWrite.Add((entry.safeKey, finalId, entry.menuPath));
            }

            using (StreamWriter sw = new StreamWriter(filePath, false, Encoding.UTF8))
            {
                sw.WriteLine("// AUTO-GENERATED FILE. DO NOT MODIFY MANUALLY.");
                sw.WriteLine("using UnityEngine;");
                sw.WriteLine();
                sw.WriteLine("namespace Modules.SoundSystems");
                sw.WriteLine("{");
                sw.WriteLine("    public enum AudioKey");
                sw.WriteLine("    {");
                sw.WriteLine("        None = 0, // Default fallback");

                foreach (var entry in entriesToWrite)
                {
                    sw.WriteLine($"        [InspectorName(\"{entry.inspectorMenu}\")]");
                    sw.WriteLine($"        {entry.key} = {entry.id},");
                }

                sw.WriteLine("    }");
                sw.WriteLine("}");
            }

            if (isModified)
            {
                EditorUtility.SetDirty(this);
                AssetDatabase.SaveAssets();
            }

            RebuildCache();
            AssetDatabase.Refresh();
            Debug.Log($"<b>AudioKey</b> enum successfully generated ({entriesToWrite.Count} keys) at: {filePath}");
        }
#endif
    }

#if UNITY_EDITOR
    [CustomEditor(typeof(SoundDatabase))]
    public class SoundDatabaseEditor : Editor
    {
        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();

            GUILayout.Space(15);

            if (GUILayout.Button("Generate Audio Enum", GUILayout.Height(35)))
            {
                SoundDatabase database = (SoundDatabase)target;
                database.GenerateAudioEnum();
            }
        }
    }
#endif
}