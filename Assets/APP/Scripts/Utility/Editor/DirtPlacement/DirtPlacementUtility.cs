using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace APP.Utility.Editor.DirtPlacement
{
    public enum OutwardAxis
    {
        PositiveY,
        PositiveZ,
        NegativeY,
        NegativeZ
    }

    public enum DirtPlacementMode
    {
        Off,
        SurfaceBrush,
        PathPlacer
    }

    public struct SurfaceHit
    {
        public bool hasHit;
        public Vector3 point;
        public Vector3 normal;
        public Vector2 uv;
        public Collider collider;
    }

    public struct PathSample
    {
        public Vector3 point;
        public Vector3 normal;
        public bool valid;
    }

    public class AuditIssue
    {
        public GameObject target;
        public CleaningSurface ownerSurface;
        public MessageType severity;
        public string message;
        public string fixLabel;
        public Action fixAction;
    }

    public class SurfaceSummary
    {
        public CleaningSurface surface;
        public int chunkCount;
        public int totalHitBudget;
        public float minWorldScale;
        public float maxWorldScale;
    }

    [Serializable]
    public class BrushSettings
    {
        public OutwardAxis outwardAxis = OutwardAxis.PositiveY;
        public float minWorldScale = 0.28f;
        public float maxWorldScale = 0.45f;
        public float minSpacing = 0.08f;
        public float embedDepth = 0.002f;
        public float eraseRadius = 0.14f;
        public bool curvatureFit = true;
        public bool randomRoll = true;
        public float fixedRollAngle = 0f;
        public float maxTiltJitterDeg = 4f;
        public bool alignToStroke = false;
        public bool autoConformOnPlace = true;
        public float conformEmbed = 0.0025f;
        public float conformNormalFollow = 0.30f;
    }

    [Serializable]
    public class ScatterSettings
    {
        public int targetCount = 16;
        public int seed = 1042;
        public float minUpDot = -0.35f;
        public bool useMaskTexture = false;
        public float maskThreshold = 0.25f;
        public bool invertMask = false;
        public bool clearBeforeScatter = false;
    }

    [Serializable]
    public class PathSettings
    {
        public float stepSpacing = 0.10f;
        public float lateralJitter = 0.015f;
        public bool snapSegmentsToSurface = true;
        public int seed = 777;
    }

    /// <summary>
    /// Shared geometry, prefab instantiation, mask sampling, scatter, and audit helpers for placing 3D dirt chunks.
    /// </summary>
    public static class DirtPlacementUtility
    {
        public const string DirtPrefabsFolder = "Assets/APP/Prefabs/Dirts";
        public const string FittedMeshesFolder = "Assets/APP/Generated/FittedDirts";
        public const string DirtsContainerName = "Dirts";
        public const string DirtsLayerName = "Dirts";

        private struct CachedMaskData
        {
            public int width;
            public int height;
            public Color32[] pixels;
        }

        private static readonly Dictionary<Texture2D, CachedMaskData> MaskCache = new Dictionary<Texture2D, CachedMaskData>();

        public static int GetDirtsLayer()
        {
            int layer = LayerMask.NameToLayer(DirtsLayerName);
            return layer >= 0 ? layer : 6;
        }

        public static void ClearMaskCache()
        {
            MaskCache.Clear();
        }

        public static List<GameObject> LoadDirtPrefabs()
        {
            List<GameObject> prefabs = new List<GameObject>();
            if (!AssetDatabase.IsValidFolder(DirtPrefabsFolder))
            {
                return prefabs;
            }

            string[] guids = AssetDatabase.FindAssets("t:Prefab", new[] { DirtPrefabsFolder });
            foreach (string guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (prefab == null) continue;
                if (prefab.GetComponentInChildren<CleaningChunk>(true) == null) continue;
                prefabs.Add(prefab);
            }

            prefabs.Sort((a, b) => EditorUtility.NaturalCompare(a.name, b.name));
            return prefabs;
        }

        public static CleaningSurface ResolveSurfaceFromSelection()
        {
            GameObject active = Selection.activeGameObject;
            if (active != null)
            {
                CleaningSurface inParent = active.GetComponentInParent<CleaningSurface>();
                if (inParent != null) return inParent;

                CleaningSurface inChild = active.GetComponentInChildren<CleaningSurface>(true);
                if (inChild != null) return inChild;
            }

            PrefabStage stage = PrefabStageUtility.GetCurrentPrefabStage();
            if (stage != null && stage.prefabContentsRoot != null)
            {
                return stage.prefabContentsRoot.GetComponentInChildren<CleaningSurface>(true);
            }

            return null;
        }

        public static List<CleaningSurface> FindAllSurfacesInContext()
        {
            PrefabStage stage = PrefabStageUtility.GetCurrentPrefabStage();
            if (stage != null && stage.prefabContentsRoot != null)
            {
                return stage.prefabContentsRoot
                    .GetComponentsInChildren<CleaningSurface>(true)
                    .Where(s => s != null)
                    .ToList();
            }

            return UnityEngine.Object
                .FindObjectsByType<CleaningSurface>(FindObjectsInactive.Include)
                .Where(s => s != null)
                .OrderBy(s => s.name, StringComparer.Ordinal)
                .ToList();
        }

        public static Collider[] GetTargetColliders(CleaningSurface surface)
        {
            if (surface == null) return Array.Empty<Collider>();

            Transform dirtsContainer = FindDirtsContainer(surface);
            Collider[] all = surface.GetComponentsInChildren<Collider>(false);
            List<Collider> valid = new List<Collider>(all.Length);

            foreach (Collider col in all)
            {
                if (col == null || !col.enabled || col.isTrigger) continue;
                if (col.GetComponentInParent<CleaningChunk>() != null) continue;
                if (dirtsContainer != null && col.transform.IsChildOf(dirtsContainer)) continue;
                valid.Add(col);
            }

            return valid.ToArray();
        }

        public static Bounds GetSurfaceWorldBounds(CleaningSurface surface)
        {
            Bounds combined = new Bounds(surface.transform.position, Vector3.one * 0.25f);
            bool initialized = false;

            Transform dirtsContainer = FindDirtsContainer(surface);
            Renderer[] renderers = surface.GetComponentsInChildren<Renderer>(false);
            foreach (Renderer r in renderers)
            {
                if (r == null || !r.enabled) continue;
                if (r.GetComponentInParent<CleaningChunk>() != null) continue;
                if (dirtsContainer != null && r.transform.IsChildOf(dirtsContainer)) continue;

                if (!initialized)
                {
                    combined = r.bounds;
                    initialized = true;
                }
                else
                {
                    combined.Encapsulate(r.bounds);
                }
            }

            if (!initialized)
            {
                Collider[] cols = GetTargetColliders(surface);
                foreach (Collider c in cols)
                {
                    if (!initialized)
                    {
                        combined = c.bounds;
                        initialized = true;
                    }
                    else
                    {
                        combined.Encapsulate(c.bounds);
                    }
                }
            }

            return combined;
        }

        public static Transform FindDirtsContainer(CleaningSurface surface)
        {
            if (surface == null) return null;

            for (int i = 0; i < surface.transform.childCount; i++)
            {
                Transform child = surface.transform.GetChild(i);
                if (string.Equals(child.name, DirtsContainerName, StringComparison.OrdinalIgnoreCase))
                {
                    return child;
                }
            }

            return null;
        }

        public static Transform GetOrCreateDirtsContainer(CleaningSurface surface)
        {
            Transform existing = FindDirtsContainer(surface);
            if (existing != null)
            {
                if (existing.gameObject.layer != GetDirtsLayer())
                {
                    Undo.RecordObject(existing.gameObject, "Set Dirts Container Layer");
                    existing.gameObject.layer = GetDirtsLayer();
                }
                return existing;
            }

            GameObject container = new GameObject(DirtsContainerName);
            container.layer = GetDirtsLayer();
            Undo.RegisterCreatedObjectUndo(container, "Create Dirts Container");
            Undo.SetTransformParent(container.transform, surface.transform, "Parent Dirts Container");
            container.transform.localPosition = Vector3.zero;
            container.transform.localRotation = Quaternion.identity;
            container.transform.localScale = Vector3.one;
            EditorUtility.SetDirty(surface.gameObject);
            return container.transform;
        }

        public static List<CleaningChunk> GetSurfaceChunks(CleaningSurface surface)
        {
            if (surface == null) return new List<CleaningChunk>();
            return surface.GetComponentsInChildren<CleaningChunk>(true).Where(c => c != null).ToList();
        }

        public static bool IsDirtsHidden(CleaningSurface surface)
        {
            Transform container = FindDirtsContainer(surface);
            if (container == null) return false;
            return SceneVisibilityManager.instance.IsHidden(container.gameObject);
        }

        public static void ToggleDirtsVisibility(CleaningSurface surface)
        {
            Transform container = FindDirtsContainer(surface);
            if (container == null) return;

            if (SceneVisibilityManager.instance.IsHidden(container.gameObject))
            {
                SceneVisibilityManager.instance.Show(container.gameObject, true);
            }
            else
            {
                SceneVisibilityManager.instance.Hide(container.gameObject, true);
            }
        }

        public static bool CanDestroyInCurrentStage(GameObject go)
        {
            if (go == null) return false;
            if (PrefabStageUtility.GetCurrentPrefabStage() != null) return true;
            return !PrefabUtility.IsPartOfAnyPrefab(go) || PrefabUtility.IsAddedGameObjectOverride(go);
        }

        public static int ClearDirts(CleaningSurface surface, out int skippedPrefabLocked)
        {
            skippedPrefabLocked = 0;
            List<CleaningChunk> chunks = GetSurfaceChunks(surface);
            if (chunks.Count == 0) return 0;

            Undo.IncrementCurrentGroup();
            int group = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Clear Surface Dirts");

            int removed = 0;
            foreach (CleaningChunk chunk in chunks)
            {
                if (chunk == null) continue;
                if (!CanDestroyInCurrentStage(chunk.gameObject))
                {
                    skippedPrefabLocked++;
                    continue;
                }
                Undo.DestroyObjectImmediate(chunk.gameObject);
                removed++;
            }

            Undo.CollapseUndoOperations(group);
            return removed;
        }

        public static bool RaycastSurface(Ray ray, Collider[] targetColliders, out RaycastHit bestHit, float maxDist = 250f)
        {
            bestHit = default;
            if (targetColliders == null || targetColliders.Length == 0) return false;

            float closestDist = float.MaxValue;
            bool anyHit = false;

            for (int i = 0; i < targetColliders.Length; i++)
            {
                Collider col = targetColliders[i];
                if (col == null || !col.enabled || col.isTrigger) continue;

                if (col.Raycast(ray, out RaycastHit hit, maxDist))
                {
                    if (hit.distance < closestDist)
                    {
                        closestDist = hit.distance;
                        bestHit = hit;
                        anyHit = true;
                    }
                }
            }

            return anyHit;
        }

        public static bool SampleSurfaceWithCurvatureFit(
            Ray centerRay,
            Collider[] targetColliders,
            float worldScale,
            bool curvatureFit,
            out SurfaceHit result)
        {
            result = default;
            if (!RaycastSurface(centerRay, targetColliders, out RaycastHit centerHit))
            {
                return false;
            }

            Vector3 finalPoint = centerHit.point;
            Vector3 finalNormal = centerHit.normal.normalized;

            if (curvatureFit && worldScale > 0.001f)
            {
                float sampleRadius = Mathf.Clamp(worldScale * 0.14f, 0.005f, 0.12f);
                BuildTangentBasis(finalNormal, out Vector3 t1, out Vector3 t2);

                Vector3 normalAccum = finalNormal * 2f;
                float weightSum = 2f;
                float pullBack = sampleRadius * 2.5f;
                float maxRecess = 0f;

                Vector3[] offsets =
                {
                    t1 * sampleRadius,
                    -t1 * sampleRadius,
                    t2 * sampleRadius,
                    -t2 * sampleRadius
                };

                for (int i = 0; i < offsets.Length; i++)
                {
                    Vector3 origin = centerHit.point + finalNormal * pullBack + offsets[i];
                    Ray sideRay = new Ray(origin, -finalNormal);
                    if (RaycastSurface(sideRay, targetColliders, out RaycastHit sideHit, pullBack * 3f))
                    {
                        if (Vector3.Dot(sideHit.normal, finalNormal) > 0.25f)
                        {
                            normalAccum += sideHit.normal;
                            weightSum += 1f;

                            float signedHeight = Vector3.Dot(sideHit.point - centerHit.point, finalNormal);
                            if (signedHeight < 0f)
                            {
                                maxRecess = Mathf.Max(maxRecess, -signedHeight);
                            }
                        }
                    }
                }

                if (weightSum > 0f)
                {
                    finalNormal = normalAccum.normalized;
                }

                float clampedRecess = Mathf.Min(maxRecess * 0.55f, sampleRadius * 0.8f);
                finalPoint -= finalNormal * clampedRecess;
            }

            result = new SurfaceHit
            {
                hasHit = true,
                point = finalPoint,
                normal = finalNormal,
                uv = centerHit.textureCoord,
                collider = centerHit.collider
            };
            return true;
        }

        public static void BuildTangentBasis(Vector3 normal, out Vector3 tangent, out Vector3 bitangent)
        {
            Vector3 refVec = Mathf.Abs(Vector3.Dot(normal, Vector3.up)) > 0.92f ? Vector3.right : Vector3.up;
            tangent = Vector3.Cross(refVec, normal).normalized;
            bitangent = Vector3.Cross(normal, tangent).normalized;
        }

        public static Vector3 AxisToVector(OutwardAxis axis)
        {
            switch (axis)
            {
                case OutwardAxis.PositiveZ: return Vector3.forward;
                case OutwardAxis.NegativeY: return Vector3.down;
                case OutwardAxis.NegativeZ: return Vector3.back;
                case OutwardAxis.PositiveY:
                default:
                    return Vector3.up;
            }
        }

        public static Quaternion ComputeChunkRotation(
            Vector3 surfaceNormal,
            OutwardAxis outwardAxis,
            float rollDeg,
            float tiltJitterDeg = 0f,
            System.Random rng = null)
        {
            Vector3 normal = surfaceNormal.sqrMagnitude > 1e-6f ? surfaceNormal.normalized : Vector3.up;
            Quaternion baseAlign = Quaternion.FromToRotation(AxisToVector(outwardAxis), normal);
            Quaternion rollRot = Quaternion.AngleAxis(rollDeg, normal);
            Quaternion result = rollRot * baseAlign;

            if (tiltJitterDeg > 0.01f && rng != null)
            {
                BuildTangentBasis(normal, out Vector3 t1, out Vector3 t2);
                float a1 = (float)(rng.NextDouble() * 2.0 - 1.0) * tiltJitterDeg;
                float a2 = (float)(rng.NextDouble() * 2.0 - 1.0) * tiltJitterDeg;
                result = Quaternion.AngleAxis(a1, t1) * Quaternion.AngleAxis(a2, t2) * result;
            }

            return result;
        }

        public static float ComputeLocalUniformScale(Transform parent, float desiredWorldScale)
        {
            Vector3 lossy = parent != null ? parent.lossyScale : Vector3.one;
            float maxAxis = Mathf.Max(Mathf.Abs(lossy.x), Mathf.Max(Mathf.Abs(lossy.y), Mathf.Abs(lossy.z)));
            if (maxAxis < 0.0001f) maxAxis = 0.0001f;
            return desiredWorldScale / maxAxis;
        }

        public static bool HasNearbyChunk(Transform dirtsContainer, Vector3 worldPos, float minWorldSpacing)
        {
            if (dirtsContainer == null || minWorldSpacing <= 0.0001f) return false;
            float sqrMin = minWorldSpacing * minWorldSpacing;

            for (int i = 0; i < dirtsContainer.childCount; i++)
            {
                Transform child = dirtsContainer.GetChild(i);
                if (!child.gameObject.activeInHierarchy) continue;
                if ((child.position - worldPos).sqrMagnitude < sqrMin)
                {
                    return true;
                }
            }

            return false;
        }

        public static GameObject PlaceDirtPrefab(
            GameObject prefabAsset,
            Transform dirtsContainer,
            Vector3 surfacePoint,
            Vector3 surfaceNormal,
            BrushSettings brush,
            System.Random rng,
            Vector3? strokeTangent = null,
            Collider[] targetColliders = null,
            bool saveFittedAssetNow = true)
        {
            if (prefabAsset == null || dirtsContainer == null) return null;

            float tScale = rng != null ? (float)rng.NextDouble() : 0.5f;
            float worldScale = Mathf.Lerp(
                Mathf.Min(brush.minWorldScale, brush.maxWorldScale),
                Mathf.Max(brush.minWorldScale, brush.maxWorldScale),
                tScale);

            float rollDeg;
            if (brush.alignToStroke && strokeTangent.HasValue)
            {
                Vector3 projected = Vector3.ProjectOnPlane(strokeTangent.Value, surfaceNormal);
                if (projected.sqrMagnitude > 1e-6f)
                {
                    Quaternion baseAlign = Quaternion.FromToRotation(AxisToVector(brush.outwardAxis), surfaceNormal.normalized);
                    Vector3 refAxis = (brush.outwardAxis == OutwardAxis.PositiveZ || brush.outwardAxis == OutwardAxis.NegativeZ)
                        ? Vector3.up
                        : Vector3.forward;
                    Vector3 baseForward = Vector3.ProjectOnPlane(baseAlign * refAxis, surfaceNormal);
                    if (baseForward.sqrMagnitude > 1e-6f)
                    {
                        float signed = Vector3.SignedAngle(baseForward.normalized, projected.normalized, surfaceNormal.normalized);
                        rollDeg = brush.fixedRollAngle + signed;
                    }
                    else
                    {
                        rollDeg = brush.fixedRollAngle;
                    }
                }
                else
                {
                    rollDeg = brush.fixedRollAngle;
                }
            }
            else if (brush.randomRoll && rng != null)
            {
                rollDeg = (float)(rng.NextDouble() * 360.0);
            }
            else
            {
                rollDeg = brush.fixedRollAngle;
            }

            Quaternion worldRot = ComputeChunkRotation(
                surfaceNormal,
                brush.outwardAxis,
                rollDeg,
                brush.maxTiltJitterDeg,
                rng);

            Vector3 finalPos = surfacePoint - surfaceNormal.normalized * brush.embedDepth;
            float localScale = ComputeLocalUniformScale(dirtsContainer, worldScale);

            GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(prefabAsset, dirtsContainer);
            if (instance == null) return null;

            Undo.RegisterCreatedObjectUndo(instance, "Place Dirt Chunk");

            int dirtsLayer = GetDirtsLayer();
            SetLayerRecursively(instance, dirtsLayer);

            instance.transform.position = finalPos;
            instance.transform.rotation = worldRot;
            instance.transform.localScale = Vector3.one * localScale;

            Collider col = instance.GetComponentInChildren<Collider>(true);
            if (col != null)
            {
                col.isTrigger = false;
                col.enabled = true;
            }

            if (brush.autoConformOnPlace && targetColliders != null && targetColliders.Length > 0)
            {
                CleaningChunk chunk = instance.GetComponent<CleaningChunk>();
                if (chunk != null)
                {
                    string ownerName = dirtsContainer.parent != null ? dirtsContainer.parent.name : "Artefact";
                    ConformChunkToSurface(chunk, targetColliders, ownerName, brush, saveFittedAssetNow);
                }
            }

            EditorUtility.SetDirty(instance);
            EditorUtility.SetDirty(dirtsContainer.gameObject);
            return instance;
        }

        public static int EraseChunksInRadius(Transform dirtsContainer, Vector3 worldPos, float radius, out int skippedPrefabLocked)
        {
            skippedPrefabLocked = 0;
            if (dirtsContainer == null) return 0;

            float sqrRadius = radius * radius;
            List<GameObject> toDelete = new List<GameObject>();

            for (int i = 0; i < dirtsContainer.childCount; i++)
            {
                Transform child = dirtsContainer.GetChild(i);
                if (child.GetComponent<CleaningChunk>() == null) continue;
                if ((child.position - worldPos).sqrMagnitude <= sqrRadius)
                {
                    if (!CanDestroyInCurrentStage(child.gameObject))
                    {
                        skippedPrefabLocked++;
                        continue;
                    }
                    toDelete.Add(child.gameObject);
                }
            }

            if (toDelete.Count == 0) return 0;

            Undo.IncrementCurrentGroup();
            int group = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Erase Dirt Chunks");

            foreach (GameObject go in toDelete)
            {
                Undo.DestroyObjectImmediate(go);
            }

            Undo.CollapseUndoOperations(group);
            return toDelete.Count;
        }

        public static void SetLayerRecursively(GameObject root, int layer)
        {
            if (root == null) return;
            root.layer = layer;
            Transform t = root.transform;
            for (int i = 0; i < t.childCount; i++)
            {
                SetLayerRecursively(t.GetChild(i).gameObject, layer);
            }
        }

        public static bool PassesSurfaceMask(CleaningSurface surface, Vector2 uv, ScatterSettings scatter)
        {
            if (!scatter.useMaskTexture || surface == null) return true;

            SerializedObject so = new SerializedObject(surface);
            SerializedProperty fullShaderProp = so.FindProperty("isFullShader");
            SerializedProperty maskTexProp = so.FindProperty("maskTexture");

            if (fullShaderProp != null && fullShaderProp.boolValue)
            {
                // Full-shader surfaces cover the entire mesh regardless of maskTexture.
                return true;
            }

            Texture2D tex = maskTexProp != null ? maskTexProp.objectReferenceValue as Texture2D : null;
            if (tex == null) return true;

            float lum = SampleMaskLuminance(tex, uv);
            float value = scatter.invertMask ? (1f - lum) : lum;
            return value >= scatter.maskThreshold;
        }

        public static float SampleMaskLuminance(Texture2D tex, Vector2 uv)
        {
            if (tex == null) return 1f;

            if (!MaskCache.TryGetValue(tex, out CachedMaskData data))
            {
                data = ExtractMaskData(tex);
                MaskCache[tex] = data;
            }

            if (data.pixels == null || data.pixels.Length == 0) return 1f;

            float u = Mathf.Repeat(uv.x, 1f);
            float v = Mathf.Repeat(uv.y, 1f);
            int px = Mathf.Clamp(Mathf.FloorToInt(u * data.width), 0, data.width - 1);
            int py = Mathf.Clamp(Mathf.FloorToInt(v * data.height), 0, data.height - 1);
            Color32 c = data.pixels[py * data.width + px];
            return (0.299f * c.r + 0.587f * c.g + 0.114f * c.b) / 255f;
        }

        private static CachedMaskData ExtractMaskData(Texture2D tex)
        {
            if (tex.isReadable)
            {
                return new CachedMaskData
                {
                    width = tex.width,
                    height = tex.height,
                    pixels = tex.GetPixels32()
                };
            }

            const int sampleSize = 256;
            RenderTexture prev = RenderTexture.active;
            RenderTexture rt = RenderTexture.GetTemporary(sampleSize, sampleSize, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
            Texture2D scratch = new Texture2D(sampleSize, sampleSize, TextureFormat.RGBA32, false, true);

            try
            {
                Graphics.Blit(tex, rt);
                RenderTexture.active = rt;
                scratch.ReadPixels(new Rect(0, 0, sampleSize, sampleSize), 0, 0);
                scratch.Apply(false, false);

                return new CachedMaskData
                {
                    width = sampleSize,
                    height = sampleSize,
                    pixels = scratch.GetPixels32()
                };
            }
            finally
            {
                RenderTexture.active = prev;
                RenderTexture.ReleaseTemporary(rt);
                UnityEngine.Object.DestroyImmediate(scratch);
            }
        }

        public static int GenerateAutoScatter(
            CleaningSurface surface,
            List<GameObject> activePrefabs,
            BrushSettings brush,
            ScatterSettings scatter)
        {
            if (surface == null || activePrefabs == null || activePrefabs.Count == 0) return 0;

            Collider[] targetColliders = GetTargetColliders(surface);
            if (targetColliders.Length == 0) return 0;

            Bounds bounds = GetSurfaceWorldBounds(surface);
            float boundingRadius = Mathf.Max(bounds.extents.magnitude * 1.6f, 0.35f);
            float rayLength = boundingRadius * 2.5f;

            Undo.IncrementCurrentGroup();
            int group = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Auto-Scatter Dirts");

            if (scatter.clearBeforeScatter)
            {
                ClearDirts(surface, out _);
            }

            Transform dirtsContainer = GetOrCreateDirtsContainer(surface);
            System.Random rng = new System.Random(scatter.seed);

            int placed = 0;
            int maxAttempts = Mathf.Max(scatter.targetCount * 35, 100);

            if (brush.autoConformOnPlace) AssetDatabase.StartAssetEditing();
            try
            {
                for (int attempt = 0; attempt < maxAttempts && placed < scatter.targetCount; attempt++)
                {
                    Vector3 outsideDir = RandomUnitVector(rng);
                    Vector3 origin = bounds.center + outsideDir * boundingRadius;

                    Vector3 jitterTarget = new Vector3(
                        bounds.center.x + ((float)rng.NextDouble() * 2f - 1f) * bounds.extents.x * 0.85f,
                        bounds.center.y + ((float)rng.NextDouble() * 2f - 1f) * bounds.extents.y * 0.85f,
                        bounds.center.z + ((float)rng.NextDouble() * 2f - 1f) * bounds.extents.z * 0.85f);

                    Ray ray = new Ray(origin, (jitterTarget - origin).normalized);
                    if (!RaycastSurface(ray, targetColliders, out RaycastHit rawHit, rayLength))
                    {
                        continue;
                    }

                    if (Vector3.Dot(rawHit.normal, Vector3.up) < scatter.minUpDot)
                    {
                        continue;
                    }

                    if (!PassesSurfaceMask(surface, rawHit.textureCoord, scatter))
                    {
                        continue;
                    }

                    float midScale = 0.5f * (brush.minWorldScale + brush.maxWorldScale);
                    if (!SampleSurfaceWithCurvatureFit(ray, targetColliders, midScale, brush.curvatureFit, out SurfaceHit fitted))
                    {
                        continue;
                    }

                    if (HasNearbyChunk(dirtsContainer, fitted.point, brush.minSpacing))
                    {
                        continue;
                    }

                    GameObject prefab = activePrefabs[rng.Next(activePrefabs.Count)];
                    if (PlaceDirtPrefab(prefab, dirtsContainer, fitted.point, fitted.normal, brush, rng, null, targetColliders, false) != null)
                    {
                        placed++;
                    }
                }
            }
            finally
            {
                if (brush.autoConformOnPlace)
                {
                    AssetDatabase.StopAssetEditing();
                    AssetDatabase.SaveAssets();
                }
            }

            Undo.CollapseUndoOperations(group);
            return placed;
        }

        public static List<PathSample> EvaluatePathSamples(
            List<Vector3> controlPoints,
            List<Vector3> controlNormals,
            Collider[] targetColliders,
            PathSettings pathSettings)
        {
            List<PathSample> samples = new List<PathSample>();
            if (controlPoints == null || controlPoints.Count == 0) return samples;

            float step = Mathf.Max(pathSettings.stepSpacing, 0.015f);
            System.Random rng = new System.Random(pathSettings.seed);

            if (controlPoints.Count == 1)
            {
                samples.Add(new PathSample
                {
                    point = controlPoints[0],
                    normal = controlNormals != null && controlNormals.Count > 0 ? controlNormals[0] : Vector3.up,
                    valid = true
                });
                return samples;
            }

            for (int seg = 0; seg < controlPoints.Count - 1; seg++)
            {
                Vector3 a = controlPoints[seg];
                Vector3 b = controlPoints[seg + 1];
                Vector3 na = controlNormals[seg];
                Vector3 nb = controlNormals[seg + 1];

                float dist = Vector3.Distance(a, b);
                int subSteps = Mathf.Max(1, Mathf.RoundToInt(dist / step));
                int startStep = seg == 0 ? 0 : 1;

                for (int s = startStep; s <= subSteps; s++)
                {
                    float t = (float)s / subSteps;
                    Vector3 p = Vector3.Lerp(a, b, t);
                    Vector3 n = Vector3.Slerp(na, nb, t).normalized;

                    Vector3 tangentDir = (b - a).normalized;
                    Vector3 lateralDir = Vector3.Cross(n, tangentDir).normalized;
                    if (lateralDir.sqrMagnitude > 1e-4f && pathSettings.lateralJitter > 0.0001f)
                    {
                        float jitter = (float)(rng.NextDouble() * 2.0 - 1.0) * pathSettings.lateralJitter;
                        p += lateralDir * jitter;
                    }

                    if (pathSettings.snapSegmentsToSurface && targetColliders != null && targetColliders.Length > 0)
                    {
                        const float lift = 0.25f;
                        Ray projRay = new Ray(p + n * lift, -n);
                        if (RaycastSurface(projRay, targetColliders, out RaycastHit hit, lift * 3f))
                        {
                            samples.Add(new PathSample
                            {
                                point = hit.point,
                                normal = hit.normal.normalized,
                                valid = true
                            });
                        }
                    }
                    else
                    {
                        samples.Add(new PathSample
                        {
                            point = p,
                            normal = n,
                            valid = true
                        });
                    }
                }
            }

            return samples;
        }

        public static int StampPathChunks(
            CleaningSurface surface,
            List<PathSample> samples,
            List<GameObject> activePrefabs,
            BrushSettings brush,
            PathSettings pathSettings)
        {
            if (surface == null || samples == null || samples.Count == 0 || activePrefabs == null || activePrefabs.Count == 0)
            {
                return 0;
            }

            Collider[] targetColliders = GetTargetColliders(surface);
            Transform dirtsContainer = GetOrCreateDirtsContainer(surface);
            System.Random rng = new System.Random(pathSettings.seed + 13);

            Undo.IncrementCurrentGroup();
            int group = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Stamp Path Dirts");

            int placed = 0;
            float midScale = 0.5f * (brush.minWorldScale + brush.maxWorldScale);

            if (brush.autoConformOnPlace) AssetDatabase.StartAssetEditing();
            try
            {
                for (int i = 0; i < samples.Count; i++)
                {
                    PathSample sample = samples[i];
                    if (!sample.valid) continue;

                    Vector3 pos = sample.point;
                    Vector3 norm = sample.normal;

                    if (brush.curvatureFit && targetColliders.Length > 0)
                    {
                        Ray ray = new Ray(pos + norm * 0.2f, -norm);
                        if (SampleSurfaceWithCurvatureFit(ray, targetColliders, midScale, true, out SurfaceHit fitted))
                        {
                            pos = fitted.point;
                            norm = fitted.normal;
                        }
                    }

                    if (HasNearbyChunk(dirtsContainer, pos, brush.minSpacing * 0.65f))
                    {
                        continue;
                    }

                    Vector3? strokeDir = null;
                    if (i + 1 < samples.Count) strokeDir = (samples[i + 1].point - sample.point);
                    else if (i > 0) strokeDir = (sample.point - samples[i - 1].point);

                    GameObject prefab = activePrefabs[rng.Next(activePrefabs.Count)];
                    if (PlaceDirtPrefab(prefab, dirtsContainer, pos, norm, brush, rng, strokeDir, targetColliders, false) != null)
                    {
                        placed++;
                    }
                }
            }
            finally
            {
                if (brush.autoConformOnPlace)
                {
                    AssetDatabase.StopAssetEditing();
                    AssetDatabase.SaveAssets();
                }
            }

            Undo.CollapseUndoOperations(group);
            return placed;
        }

        public static void RunAudit(
            List<CleaningSurface> surfacesInContext,
            out List<SurfaceSummary> summaries,
            out List<AuditIssue> issues)
        {
            summaries = new List<SurfaceSummary>();
            issues = new List<AuditIssue>();

            int dirtsLayer = GetDirtsLayer();
            PrefabStage stage = PrefabStageUtility.GetCurrentPrefabStage();

            List<CleaningChunk> allChunks;
            if (stage != null && stage.prefabContentsRoot != null)
            {
                allChunks = stage.prefabContentsRoot.GetComponentsInChildren<CleaningChunk>(true).ToList();
            }
            else
            {
                allChunks = UnityEngine.Object
                    .FindObjectsByType<CleaningChunk>(FindObjectsInactive.Include)
                    .ToList();
            }

            foreach (CleaningSurface surface in surfacesInContext)
            {
                if (surface == null) continue;

                List<CleaningChunk> chunks = GetSurfaceChunks(surface);
                float minScale = float.MaxValue;
                float maxScale = 0f;
                int hitBudget = 0;

                Collider[] surfaceColliders = GetTargetColliders(surface);

                foreach (CleaningChunk chunk in chunks)
                {
                    SerializedObject so = new SerializedObject(chunk);
                    SerializedProperty maxHitProp = so.FindProperty("maxHit");
                    hitBudget += maxHitProp != null ? maxHitProp.intValue : 3;

                    Vector3 ls = chunk.transform.lossyScale;
                    float chunkWorldScale = Mathf.Max(Mathf.Abs(ls.x), Mathf.Max(Mathf.Abs(ls.y), Mathf.Abs(ls.z)));
                    minScale = Mathf.Min(minScale, chunkWorldScale);
                    maxScale = Mathf.Max(maxScale, chunkWorldScale);

                    if (chunk.gameObject.layer != dirtsLayer)
                    {
                        CleaningChunk capturedChunk = chunk;
                        issues.Add(new AuditIssue
                        {
                            target = capturedChunk.gameObject,
                            ownerSurface = surface,
                            severity = MessageType.Warning,
                            message = $"'{capturedChunk.name}' on '{surface.name}' is not on '{DirtsLayerName}' layer ({dirtsLayer}). SurfaceDetectionService will miss it.",
                            fixLabel = "Fix Layer",
                            fixAction = () =>
                            {
                                Undo.RecordObject(capturedChunk.gameObject, "Fix Dirt Layer");
                                SetLayerRecursively(capturedChunk.gameObject, dirtsLayer);
                                EditorUtility.SetDirty(capturedChunk.gameObject);
                            }
                        });
                    }

                    Collider chunkCol = chunk.GetComponent<Collider>();
                    if (chunkCol == null || !chunkCol.enabled || chunkCol.isTrigger)
                    {
                        CleaningChunk capturedChunk = chunk;
                        issues.Add(new AuditIssue
                        {
                            target = capturedChunk.gameObject,
                            ownerSurface = surface,
                            severity = MessageType.Error,
                            message = $"'{capturedChunk.name}' on '{surface.name}' has a missing, disabled, or trigger Collider.",
                            fixLabel = chunkCol != null ? "Enable Non-Trigger" : null,
                            fixAction = chunkCol == null
                                ? null
                                : () =>
                                {
                                    Undo.RecordObject(chunkCol, "Fix Dirt Collider");
                                    chunkCol.enabled = true;
                                    chunkCol.isTrigger = false;
                                    EditorUtility.SetDirty(chunkCol);
                                }
                        });
                    }

                    if (surfaceColliders.Length > 0 && IsChunkPossiblyBuried(chunk, surfaceColliders, out Vector3 surfaceSnapPoint, out Vector3 surfaceSnapNormal))
                    {
                        CleaningChunk capturedChunk = chunk;
                        Vector3 snapPt = surfaceSnapPoint;
                        Vector3 snapN = surfaceSnapNormal;
                        issues.Add(new AuditIssue
                        {
                            target = capturedChunk.gameObject,
                            ownerSurface = surface,
                            severity = MessageType.Warning,
                            message = $"'{capturedChunk.name}' on '{surface.name}' appears buried beneath the artefact surface.",
                            fixLabel = "Pull To Surface",
                            fixAction = () =>
                            {
                                Undo.RecordObject(capturedChunk.transform, "Pull Dirt To Surface");
                                capturedChunk.transform.position = snapPt - snapN * 0.002f;
                                EditorUtility.SetDirty(capturedChunk.transform);
                            }
                        });
                    }
                }

                summaries.Add(new SurfaceSummary
                {
                    surface = surface,
                    chunkCount = chunks.Count,
                    totalHitBudget = hitBudget,
                    minWorldScale = chunks.Count > 0 ? minScale : 0f,
                    maxWorldScale = chunks.Count > 0 ? maxScale : 0f
                });
            }

            // Detect stray chunks without an ICleanSurface parent (IsCleanable() returns false).
            foreach (CleaningChunk chunk in allChunks)
            {
                if (chunk == null) continue;
                if (chunk.GetComponentInParent<ICleanSurface>() != null) continue;

                CleaningChunk capturedChunk = chunk;
                CleaningSurface nearestSurface = FindNearestSurface(capturedChunk.transform.position, surfacesInContext);

                issues.Add(new AuditIssue
                {
                    target = capturedChunk.gameObject,
                    ownerSurface = null,
                    severity = MessageType.Error,
                    message = $"Unparented '{capturedChunk.name}' has no parent CleaningSurface (IsCleanable() will return false).",
                    fixLabel = nearestSurface != null ? $"Parent to {nearestSurface.name}" : null,
                    fixAction = nearestSurface == null
                        ? null
                        : () =>
                        {
                            Transform dirts = GetOrCreateDirtsContainer(nearestSurface);
                            Undo.SetTransformParent(capturedChunk.transform, dirts, "Reparent Orphan Dirt Chunk");
                            SetLayerRecursively(capturedChunk.gameObject, dirtsLayer);
                            EditorUtility.SetDirty(capturedChunk.gameObject);
                        }
                });
            }
        }

        private static CleaningSurface FindNearestSurface(Vector3 worldPos, List<CleaningSurface> surfaces)
        {
            CleaningSurface best = null;
            float bestDist = float.MaxValue;
            foreach (CleaningSurface s in surfaces)
            {
                if (s == null) continue;
                float d = (s.transform.position - worldPos).sqrMagnitude;
                if (d < bestDist)
                {
                    bestDist = d;
                    best = s;
                }
            }
            return best;
        }

        private static bool IsChunkPossiblyBuried(
            CleaningChunk chunk,
            Collider[] surfaceColliders,
            out Vector3 surfacePoint,
            out Vector3 surfaceNormal)
        {
            surfacePoint = chunk.transform.position;
            surfaceNormal = chunk.transform.up;

            Renderer rend = chunk.GetComponent<Renderer>();
            if (rend == null) return false;

            Vector3 outward = chunk.transform.up.normalized;
            const float probeDistance = 0.25f;
            Vector3 probeOrigin = chunk.transform.position + outward * probeDistance;
            Ray probeRay = new Ray(probeOrigin, -outward);

            if (!RaycastSurface(probeRay, surfaceColliders, out RaycastHit parentHit, probeDistance * 2f))
            {
                return false;
            }

            // Compute distance along -outward to the chunk collider's closest outer point if available.
            Collider chunkCol = chunk.GetComponent<Collider>();
            Vector3 outerChunkPoint = rend.bounds.ClosestPoint(probeOrigin);
            if (chunkCol != null && chunkCol.enabled && !chunkCol.isTrigger && chunkCol.Raycast(probeRay, out RaycastHit chunkHit, probeDistance * 2f))
            {
                outerChunkPoint = chunkHit.point;
            }

            float parentDist = parentHit.distance;
            float chunkDist = Vector3.Dot(outerChunkPoint - probeOrigin, -outward);

            if (parentDist + 0.002f < chunkDist)
            {
                surfacePoint = parentHit.point;
                surfaceNormal = parentHit.normal.normalized;
                return true;
            }

            return false;
        }

        private static Vector3 RandomUnitVector(System.Random rng)
        {
            double z = rng.NextDouble() * 2.0 - 1.0;
            double a = rng.NextDouble() * Mathf.PI * 2.0;
            double r = Math.Sqrt(Math.Max(0.0, 1.0 - z * z));
            return new Vector3((float)(r * Math.Cos(a)), (float)z, (float)(r * Math.Sin(a)));
        }

        public static Mesh GetSourcePrefabMesh(MeshFilter instanceMf)
        {
            if (instanceMf == null) return null;

            MeshFilter originalMf = PrefabUtility.GetCorrespondingObjectFromOriginalSource(instanceMf);
            if (originalMf != null && originalMf.sharedMesh != null)
            {
                return originalMf.sharedMesh;
            }

            return instanceMf.sharedMesh;
        }

        public static bool IsFittedMeshAsset(Mesh mesh)
        {
            if (mesh == null) return false;
            string path = AssetDatabase.GetAssetPath(mesh);
            return !string.IsNullOrEmpty(path) && path.Replace('\\', '/').StartsWith(FittedMeshesFolder, StringComparison.OrdinalIgnoreCase);
        }

        public static bool EnsureMeshReadable(Mesh mesh)
        {
            if (mesh == null) return false;
            if (mesh.isReadable) return true;

            string assetPath = AssetDatabase.GetAssetPath(mesh);
            if (string.IsNullOrEmpty(assetPath)) return false;

            if (AssetImporter.GetAtPath(assetPath) is ModelImporter importer)
            {
                importer.isReadable = true;
                importer.SaveAndReimport();
                return mesh.isReadable;
            }

            return false;
        }

        public static int ConformChunksBatch(
            CleaningSurface surface,
            IList<CleaningChunk> chunks,
            BrushSettings brush)
        {
            if (surface == null || chunks == null || chunks.Count == 0) return 0;

            Collider[] targetColliders = GetTargetColliders(surface);
            if (targetColliders.Length == 0) return 0;

            Undo.IncrementCurrentGroup();
            int group = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Conform Dirts to Surface");

            int updated = 0;
            AssetDatabase.StartAssetEditing();
            try
            {
                for (int i = 0; i < chunks.Count; i++)
                {
                    if (chunks[i] == null) continue;
                    if (ConformChunkToSurface(chunks[i], targetColliders, surface.name, brush, false))
                    {
                        updated++;
                    }
                }
            }
            finally
            {
                AssetDatabase.StopAssetEditing();
                AssetDatabase.SaveAssets();
                Undo.CollapseUndoOperations(group);
            }

            return updated;
        }

        public static bool ConformChunkToSurface(
            CleaningChunk chunk,
            Collider[] targetColliders,
            string ownerName,
            BrushSettings brush,
            bool saveAssetsNow = true)
        {
            if (chunk == null || targetColliders == null || targetColliders.Length == 0) return false;

            MeshFilter mf = chunk.GetComponent<MeshFilter>();
            if (mf == null) return false;

            Mesh sourceMesh = GetSourcePrefabMesh(mf);
            if (sourceMesh == null || !EnsureMeshReadable(sourceMesh)) return false;

            Vector3[] srcVerts = sourceMesh.vertices;
            int vertCount = srcVerts.Length;
            if (vertCount == 0) return false;

            Vector3 localUp = AxisToVector(brush.outwardAxis).normalized;
            Vector3 worldUp = chunk.transform.TransformDirection(localUp).normalized;

            Vector3 lossy = chunk.transform.lossyScale;
            float maxScale = Mathf.Max(Mathf.Abs(lossy.x), Mathf.Max(Mathf.Abs(lossy.y), Mathf.Abs(lossy.z)));
            if (maxScale < 0.0001f) maxScale = 0.0001f;

            float[] heightsAlongUp = new float[vertCount];
            Vector3[] baseLocals = new Vector3[vertCount];
            float maxHorizLocal = 0.05f;

            for (int i = 0; i < vertCount; i++)
            {
                float h = Vector3.Dot(srcVerts[i], localUp);
                Vector3 baseLocal = srcVerts[i] - localUp * h;
                heightsAlongUp[i] = h;
                baseLocals[i] = baseLocal;
                maxHorizLocal = Mathf.Max(maxHorizLocal, baseLocal.magnitude);
            }

            float worldHalfWidth = maxHorizLocal * maxScale;
            float castLift = Mathf.Clamp(worldHalfWidth * 1.6f, 0.04f, 0.7f);
            float castMaxDist = castLift + Mathf.Clamp(worldHalfWidth * 2.8f, 0.10f, 1.1f);
            float maxDropLocal = Mathf.Max(maxHorizLocal * 1.8f, 0.35f);

            float[] surfaceHeights = new float[vertCount];
            Vector3[] hitLocalNormals = new Vector3[vertCount];
            bool[] hasHit = new bool[vertCount];
            int hitCount = 0;

            for (int i = 0; i < vertCount; i++)
            {
                Vector3 baseWorld = chunk.transform.TransformPoint(baseLocals[i]);
                Ray ray = new Ray(baseWorld + worldUp * castLift, -worldUp);

                if (RaycastSurface(ray, targetColliders, out RaycastHit hit, castMaxDist) &&
                    Vector3.Dot(hit.normal, worldUp) > 0.05f)
                {
                    Vector3 targetWorld = hit.point - worldUp * brush.conformEmbed;
                    Vector3 hitLocal = chunk.transform.InverseTransformPoint(targetWorld);
                    float localH = Vector3.Dot(hitLocal, localUp);

                    surfaceHeights[i] = Mathf.Clamp(localH, -maxDropLocal, maxDropLocal);
                    hitLocalNormals[i] = chunk.transform.InverseTransformDirection(hit.normal).normalized;
                    hasHit[i] = true;
                    hitCount++;
                }
            }

            if (hitCount == 0) return false;

            // Fill missed overhang vertices smoothly from nearest hit vertex so edges don't spike.
            if (hitCount < vertCount)
            {
                for (int i = 0; i < vertCount; i++)
                {
                    if (hasHit[i]) continue;

                    float bestDist = float.MaxValue;
                    int bestIdx = -1;
                    Vector3 bi = baseLocals[i];

                    for (int j = 0; j < vertCount; j++)
                    {
                        if (!hasHit[j]) continue;
                        float d = (bi - baseLocals[j]).sqrMagnitude;
                        if (d < bestDist)
                        {
                            bestDist = d;
                            bestIdx = j;
                        }
                    }

                    if (bestIdx >= 0)
                    {
                        surfaceHeights[i] = surfaceHeights[bestIdx];
                        hitLocalNormals[i] = hitLocalNormals[bestIdx];
                    }
                    else
                    {
                        surfaceHeights[i] = 0f;
                        hitLocalNormals[i] = localUp;
                    }
                }
            }

            float normalBlend = Mathf.Clamp01(brush.conformNormalFollow);
            Vector3[] dstVerts = new Vector3[vertCount];
            for (int i = 0; i < vertCount; i++)
            {
                Vector3 liftDir = Vector3.Lerp(localUp, hitLocalNormals[i], normalBlend).normalized;
                dstVerts[i] = baseLocals[i] + localUp * surfaceHeights[i] + liftDir * heightsAlongUp[i];
            }

            Mesh fittedAsset = SaveOrUpdateFittedMeshAsset(
                chunk,
                mf.sharedMesh,
                sourceMesh,
                dstVerts,
                ownerName,
                saveAssetsNow);

            if (fittedAsset == null) return false;

            Undo.RecordObject(mf, "Assign Conformed Dirt Mesh");
            mf.sharedMesh = fittedAsset;
            EditorUtility.SetDirty(mf);

            MeshCollider mc = chunk.GetComponent<MeshCollider>();
            if (mc != null)
            {
                Undo.RecordObject(mc, "Assign Conformed Dirt Collider");
                mc.sharedMesh = fittedAsset;
                EditorUtility.SetDirty(mc);
            }

            return true;
        }

        public static int ResetChunksToPrefabMesh(IList<CleaningChunk> chunks)
        {
            if (chunks == null || chunks.Count == 0) return 0;

            Undo.IncrementCurrentGroup();
            int group = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Reset Dirts to Prefab Mesh");

            int resetCount = 0;
            foreach (CleaningChunk chunk in chunks)
            {
                if (chunk == null) continue;
                MeshFilter mf = chunk.GetComponent<MeshFilter>();
                if (mf == null) continue;

                Mesh original = GetSourcePrefabMesh(mf);
                if (original == null) continue;

                bool changed = false;
                if (mf.sharedMesh != original)
                {
                    Undo.RecordObject(mf, "Reset Dirt Mesh");
                    mf.sharedMesh = original;
                    EditorUtility.SetDirty(mf);
                    changed = true;
                }

                MeshCollider mc = chunk.GetComponent<MeshCollider>();
                if (mc != null && mc.sharedMesh != original)
                {
                    Undo.RecordObject(mc, "Reset Dirt Collider Mesh");
                    mc.sharedMesh = original;
                    EditorUtility.SetDirty(mc);
                    changed = true;
                }

                if (changed) resetCount++;
            }

            Undo.CollapseUndoOperations(group);
            return resetCount;
        }

        public static int CleanupUnusedFittedMeshes()
        {
            if (!AssetDatabase.IsValidFolder(FittedMeshesFolder)) return 0;

            string[] meshGuids = AssetDatabase.FindAssets("t:Mesh", new[] { FittedMeshesFolder });
            if (meshGuids.Length == 0) return 0;

            string[] allReferencers = AssetDatabase.FindAssets("t:Prefab t:Scene", new[] { "Assets/APP" })
                .Select(AssetDatabase.GUIDToAssetPath)
                .Distinct()
                .ToArray();

            HashSet<string> usedPaths = new HashSet<string>(AssetDatabase.GetDependencies(allReferencers, true), StringComparer.OrdinalIgnoreCase);

            // Also keep meshes referenced only in unsaved/currently open scenes or prefab stage.
            foreach (CleaningChunk chunk in UnityEngine.Object.FindObjectsByType<CleaningChunk>(FindObjectsInactive.Include))
            {
                MeshFilter mf = chunk != null ? chunk.GetComponent<MeshFilter>() : null;
                if (mf != null && mf.sharedMesh != null)
                {
                    usedPaths.Add(AssetDatabase.GetAssetPath(mf.sharedMesh));
                }
            }

            PrefabStage stage = PrefabStageUtility.GetCurrentPrefabStage();
            if (stage != null && stage.prefabContentsRoot != null)
            {
                foreach (CleaningChunk chunk in stage.prefabContentsRoot.GetComponentsInChildren<CleaningChunk>(true))
                {
                    MeshFilter mf = chunk != null ? chunk.GetComponent<MeshFilter>() : null;
                    if (mf != null && mf.sharedMesh != null)
                    {
                        usedPaths.Add(AssetDatabase.GetAssetPath(mf.sharedMesh));
                    }
                }
            }

            int deleted = 0;
            foreach (string guid in meshGuids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (!usedPaths.Contains(path) && AssetDatabase.DeleteAsset(path))
                {
                    deleted++;
                }
            }

            return deleted;
        }

        private static Mesh SaveOrUpdateFittedMeshAsset(
            CleaningChunk chunk,
            Mesh currentAssignedMesh,
            Mesh sourceMesh,
            Vector3[] dstVerts,
            string ownerName,
            bool saveAssetsNow)
        {
            if (IsFittedMeshAsset(currentAssignedMesh))
            {
                Undo.RecordObject(currentAssignedMesh, "Update Conformed Dirt Mesh");
                ApplyVerticesAndRecalculate(currentAssignedMesh, sourceMesh, dstVerts);
                EditorUtility.SetDirty(currentAssignedMesh);
                if (saveAssetsNow) AssetDatabase.SaveAssets();
                return currentAssignedMesh;
            }

            string safeOwner = SanitizePathSegment(ownerName);
            string safeChunk = SanitizePathSegment(chunk.name);
            EnsureFolderExists(FittedMeshesFolder);
            string ownerFolder = $"{FittedMeshesFolder}/{safeOwner}";
            EnsureFolderExists(ownerFolder);

            string shortGuid = GUID.Generate().ToString().Substring(0, 8);
            string assetPath = AssetDatabase.GenerateUniqueAssetPath($"{ownerFolder}/{safeChunk}_{shortGuid}.asset");

            Mesh newMesh = UnityEngine.Object.Instantiate(sourceMesh);
            newMesh.name = Path.GetFileNameWithoutExtension(assetPath);
            ApplyVerticesAndRecalculate(newMesh, sourceMesh, dstVerts);

            AssetDatabase.CreateAsset(newMesh, assetPath);
            if (saveAssetsNow) AssetDatabase.SaveAssets();
            return newMesh;
        }

        private static void ApplyVerticesAndRecalculate(Mesh targetMesh, Mesh sourceMesh, Vector3[] dstVerts)
        {
            if (targetMesh != sourceMesh && targetMesh.vertexCount != dstVerts.Length)
            {
                targetMesh.Clear();
            }
            targetMesh.vertices = dstVerts;
            if (sourceMesh != null && targetMesh != sourceMesh)
            {
                targetMesh.triangles = sourceMesh.triangles;
                targetMesh.uv = sourceMesh.uv;
            }
            targetMesh.RecalculateNormals();
            targetMesh.RecalculateTangents();
            targetMesh.RecalculateBounds();
        }

        private static void EnsureFolderExists(string folderPath)
        {
            if (AssetDatabase.IsValidFolder(folderPath)) return;

            string normalized = folderPath.Replace('\\', '/');
            string parent = Path.GetDirectoryName(normalized)?.Replace('\\', '/');
            string leaf = Path.GetFileName(normalized);
            if (!string.IsNullOrEmpty(parent) && !AssetDatabase.IsValidFolder(parent))
            {
                EnsureFolderExists(parent);
            }
            AssetDatabase.CreateFolder(parent, leaf);
        }

        private static string SanitizePathSegment(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return "Artefact";
            foreach (char c in Path.GetInvalidFileNameChars())
            {
                raw = raw.Replace(c, '_');
            }
            return raw.Replace('/', '_').Replace('\\', '_').Trim();
        }
    }
}
