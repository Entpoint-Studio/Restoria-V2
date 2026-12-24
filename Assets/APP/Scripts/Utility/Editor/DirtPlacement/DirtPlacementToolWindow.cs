using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace APP.Utility.Editor.DirtPlacement
{
    /// <summary>
    /// Custom Editor tool for painting, auto-scattering, path-placing, and auditing 3D dirt chunks on artefacts.
    /// </summary>
    public class DirtPlacementToolWindow : EditorWindow
    {
        private enum ToolTab
        {
            Brush = 0,
            AutoScatter = 1,
            PathPlacer = 2,
            Audit = 3
        }

        private const string PrefsKeyPrefix = "RestoreProject_DirtPlacementTool_";

        [SerializeField] private CleaningSurface targetSurface;
        [SerializeField] private bool autoFollowSelection = true;
        [SerializeField] private DirtPlacementMode mode = DirtPlacementMode.Off;
        [SerializeField] private ToolTab activeTab = ToolTab.Brush;
        [SerializeField] private BrushSettings brush = new BrushSettings();
        [SerializeField] private ScatterSettings scatter = new ScatterSettings();
        [SerializeField] private PathSettings pathSettings = new PathSettings();

        private readonly List<GameObject> allPrefabs = new List<GameObject>();
        private readonly HashSet<string> enabledPrefabPaths = new HashSet<string>();

        private readonly List<Vector3> pathControlPoints = new List<Vector3>();
        private readonly List<Vector3> pathControlNormals = new List<Vector3>();
        private List<PathSample> cachedPathSamples = new List<PathSample>();

        private List<SurfaceSummary> auditSummaries = new List<SurfaceSummary>();
        private List<AuditIssue> auditIssues = new List<AuditIssue>();

        private Collider[] cachedTargetColliders = Array.Empty<Collider>();
        private Vector2 mainScroll;
        private Vector2 auditScroll;
        private bool isMousePainting;
        private Vector3 lastStrokePoint;
        private SurfaceHit lastHoverHit;
        private string statusMessage;
        private MessageType statusType = MessageType.Info;

        private bool stylesInitialized;
        private GUIStyle cardStyle;
        private GUIStyle headerStyle;
        private GUIStyle miniMutedStyle;
        private GUIStyle sceneHudStyle;

        private System.Random brushRng;
        private bool showPalette = true;

        [MenuItem("Tools/Dirt Placement Tool")]
        public static void ShowWindow()
        {
            DirtPlacementToolWindow window = GetWindow<DirtPlacementToolWindow>("Dirt Placement");
            window.minSize = new Vector2(360f, 480f);
            window.Show();
        }

        private void OnEnable()
        {
            LoadPrefs();
            brushRng = new System.Random(Environment.TickCount);

            RefreshPrefabPalette();
            if (targetSurface == null)
            {
                TryResolveTargetFromSelection(true);
            }
            else
            {
                RefreshTargetColliders();
            }

            RefreshAudit();

            SceneView.duringSceneGui += OnSceneGUI;
            Selection.selectionChanged += OnSelectionChanged;
            EditorApplication.hierarchyChanged += OnHierarchyChanged;
        }

        private void OnDisable()
        {
            SceneView.duringSceneGui -= OnSceneGUI;
            Selection.selectionChanged -= OnSelectionChanged;
            EditorApplication.hierarchyChanged -= OnHierarchyChanged;
            isMousePainting = false;
            SavePrefs();
        }

        private void OnDestroy()
        {
            mode = DirtPlacementMode.Off;
            SceneView.RepaintAll();
        }

        private void OnSelectionChanged()
        {
            if (!autoFollowSelection) return;
            if (TryResolveTargetFromSelection(false))
            {
                Repaint();
                SceneView.RepaintAll();
            }
        }

        private void OnHierarchyChanged()
        {
            if (targetSurface != null)
            {
                RefreshTargetColliders();
            }
            if (activeTab == ToolTab.Audit)
            {
                RefreshAudit();
            }
            Repaint();
        }

        private bool TryResolveTargetFromSelection(bool allowFallbackToFirstSurface)
        {
            CleaningSurface resolved = DirtPlacementUtility.ResolveSurfaceFromSelection();
            if (resolved == null && allowFallbackToFirstSurface)
            {
                List<CleaningSurface> all = DirtPlacementUtility.FindAllSurfacesInContext();
                if (all.Count > 0) resolved = all[0];
            }

            if (resolved != null && resolved != targetSurface)
            {
                SetTargetSurface(resolved);
                return true;
            }
            return false;
        }

        private void SetTargetSurface(CleaningSurface surface)
        {
            if (targetSurface != surface)
            {
                ClearPath();
            }
            targetSurface = surface;
            RefreshTargetColliders();
        }

        private void RefreshTargetColliders()
        {
            cachedTargetColliders = DirtPlacementUtility.GetTargetColliders(targetSurface);
        }

        private void RefreshPrefabPalette()
        {
            allPrefabs.Clear();
            allPrefabs.AddRange(DirtPlacementUtility.LoadDirtPrefabs());

            if (enabledPrefabPaths.Count == 0)
            {
                foreach (GameObject prefab in allPrefabs)
                {
                    enabledPrefabPaths.Add(AssetDatabase.GetAssetPath(prefab));
                }
            }
        }

        private List<GameObject> GetActivePrefabs()
        {
            List<GameObject> active = new List<GameObject>(allPrefabs.Count);
            foreach (GameObject prefab in allPrefabs)
            {
                if (prefab == null) continue;
                string p = AssetDatabase.GetAssetPath(prefab);
                if (enabledPrefabPaths.Contains(p))
                {
                    active.Add(prefab);
                }
            }
            return active;
        }

        private void RefreshAudit()
        {
            List<CleaningSurface> surfaces = DirtPlacementUtility.FindAllSurfacesInContext();
            DirtPlacementUtility.RunAudit(surfaces, out auditSummaries, out auditIssues);
        }

        private void EnsureStyles()
        {
            if (stylesInitialized) return;
            stylesInitialized = true;

            cardStyle = new GUIStyle(EditorStyles.helpBox)
            {
                padding = new RectOffset(8, 8, 6, 8)
            };

            headerStyle = new GUIStyle(EditorStyles.boldLabel)
            {
                fontSize = 12
            };

            miniMutedStyle = new GUIStyle(EditorStyles.miniLabel)
            {
                wordWrap = true
            };

            sceneHudStyle = new GUIStyle(EditorStyles.helpBox)
            {
                padding = new RectOffset(10, 10, 8, 8)
            };
        }

        private void OnGUI()
        {
            EnsureStyles();

            using (var scroll = new EditorGUILayout.ScrollViewScope(mainScroll))
            {
                mainScroll = scroll.scrollPosition;

                DrawTargetHeader();
                EditorGUILayout.Space(4f);

                DrawModeToolbar();
                EditorGUILayout.Space(4f);

                DrawPaletteSection();
                EditorGUILayout.Space(4f);

                DrawSubTabs();
                EditorGUILayout.Space(4f);

                if (!string.IsNullOrEmpty(statusMessage))
                {
                    EditorGUILayout.HelpBox(statusMessage, statusType);
                }
            }
        }

        private void DrawTargetHeader()
        {
            using (new EditorGUILayout.VerticalScope(cardStyle))
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    GUILayout.Label("Target Artefact", headerStyle);
                    GUILayout.FlexibleSpace();
                    string ctxLabel = PrefabStageUtility.GetCurrentPrefabStage() != null ? "Prefab Mode" : "Scene Mode";
                    GUILayout.Label(ctxLabel, EditorStyles.miniButton, GUILayout.Width(86f));
                }

                EditorGUI.BeginChangeCheck();
                CleaningSurface newTarget = (CleaningSurface)EditorGUILayout.ObjectField(
                    "CleaningSurface",
                    targetSurface,
                    typeof(CleaningSurface),
                    true);
                if (EditorGUI.EndChangeCheck())
                {
                    SetTargetSurface(newTarget);
                }

                using (new EditorGUILayout.HorizontalScope())
                {
                    autoFollowSelection = EditorGUILayout.ToggleLeft("Auto-Follow Hierarchy Selection", autoFollowSelection);
                    if (GUILayout.Button("Use Selection", GUILayout.Width(100f)))
                    {
                        TryResolveTargetFromSelection(false);
                        RefreshTargetColliders();
                    }
                }

                if (targetSurface != null)
                {
                    List<CleaningChunk> chunks = DirtPlacementUtility.GetSurfaceChunks(targetSurface);
                    Vector3 lossy = targetSurface.transform.lossyScale;
                    bool isHidden = DirtPlacementUtility.IsDirtsHidden(targetSurface);

                    EditorGUILayout.LabelField(
                        $"Placed Chunks: {chunks.Count}   |   Surface Colliders: {cachedTargetColliders.Length}   |   LossyScale: ({lossy.x:0.##}, {lossy.y:0.##}, {lossy.z:0.##})",
                        miniMutedStyle);

                    using (new EditorGUILayout.HorizontalScope())
                    {
                        if (GUILayout.Button(isHidden ? "Show Dirts (Preview)" : "Hide Dirts (Preview)"))
                        {
                            DirtPlacementUtility.ToggleDirtsVisibility(targetSurface);
                            SceneView.RepaintAll();
                        }

                        if (GUILayout.Button("Select Dirts Folder", GUILayout.Width(125f)))
                        {
                            Transform dirts = DirtPlacementUtility.FindDirtsContainer(targetSurface);
                            if (dirts != null) Selection.activeTransform = dirts;
                        }

                        using (new EditorGUI.DisabledScope(chunks.Count == 0))
                        {
                            Color prev = GUI.backgroundColor;
                            GUI.backgroundColor = new Color(0.95f, 0.55f, 0.55f);
                            if (GUILayout.Button("Clear", GUILayout.Width(58f)))
                            {
                                int cleared = DirtPlacementUtility.ClearDirts(targetSurface, out int skipped);
                                statusMessage = skipped > 0
                                    ? $"Cleared {cleared} chunk(s). Skipped {skipped} chunk(s) baked inside prefab asset (open Prefab Mode to remove them)."
                                    : $"Cleared {cleared} chunk(s) on {targetSurface.name}.";
                                statusType = skipped > 0 ? MessageType.Warning : MessageType.Info;
                                RefreshAudit();
                            }
                            GUI.backgroundColor = prev;
                        }
                    }

                    if (cachedTargetColliders.Length == 0)
                    {
                        EditorGUILayout.HelpBox(
                            "No enabled non-trigger Collider found under this CleaningSurface. Add a MeshCollider so rays can hit it.",
                            MessageType.Warning);
                    }
                }
                else
                {
                    EditorGUILayout.HelpBox(
                        "Select an artefact with a CleaningSurface component in the Hierarchy or Prefab Stage.",
                        MessageType.Info);
                }
            }
        }

        private void DrawModeToolbar()
        {
            using (new EditorGUILayout.VerticalScope(cardStyle))
            {
                GUILayout.Label("Scene View Placement Mode", headerStyle);
                string[] modeNames = { "Off (Navigate)", "Surface Brush", "Crevice Path" };

                EditorGUI.BeginChangeCheck();
                int nextMode = GUILayout.Toolbar((int)mode, modeNames, GUILayout.Height(26f));
                if (EditorGUI.EndChangeCheck())
                {
                    mode = (DirtPlacementMode)nextMode;
                    if (mode == DirtPlacementMode.SurfaceBrush && activeTab == ToolTab.PathPlacer)
                    {
                        activeTab = ToolTab.Brush;
                    }
                    else if (mode == DirtPlacementMode.PathPlacer)
                    {
                        activeTab = ToolTab.PathPlacer;
                    }
                    SceneView.RepaintAll();
                }

                if (mode == DirtPlacementMode.SurfaceBrush)
                {
                    EditorGUILayout.HelpBox(
                        "LMB Click/Drag: Paint   |   Shift + LMB: Erase   |   [ / ] or Shift+Scroll: World Size   |   Alt+LMB: Orbit   |   Esc: Off",
                        MessageType.None);
                }
                else if (mode == DirtPlacementMode.PathPlacer)
                {
                    EditorGUILayout.HelpBox(
                        "LMB Click: Add seam waypoint   |   Enter: Stamp Path   |   Backspace: Undo point   |   Esc: Off",
                        MessageType.None);
                }
            }
        }

        private void DrawPaletteSection()
        {
            using (new EditorGUILayout.VerticalScope(cardStyle))
            {
                int enabledCount = enabledPrefabPaths.Count;
                using (new EditorGUILayout.HorizontalScope())
                {
                    showPalette = EditorGUILayout.Foldout(showPalette, $"Dirt Prefab Palette ({enabledCount}/{allPrefabs.Count} active)", true);
                    if (GUILayout.Button("All", EditorStyles.miniButtonLeft, GUILayout.Width(36f)))
                    {
                        SetPrefabFilter(_ => true);
                    }
                    if (GUILayout.Button("Only B", EditorStyles.miniButtonMid, GUILayout.Width(48f)))
                    {
                        SetPrefabFilter(p => p.name.EndsWith("B", StringComparison.OrdinalIgnoreCase));
                    }
                    if (GUILayout.Button("Only F", EditorStyles.miniButtonMid, GUILayout.Width(48f)))
                    {
                        SetPrefabFilter(p => p.name.EndsWith("F", StringComparison.OrdinalIgnoreCase));
                    }
                    if (GUILayout.Button("Reload", EditorStyles.miniButtonRight, GUILayout.Width(52f)))
                    {
                        RefreshPrefabPalette();
                    }
                }

                if (!showPalette) return;

                if (allPrefabs.Count == 0)
                {
                    EditorGUILayout.HelpBox(
                        $"No CleaningChunk prefabs found in '{DirtPlacementUtility.DirtPrefabsFolder}'.",
                        MessageType.Warning);
                    return;
                }

                int cols = Mathf.Max(3, Mathf.FloorToInt((EditorGUIUtility.currentViewWidth - 46f) / 76f));
                int idx = 0;
                while (idx < allPrefabs.Count)
                {
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        for (int c = 0; c < cols; c++)
                        {
                            if (idx >= allPrefabs.Count)
                            {
                                GUILayout.FlexibleSpace();
                                continue;
                            }

                            GameObject prefab = allPrefabs[idx++];
                            string assetPath = AssetDatabase.GetAssetPath(prefab);
                            bool isOn = enabledPrefabPaths.Contains(assetPath);

                            Texture2D preview = AssetPreview.GetAssetPreview(prefab);
                            if (preview == null)
                            {
                                if (AssetPreview.IsLoadingAssetPreview(prefab.GetEntityId()) && Event.current.type == EventType.Repaint)
                                {
                                    Repaint();
                                }
                                preview = AssetPreview.GetMiniThumbnail(prefab);
                            }
                            GUIContent btnContent = new GUIContent($" {prefab.name}", preview, prefab.name);

                            Color prevBg = GUI.backgroundColor;
                            GUI.backgroundColor = isOn ? new Color(0.65f, 0.92f, 0.68f) : new Color(0.75f, 0.75f, 0.75f);
                            bool nextOn = GUILayout.Toggle(isOn, btnContent, "Button", GUILayout.Height(30f), GUILayout.MinWidth(68f));
                            GUI.backgroundColor = prevBg;

                            if (nextOn != isOn)
                            {
                                if (nextOn) enabledPrefabPaths.Add(assetPath);
                                else enabledPrefabPaths.Remove(assetPath);
                            }
                        }
                    }
                }
            }
        }

        private void SetPrefabFilter(Func<GameObject, bool> predicate)
        {
            enabledPrefabPaths.Clear();
            foreach (GameObject prefab in allPrefabs)
            {
                if (prefab != null && predicate(prefab))
                {
                    enabledPrefabPaths.Add(AssetDatabase.GetAssetPath(prefab));
                }
            }
        }

        private void DrawSubTabs()
        {
            string[] tabLabels = { "Brush & Size", "Auto-Scatter", "Crevice Path", $"Audit ({auditIssues.Count})" };
            int nextTab = GUILayout.Toolbar((int)activeTab, tabLabels, GUILayout.Height(24f));
            if (nextTab != (int)activeTab)
            {
                activeTab = (ToolTab)nextTab;
                if (activeTab == ToolTab.Audit)
                {
                    RefreshAudit();
                }
            }

            EditorGUILayout.Space(4f);

            switch (activeTab)
            {
                case ToolTab.Brush:
                    DrawCommonPlacementSettings();
                    break;
                case ToolTab.AutoScatter:
                    DrawCommonPlacementSettings();
                    EditorGUILayout.Space(4f);
                    DrawAutoScatterSection();
                    break;
                case ToolTab.PathPlacer:
                    DrawCommonPlacementSettings();
                    EditorGUILayout.Space(4f);
                    DrawPathPlacerSection();
                    break;
                case ToolTab.Audit:
                    DrawAuditSection();
                    break;
            }
        }

        private void DrawCommonPlacementSettings()
        {
            using (new EditorGUILayout.VerticalScope(cardStyle))
            {
                GUILayout.Label("World-Scale & Surface Alignment", headerStyle);

                using (new EditorGUILayout.HorizontalScope())
                {
                    GUILayout.Label("Size Presets:", GUILayout.Width(82f));
                    if (GUILayout.Button("Fine (Shafts)", EditorStyles.miniButtonLeft))
                    {
                        brush.minWorldScale = 0.14f;
                        brush.maxWorldScale = 0.24f;
                        brush.minSpacing = 0.045f;
                    }
                    if (GUILayout.Button("Standard", EditorStyles.miniButtonMid))
                    {
                        brush.minWorldScale = 0.28f;
                        brush.maxWorldScale = 0.45f;
                        brush.minSpacing = 0.08f;
                    }
                    if (GUILayout.Button("Chunky", EditorStyles.miniButtonRight))
                    {
                        brush.minWorldScale = 0.45f;
                        brush.maxWorldScale = 0.65f;
                        brush.minSpacing = 0.13f;
                    }
                }

                EditorGUILayout.Space(2f);

                EditorGUILayout.MinMaxSlider(
                    new GUIContent("World Scale Range", "Compensated automatically against parent lossyScale (works identically at 1x, 15x, or 80x)."),
                    ref brush.minWorldScale,
                    ref brush.maxWorldScale,
                    0.05f,
                    1.25f);

                using (new EditorGUILayout.HorizontalScope())
                {
                    brush.minWorldScale = Mathf.Clamp(EditorGUILayout.FloatField("Min World", brush.minWorldScale), 0.03f, 2f);
                    brush.maxWorldScale = Mathf.Clamp(EditorGUILayout.FloatField("Max World", brush.maxWorldScale), brush.minWorldScale, 2.5f);
                }

                brush.minSpacing = EditorGUILayout.Slider(new GUIContent("Min Spacing (m)", "Minimum distance between chunk centers during stroke/scatter."), brush.minSpacing, 0.01f, 0.5f);
                brush.eraseRadius = EditorGUILayout.Slider(new GUIContent("Erase Radius (m)", "Radius erased when holding Shift+Click."), brush.eraseRadius, 0.03f, 0.6f);
                brush.embedDepth = EditorGUILayout.Slider(new GUIContent("Embed Depth (m)", "Pushes chunk slightly into surface along -normal to avoid floating corners."), brush.embedDepth, -0.01f, 0.02f);

                brush.outwardAxis = (OutwardAxis)EditorGUILayout.EnumPopup(
                    new GUIContent("Prefab Outward Axis", "PositiveY matches Assets/APP/Prefabs/Dirts/ prefabs."),
                    brush.outwardAxis);
                brush.curvatureFit = EditorGUILayout.Toggle(
                    new GUIContent("Curvature Fit (4-Ray)", "Samples 4 neighbor rays around cursor to seat chunks smoothly on tight cylinders."),
                    brush.curvatureFit);

                brush.randomRoll = EditorGUILayout.Toggle("Random Roll (0-360°)", brush.randomRoll);
                if (!brush.randomRoll)
                {
                    brush.fixedRollAngle = EditorGUILayout.Slider("Fixed Roll Angle", brush.fixedRollAngle, 0f, 360f);
                    brush.alignToStroke = EditorGUILayout.Toggle("Align To Stroke", brush.alignToStroke);
                }

                brush.maxTiltJitterDeg = EditorGUILayout.Slider("Tilt Jitter (°)", brush.maxTiltJitterDeg, 0f, 18f);

                EditorGUILayout.Space(4f);
                EditorGUILayout.LabelField("Surface Bending (Option 1)", EditorStyles.boldLabel);
                brush.autoConformOnPlace = EditorGUILayout.Toggle(
                    new GUIContent("Auto-Conform on Place", "Bends each dirt chunk's vertices onto curved surfaces when painting, scattering, or stamping."),
                    brush.autoConformOnPlace);
                brush.conformEmbed = EditorGUILayout.Slider(
                    new GUIContent("Conform Embed (m)", "Pushes the bent rim slightly into the surface to prevent hairline gaps."),
                    brush.conformEmbed,
                    0f,
                    0.012f);
                brush.conformNormalFollow = EditorGUILayout.Slider(
                    new GUIContent("Curvature Follow", "Blends upper dome thickness along local curved surface normals."),
                    brush.conformNormalFollow,
                    0f,
                    0.65f);

                if (targetSurface != null)
                {
                    List<CleaningChunk> surfaceChunks = DirtPlacementUtility.GetSurfaceChunks(targetSurface);
                    bool canConform = surfaceChunks.Count > 0 && cachedTargetColliders.Length > 0;
                    EditorGUILayout.Space(2f);
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        using (new EditorGUI.DisabledScope(!canConform))
                        {
                            if (GUILayout.Button($"Conform All ({surfaceChunks.Count})", GUILayout.Height(24f)))
                            {
                                int count = DirtPlacementUtility.ConformChunksBatch(targetSurface, surfaceChunks, brush);
                                statusMessage = $"Conformed {count} chunk(s) onto '{targetSurface.name}'.";
                                statusType = count > 0 ? MessageType.Info : MessageType.Warning;
                                RefreshAuditIfOpen();
                                SceneView.RepaintAll();
                            }
                        }
                        using (new EditorGUI.DisabledScope(surfaceChunks.Count == 0))
                        {
                            if (GUILayout.Button("Reset All to Prefab", GUILayout.Height(24f), GUILayout.Width(135f)))
                            {
                                int count = DirtPlacementUtility.ResetChunksToPrefabMesh(surfaceChunks);
                                statusMessage = $"Reset {count} chunk(s) to original prefab mesh.";
                                statusType = MessageType.Info;
                                RefreshAuditIfOpen();
                                SceneView.RepaintAll();
                            }
                        }
                    }
                }

                if (targetSurface != null && Selection.gameObjects != null && Selection.gameObjects.Any(go => go.GetComponent<CleaningChunk>() != null))
                {
                    EditorGUILayout.Space(4f);
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        if (GUILayout.Button("Rescale Selected"))
                        {
                            RescaleSelectedChunks();
                        }
                        if (GUILayout.Button("Conform Selected"))
                        {
                            List<CleaningChunk> sel = Selection.gameObjects
                                .Select(go => go.GetComponent<CleaningChunk>())
                                .Where(c => c != null)
                                .ToList();
                            int count = DirtPlacementUtility.ConformChunksBatch(targetSurface, sel, brush);
                            statusMessage = $"Conformed {count} selected chunk(s) onto '{targetSurface.name}'.";
                            statusType = count > 0 ? MessageType.Info : MessageType.Warning;
                            RefreshAuditIfOpen();
                            SceneView.RepaintAll();
                        }
                        if (GUILayout.Button("Reset Selected"))
                        {
                            List<CleaningChunk> sel = Selection.gameObjects
                                .Select(go => go.GetComponent<CleaningChunk>())
                                .Where(c => c != null)
                                .ToList();
                            int count = DirtPlacementUtility.ResetChunksToPrefabMesh(sel);
                            statusMessage = $"Reset {count} selected chunk(s) to prefab mesh.";
                            statusType = MessageType.Info;
                            RefreshAuditIfOpen();
                            SceneView.RepaintAll();
                        }
                    }
                }
            }
        }

        private void RescaleSelectedChunks()
        {
            List<CleaningChunk> selectedChunks = Selection.gameObjects
                .Select(go => go.GetComponent<CleaningChunk>())
                .Where(c => c != null)
                .ToList();

            if (selectedChunks.Count == 0) return;

            Undo.IncrementCurrentGroup();
            int group = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Rescale Selected Dirts");

            foreach (CleaningChunk chunk in selectedChunks)
            {
                Undo.RecordObject(chunk.transform, "Rescale Dirt Chunk");
                float targetWorld = Mathf.Lerp(brush.minWorldScale, brush.maxWorldScale, (float)brushRng.NextDouble());
                float local = DirtPlacementUtility.ComputeLocalUniformScale(chunk.transform.parent, targetWorld);
                chunk.transform.localScale = Vector3.one * local;
                EditorUtility.SetDirty(chunk.transform);
            }

            Undo.CollapseUndoOperations(group);
            statusMessage = $"Rescaled {selectedChunks.Count} selected chunk(s) to world scale {brush.minWorldScale:0.##}–{brush.maxWorldScale:0.##}.";
            statusType = MessageType.Info;
        }

        private void DrawAutoScatterSection()
        {
            using (new EditorGUILayout.VerticalScope(cardStyle))
            {
                GUILayout.Label("Smart Auto-Scatter", headerStyle);
                scatter.targetCount = EditorGUILayout.IntSlider("Target Chunk Count", scatter.targetCount, 1, 60);

                using (new EditorGUILayout.HorizontalScope())
                {
                    scatter.seed = EditorGUILayout.IntField("Random Seed", scatter.seed);
                    if (GUILayout.Button("Reroll", GUILayout.Width(64f)))
                    {
                        scatter.seed = UnityEngine.Random.Range(1, 99999);
                    }
                }

                scatter.minUpDot = EditorGUILayout.Slider(
                    new GUIContent("Slope Upward Bias", "-1 = anywhere (including underside), 0 = top & sides, 0.4 = top-facing only."),
                    scatter.minUpDot,
                    -1f,
                    0.95f);

                scatter.useMaskTexture = EditorGUILayout.Toggle(
                    new GUIContent("Filter by MaskTexture", "Only scatter chunks where CleaningSurface.maskTexture indicates dirt (ignored if isFullShader is true)."),
                    scatter.useMaskTexture);

                if (scatter.useMaskTexture)
                {
                    using (new EditorGUI.IndentLevelScope())
                    {
                        scatter.maskThreshold = EditorGUILayout.Slider("Mask Threshold", scatter.maskThreshold, 0.05f, 0.95f);
                        scatter.invertMask = EditorGUILayout.Toggle("Invert Mask", scatter.invertMask);
                    }
                }

                scatter.clearBeforeScatter = EditorGUILayout.Toggle("Clear Existing Dirts First", scatter.clearBeforeScatter);

                EditorGUILayout.Space(4f);
                List<GameObject> activePrefabs = GetActivePrefabs();
                bool canScatter = targetSurface != null && cachedTargetColliders.Length > 0 && activePrefabs.Count > 0;

                using (new EditorGUI.DisabledScope(!canScatter))
                {
                    Color prev = GUI.backgroundColor;
                    GUI.backgroundColor = new Color(0.35f, 0.78f, 0.48f);
                    if (GUILayout.Button("Generate Scatter Pass", GUILayout.Height(32f)))
                    {
                        DirtPlacementUtility.ClearMaskCache();
                        int placed = DirtPlacementUtility.GenerateAutoScatter(targetSurface, activePrefabs, brush, scatter);
                        statusMessage = $"Auto-scattered {placed} dirt chunk(s) onto '{targetSurface.name}' (Seed {scatter.seed}).";
                        statusType = placed > 0 ? MessageType.Info : MessageType.Warning;
                        RefreshAudit();
                        SceneView.RepaintAll();
                    }
                    GUI.backgroundColor = prev;
                }
            }
        }

        private void DrawPathPlacerSection()
        {
            using (new EditorGUILayout.VerticalScope(cardStyle))
            {
                GUILayout.Label("Crevice / Seam Path Placer", headerStyle);

                EditorGUI.BeginChangeCheck();
                pathSettings.stepSpacing = EditorGUILayout.Slider("Chunk Step Spacing (m)", pathSettings.stepSpacing, 0.02f, 0.4f);
                pathSettings.lateralJitter = EditorGUILayout.Slider("Lateral Jitter (m)", pathSettings.lateralJitter, 0f, 0.08f);
                pathSettings.snapSegmentsToSurface = EditorGUILayout.Toggle("Project Curve to Surface", pathSettings.snapSegmentsToSurface);
                if (EditorGUI.EndChangeCheck())
                {
                    RebuildPathSamples();
                }

                EditorGUILayout.LabelField($"Waypoints: {pathControlPoints.Count}   |   Preview Stamps: {cachedPathSamples.Count}", miniMutedStyle);

                using (new EditorGUILayout.HorizontalScope())
                {
                    if (mode != DirtPlacementMode.PathPlacer)
                    {
                        if (GUILayout.Button("Activate Path Mode"))
                        {
                            mode = DirtPlacementMode.PathPlacer;
                            SceneView.RepaintAll();
                        }
                    }

                    using (new EditorGUI.DisabledScope(pathControlPoints.Count == 0))
                    {
                        if (GUILayout.Button("Undo Waypoint"))
                        {
                            UndoLastPathWaypoint();
                        }
                        if (GUILayout.Button("Clear Path"))
                        {
                            ClearPath();
                        }
                    }
                }

                List<GameObject> activePrefabs = GetActivePrefabs();
                using (new EditorGUI.DisabledScope(cachedPathSamples.Count == 0 || targetSurface == null || activePrefabs.Count == 0))
                {
                    Color prev = GUI.backgroundColor;
                    GUI.backgroundColor = new Color(0.35f, 0.78f, 0.48f);
                    if (GUILayout.Button($"Stamp {cachedPathSamples.Count} Chunks Along Path", GUILayout.Height(30f)))
                    {
                        StampCurrentPath();
                    }
                    GUI.backgroundColor = prev;
                }
            }
        }

        private void DrawAuditSection()
        {
            Action pendingFix = null;

            using (new EditorGUILayout.VerticalScope(cardStyle))
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    GUILayout.Label("Dirt Audit & Pacing Overview", headerStyle);
                    GUILayout.FlexibleSpace();
                    if (GUILayout.Button("Rescan", GUILayout.Width(60f)))
                    {
                        RefreshAudit();
                    }
                    if (GUILayout.Button(new GUIContent("Prune Meshes", "Delete unreferenced fitted meshes from Assets/APP/Generated/FittedDirts."), GUILayout.Width(96f)))
                    {
                        int pruned = DirtPlacementUtility.CleanupUnusedFittedMeshes();
                        statusMessage = $"Removed {pruned} unused fitted mesh asset(s).";
                        statusType = MessageType.Info;
                    }
                    bool hasFixable = auditIssues.Any(i => i.fixAction != null);
                    using (new EditorGUI.DisabledScope(!hasFixable))
                    {
                        if (GUILayout.Button("Fix All", GUILayout.Width(64f)))
                        {
                            pendingFix = () =>
                            {
                                Undo.IncrementCurrentGroup();
                                int g = Undo.GetCurrentGroup();
                                Undo.SetCurrentGroupName("Fix All Dirt Issues");
                                foreach (AuditIssue issue in auditIssues)
                                {
                                    issue.fixAction?.Invoke();
                                }
                                Undo.CollapseUndoOperations(g);
                            };
                        }
                    }
                }

                if (auditSummaries.Count == 0)
                {
                    EditorGUILayout.HelpBox("No CleaningSurface components found in the current Scene / Prefab Stage.", MessageType.Info);
                }
                else
                {
                    foreach (SurfaceSummary summary in auditSummaries)
                    {
                        using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
                        {
                            if (GUILayout.Button(summary.surface.name, EditorStyles.toolbarButton, GUILayout.Width(130f)))
                            {
                                SetTargetSurface(summary.surface);
                                Selection.activeGameObject = summary.surface.gameObject;
                            }
                            GUILayout.Label($"Chunks: {summary.chunkCount}", EditorStyles.miniLabel, GUILayout.Width(72f));
                            GUILayout.Label($"Hits: {summary.totalHitBudget}", EditorStyles.miniLabel, GUILayout.Width(58f));
                            string scaleTxt = summary.chunkCount > 0
                                ? $"World: {summary.minWorldScale:0.##}–{summary.maxWorldScale:0.##}"
                                : "-";
                            GUILayout.Label(scaleTxt, EditorStyles.miniLabel);
                        }
                    }
                }

                EditorGUILayout.Space(6f);

                if (auditIssues.Count == 0)
                {
                    EditorGUILayout.HelpBox("All dirt chunks look healthy (clean parent, Dirts layer, valid Collider, surface depth).", MessageType.Info);
                }
                else
                {
                    using (var scroll = new EditorGUILayout.ScrollViewScope(auditScroll, GUILayout.MaxHeight(220f)))
                    {
                        auditScroll = scroll.scrollPosition;
                        foreach (AuditIssue issue in auditIssues)
                        {
                            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
                            {
                                EditorGUILayout.HelpBox(issue.message, issue.severity);
                                using (new EditorGUILayout.HorizontalScope())
                                {
                                    if (issue.target != null && GUILayout.Button("Select", EditorStyles.miniButton, GUILayout.Width(60f)))
                                    {
                                        Selection.activeGameObject = issue.target;
                                        EditorGUIUtility.PingObject(issue.target);
                                    }

                                    GUILayout.FlexibleSpace();

                                    if (issue.fixAction != null && !string.IsNullOrEmpty(issue.fixLabel))
                                    {
                                        if (GUILayout.Button(issue.fixLabel, EditorStyles.miniButton, GUILayout.Width(130f)))
                                        {
                                            pendingFix = issue.fixAction;
                                        }
                                    }
                                }
                            }
                        }
                    }
                }
            }

            if (pendingFix != null)
            {
                pendingFix.Invoke();
                RefreshAudit();
                Repaint();
                SceneView.RepaintAll();
            }
        }

        private void OnSceneGUI(SceneView sceneView)
        {
            if (mode == DirtPlacementMode.Off || targetSurface == null) return;

            Event e = Event.current;
            if (e.type == EventType.MouseLeaveWindow)
            {
                isMousePainting = false;
                lastHoverHit = default;
                return;
            }

            // Keyboard shortcuts while tool mode is active.
            if (e.type == EventType.KeyDown)
            {
                if (e.keyCode == KeyCode.Escape)
                {
                    mode = DirtPlacementMode.Off;
                    isMousePainting = false;
                    e.Use();
                    Repaint();
                    SceneView.RepaintAll();
                    return;
                }

                if (e.keyCode == KeyCode.LeftBracket)
                {
                    AdjustBrushWorldScale(0.86f);
                    e.Use();
                    Repaint();
                    return;
                }

                if (e.keyCode == KeyCode.RightBracket)
                {
                    AdjustBrushWorldScale(1.16f);
                    e.Use();
                    Repaint();
                    return;
                }

                if (mode == DirtPlacementMode.PathPlacer)
                {
                    if (e.keyCode == KeyCode.Return || e.keyCode == KeyCode.KeypadEnter)
                    {
                        StampCurrentPath();
                        e.Use();
                        Repaint();
                        return;
                    }

                    if (e.keyCode == KeyCode.Backspace)
                    {
                        UndoLastPathWaypoint();
                        e.Use();
                        Repaint();
                        return;
                    }
                }
            }

            if (e.shift && e.type == EventType.ScrollWheel)
            {
                float factor = e.delta.y > 0f ? 0.90f : 1.11f;
                AdjustBrushWorldScale(factor);
                e.Use();
                Repaint();
                return;
            }

            float midScale = 0.5f * (brush.minWorldScale + brush.maxWorldScale);
            Ray ray = HandleUtility.GUIPointToWorldRay(e.mousePosition);

            if (e.type == EventType.MouseMove || e.type == EventType.MouseDown || e.type == EventType.MouseDrag)
            {
                DirtPlacementUtility.SampleSurfaceWithCurvatureFit(
                    ray,
                    cachedTargetColliders,
                    midScale,
                    brush.curvatureFit,
                    out lastHoverHit);

                if (e.type == EventType.MouseMove)
                {
                    sceneView.Repaint();
                }
            }

            if (!e.alt && e.type == EventType.Layout)
            {
                HandleUtility.AddDefaultControl(GUIUtility.GetControlID(FocusType.Passive));
            }

            if (!e.alt && e.button == 0)
            {
                if (mode == DirtPlacementMode.SurfaceBrush)
                {
                    HandleSurfaceBrushInput(e);
                }
                else if (mode == DirtPlacementMode.PathPlacer)
                {
                    HandlePathPlacerInput(e);
                }
            }

            if (e.type == EventType.Repaint)
            {
                DrawScenePreviewGizmos(midScale, e.shift);
            }

            DrawSceneHudOverlay(sceneView, e.shift);
        }

        private void HandleSurfaceBrushInput(Event e)
        {
            List<GameObject> activePrefabs = GetActivePrefabs();
            if (!e.shift && activePrefabs.Count == 0)
            {
                if (e.type == EventType.MouseDown)
                {
                    statusMessage = "Select at least one Dirt prefab in the Palette before painting.";
                    statusType = MessageType.Warning;
                    Repaint();
                    e.Use();
                }
                return;
            }

            if (e.type == EventType.MouseDown)
            {
                isMousePainting = true;
                if (lastHoverHit.hasHit)
                {
                    if (e.shift)
                    {
                        Transform dirts = DirtPlacementUtility.FindDirtsContainer(targetSurface);
                        DirtPlacementUtility.EraseChunksInRadius(dirts, lastHoverHit.point, brush.eraseRadius, out int skipped);
                        if (skipped > 0)
                        {
                            statusMessage = $"Skipped {skipped} prefab-baked chunk(s); open Prefab Mode to delete them.";
                            statusType = MessageType.Warning;
                        }
                    }
                    else
                    {
                        Transform dirts = DirtPlacementUtility.GetOrCreateDirtsContainer(targetSurface);
                        lastStrokePoint = lastHoverHit.point;
                        if (!DirtPlacementUtility.HasNearbyChunk(dirts, lastHoverHit.point, brush.minSpacing * 0.45f))
                        {
                            GameObject prefab = activePrefabs[brushRng.Next(activePrefabs.Count)];
                            DirtPlacementUtility.PlaceDirtPrefab(
                                prefab,
                                dirts,
                                lastHoverHit.point,
                                lastHoverHit.normal,
                                brush,
                                brushRng,
                                null,
                                cachedTargetColliders,
                                false);
                        }
                    }
                    RefreshAuditIfOpen();
                    Repaint();
                }
                e.Use();
            }
            else if (e.type == EventType.MouseDrag && isMousePainting)
            {
                if (lastHoverHit.hasHit)
                {
                    if (e.shift)
                    {
                        Transform dirts = DirtPlacementUtility.FindDirtsContainer(targetSurface);
                        DirtPlacementUtility.EraseChunksInRadius(dirts, lastHoverHit.point, brush.eraseRadius, out int skipped);
                        if (skipped > 0)
                        {
                            statusMessage = $"Skipped {skipped} prefab-baked chunk(s); open Prefab Mode to delete them.";
                            statusType = MessageType.Warning;
                        }
                        Repaint();
                    }
                    else
                    {
                        Vector3 delta = lastHoverHit.point - lastStrokePoint;
                        if (delta.magnitude >= brush.minSpacing)
                        {
                            Transform dirts = DirtPlacementUtility.GetOrCreateDirtsContainer(targetSurface);
                            if (!DirtPlacementUtility.HasNearbyChunk(dirts, lastHoverHit.point, brush.minSpacing * 0.7f))
                            {
                                GameObject prefab = activePrefabs[brushRng.Next(activePrefabs.Count)];
                                DirtPlacementUtility.PlaceDirtPrefab(
                                    prefab,
                                    dirts,
                                    lastHoverHit.point,
                                    lastHoverHit.normal,
                                    brush,
                                    brushRng,
                                    delta,
                                    cachedTargetColliders,
                                    false);
                                lastStrokePoint = lastHoverHit.point;
                                Repaint();
                            }
                        }
                    }
                }
                e.Use();
            }
            else if (e.type == EventType.MouseUp && isMousePainting)
            {
                isMousePainting = false;
                if (brush.autoConformOnPlace)
                {
                    AssetDatabase.SaveAssets();
                }
                RefreshAuditIfOpen();
                e.Use();
            }
        }

        private void HandlePathPlacerInput(Event e)
        {
            if (e.type == EventType.MouseDown && lastHoverHit.hasHit)
            {
                pathControlPoints.Add(lastHoverHit.point);
                pathControlNormals.Add(lastHoverHit.normal);
                RebuildPathSamples();
                Repaint();
                e.Use();
            }
        }

        private void DrawScenePreviewGizmos(float midWorldScale, bool shiftHeld)
        {
            if (mode == DirtPlacementMode.SurfaceBrush && lastHoverHit.hasHit)
            {
                if (shiftHeld)
                {
                    Handles.color = new Color(1f, 0.3f, 0.3f, 0.9f);
                    Handles.DrawWireDisc(lastHoverHit.point, lastHoverHit.normal, brush.eraseRadius);
                    Handles.color = new Color(1f, 0.3f, 0.3f, 0.15f);
                    Handles.DrawSolidDisc(lastHoverHit.point, lastHoverHit.normal, brush.eraseRadius);
                }
                else
                {
                    // Dirt_1B..6F FBX meshes have ~0.25m half-width at scale 1.0 after cm->m import.
                    float previewRadius = Mathf.Max(midWorldScale * 0.24f, 0.01f);
                    Handles.color = new Color(0.35f, 0.95f, 0.55f, 0.95f);
                    Handles.DrawWireDisc(lastHoverHit.point, lastHoverHit.normal, previewRadius);
                    Handles.DrawLine(lastHoverHit.point, lastHoverHit.point + lastHoverHit.normal * (previewRadius * 1.4f));

                    Handles.color = new Color(1f, 0.85f, 0.3f, 0.45f);
                    Handles.DrawWireDisc(lastHoverHit.point, lastHoverHit.normal, brush.minSpacing * 0.5f);
                }
            }
            else if (mode == DirtPlacementMode.PathPlacer)
            {
                if (lastHoverHit.hasHit)
                {
                    Handles.color = new Color(0.35f, 0.8f, 1f, 0.95f);
                    Handles.DrawWireDisc(lastHoverHit.point, lastHoverHit.normal, midWorldScale * 0.20f);
                }

                if (pathControlPoints.Count >= 2)
                {
                    Handles.color = new Color(0.25f, 0.85f, 1f, 0.9f);
                    Handles.DrawAAPolyLine(3f, pathControlPoints.ToArray());
                }

                for (int i = 0; i < pathControlPoints.Count; i++)
                {
                    Handles.color = i == 0 ? Color.green : Color.cyan;
                    Handles.SphereHandleCap(0, pathControlPoints[i], Quaternion.identity, 0.016f, EventType.Repaint);
                }

                Handles.color = new Color(1f, 0.8f, 0.25f, 0.85f);
                float sampleRadius = Mathf.Max(midWorldScale * 0.22f, 0.01f);
                foreach (PathSample sample in cachedPathSamples)
                {
                    if (!sample.valid) continue;
                    Handles.DrawWireDisc(sample.point, sample.normal, sampleRadius);
                }
            }
        }

        private void DrawSceneHudOverlay(SceneView sceneView, bool shiftHeld)
        {
            Handles.BeginGUI();

            float y = Mathf.Max(42f, sceneView.position.height - 96f);
            Rect areaRect = new Rect(12f, y, 360f, 64f);
            GUILayout.BeginArea(areaRect, sceneHudStyle);

            string title = mode == DirtPlacementMode.SurfaceBrush
                ? (shiftHeld ? "DIRT BRUSH [ERASE MODE]" : "DIRT BRUSH [PAINT MODE]")
                : $"CREVICE PATH ({pathControlPoints.Count} pts → {cachedPathSamples.Count} stamps)";

            GUILayout.Label($"{title}  —  {targetSurface.name}", EditorStyles.boldLabel);
            GUILayout.Label($"World Size: {brush.minWorldScale:0.##}–{brush.maxWorldScale:0.##}  |  Shift+Click: Erase  |  [ / ]: Size  |  Esc: Exit", EditorStyles.miniLabel);

            GUILayout.EndArea();
            Handles.EndGUI();
        }

        private void AdjustBrushWorldScale(float factor)
        {
            brush.minWorldScale = Mathf.Clamp(brush.minWorldScale * factor, 0.03f, 1.5f);
            brush.maxWorldScale = Mathf.Clamp(brush.maxWorldScale * factor, brush.minWorldScale, 2.0f);
            brush.minSpacing = Mathf.Clamp(brush.minSpacing * factor, 0.015f, 0.6f);
        }

        private void RebuildPathSamples()
        {
            cachedPathSamples = DirtPlacementUtility.EvaluatePathSamples(
                pathControlPoints,
                pathControlNormals,
                cachedTargetColliders,
                pathSettings);
        }

        private void UndoLastPathWaypoint()
        {
            if (pathControlPoints.Count == 0) return;
            pathControlPoints.RemoveAt(pathControlPoints.Count - 1);
            pathControlNormals.RemoveAt(pathControlNormals.Count - 1);
            RebuildPathSamples();
            SceneView.RepaintAll();
        }

        private void ClearPath()
        {
            pathControlPoints.Clear();
            pathControlNormals.Clear();
            cachedPathSamples.Clear();
            SceneView.RepaintAll();
        }

        private void StampCurrentPath()
        {
            List<GameObject> activePrefabs = GetActivePrefabs();
            int placed = DirtPlacementUtility.StampPathChunks(targetSurface, cachedPathSamples, activePrefabs, brush, pathSettings);
            statusMessage = $"Stamped {placed} chunk(s) along seam path on '{targetSurface.name}'.";
            statusType = placed > 0 ? MessageType.Info : MessageType.Warning;
            ClearPath();
            RefreshAuditIfOpen();
        }

        private void RefreshAuditIfOpen()
        {
            if (activeTab == ToolTab.Audit)
            {
                RefreshAudit();
            }
        }

        private void SavePrefs()
        {
            EditorPrefs.SetInt(PrefsKeyPrefix + "OutwardAxis", (int)brush.outwardAxis);
            EditorPrefs.SetFloat(PrefsKeyPrefix + "MinScale", brush.minWorldScale);
            EditorPrefs.SetFloat(PrefsKeyPrefix + "MaxScale", brush.maxWorldScale);
            EditorPrefs.SetFloat(PrefsKeyPrefix + "MinSpacing", brush.minSpacing);
            EditorPrefs.SetFloat(PrefsKeyPrefix + "EmbedDepth", brush.embedDepth);
            EditorPrefs.SetFloat(PrefsKeyPrefix + "EraseRadius", brush.eraseRadius);
            EditorPrefs.SetBool(PrefsKeyPrefix + "CurvatureFit", brush.curvatureFit);
            EditorPrefs.SetBool(PrefsKeyPrefix + "RandomRoll", brush.randomRoll);
            EditorPrefs.SetBool(PrefsKeyPrefix + "AutoConform", brush.autoConformOnPlace);
            EditorPrefs.SetFloat(PrefsKeyPrefix + "ConformEmbed", brush.conformEmbed);
            EditorPrefs.SetFloat(PrefsKeyPrefix + "ConformNormalFollow", brush.conformNormalFollow);
            EditorPrefs.SetBool(PrefsKeyPrefix + "AutoFollow", autoFollowSelection);
        }

        private void LoadPrefs()
        {
            brush.outwardAxis = (OutwardAxis)EditorPrefs.GetInt(PrefsKeyPrefix + "OutwardAxis", (int)OutwardAxis.PositiveY);
            brush.minWorldScale = EditorPrefs.GetFloat(PrefsKeyPrefix + "MinScale", 0.28f);
            brush.maxWorldScale = EditorPrefs.GetFloat(PrefsKeyPrefix + "MaxScale", 0.45f);
            brush.minSpacing = EditorPrefs.GetFloat(PrefsKeyPrefix + "MinSpacing", 0.08f);
            brush.embedDepth = EditorPrefs.GetFloat(PrefsKeyPrefix + "EmbedDepth", 0.002f);
            brush.eraseRadius = EditorPrefs.GetFloat(PrefsKeyPrefix + "EraseRadius", 0.14f);
            brush.curvatureFit = EditorPrefs.GetBool(PrefsKeyPrefix + "CurvatureFit", true);
            brush.randomRoll = EditorPrefs.GetBool(PrefsKeyPrefix + "RandomRoll", true);
            brush.autoConformOnPlace = EditorPrefs.GetBool(PrefsKeyPrefix + "AutoConform", true);
            brush.conformEmbed = EditorPrefs.GetFloat(PrefsKeyPrefix + "ConformEmbed", 0.0025f);
            brush.conformNormalFollow = EditorPrefs.GetFloat(PrefsKeyPrefix + "ConformNormalFollow", 0.30f);
            autoFollowSelection = EditorPrefs.GetBool(PrefsKeyPrefix + "AutoFollow", true);
        }
    }
}
