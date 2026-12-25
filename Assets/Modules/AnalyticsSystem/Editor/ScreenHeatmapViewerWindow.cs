using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Modules.AnalyticsSystems.Editor
{
    public class ScreenHeatmapViewerWindow : EditorWindow
    {
        private struct HeatmapSample
        {
            public string ScreenName;
            public float NormX;
            public float NormY;
            public int HitCount;
        }

        private Texture2D _backgroundScreenshot;
        private TextAsset _csvAsset;
        private float _radiusPercent = 0.045f;
        private float _opacity = 0.65f;
        private int _gridWidth = 256;

        private readonly List<HeatmapSample> _allSamples = new List<HeatmapSample>();
        private string[] _screenOptions = Array.Empty<string>();
        private int _selectedScreenIndex;
        private Texture2D _overlayTexture;

        [MenuItem("Tools/Analytics/Screen Heatmap Viewer")]
        public static void Open()
        {
            var window = GetWindow<ScreenHeatmapViewerWindow>("Heatmap Viewer");
            window.minSize = new Vector2(520f, 440f);
        }

        private void OnDisable()
        {
            if (_overlayTexture != null)
            {
                DestroyImmediate(_overlayTexture);
            }
        }

        private void OnGUI()
        {
            EditorGUILayout.Space(6);
            EditorGUI.BeginChangeCheck();

            _backgroundScreenshot = (Texture2D)EditorGUILayout.ObjectField(
                "Screen Screenshot", _backgroundScreenshot, typeof(Texture2D), false);

            TextAsset newCsv = (TextAsset)EditorGUILayout.ObjectField(
                "Exported Heatmap CSV", _csvAsset, typeof(TextAsset), false);

            if (newCsv != _csvAsset)
            {
                _csvAsset = newCsv;
                ParseCsv(_csvAsset);
            }

            if (_screenOptions.Length > 0)
            {
                _selectedScreenIndex = EditorGUILayout.Popup("Screen Filter", _selectedScreenIndex, _screenOptions);
            }

            _radiusPercent = EditorGUILayout.Slider("Heat Radius", _radiusPercent, 0.015f, 0.12f);
            _opacity = EditorGUILayout.Slider("Overlay Opacity", _opacity, 0.15f, 0.95f);

            if (EditorGUI.EndChangeCheck())
            {
                RebuildOverlayTexture();
            }

            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Rebuild Heatmap"))
                {
                    ParseCsv(_csvAsset);
                    RebuildOverlayTexture();
                }

                GUI.enabled = _backgroundScreenshot != null && _overlayTexture != null;
                if (GUILayout.Button("Export Combined PNG..."))
                {
                    ExportCombinedPng();
                }
                GUI.enabled = true;
            }

            EditorGUILayout.Space(8);
            DrawPreviewArea();
        }

        private void ParseCsv(TextAsset csv)
        {
            _allSamples.Clear();
            _screenOptions = Array.Empty<string>();
            _selectedScreenIndex = 0;

            if (csv == null || string.IsNullOrWhiteSpace(csv.text)) return;

            string[] lines = csv.text.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
            if (lines.Length <= 1) return;

            string[] headers = SplitCsvLine(lines[0]);
            int colScreen = FindColumn(headers, "screen_name", "screenname");
            int colX = FindColumn(headers, "norm_x", "normx");
            int colY = FindColumn(headers, "norm_y", "normy");
            int colHits = FindColumn(headers, "hit_count", "hitcount", "count");

            if (colScreen < 0 || colX < 0 || colY < 0 || colHits < 0)
            {
                Debug.LogWarning("[HeatmapViewer] CSV headers must contain screen_name, norm_x, norm_y, and hit_count.");
                return;
            }

            var screens = new HashSet<string>();
            for (int i = 1; i < lines.Length; i++)
            {
                string[] cols = SplitCsvLine(lines[i]);
                if (cols.Length <= Mathf.Max(colScreen, Mathf.Max(colX, Mathf.Max(colY, colHits)))) continue;

                if (float.TryParse(cols[colX], NumberStyles.Float, CultureInfo.InvariantCulture, out float nx) &&
                    float.TryParse(cols[colY], NumberStyles.Float, CultureInfo.InvariantCulture, out float ny) &&
                    int.TryParse(cols[colHits], NumberStyles.Integer, CultureInfo.InvariantCulture, out int hits))
                {
                    string screen = cols[colScreen];
                    screens.Add(screen);
                    _allSamples.Add(new HeatmapSample
                    {
                        ScreenName = screen,
                        NormX = Mathf.Clamp01(nx),
                        NormY = Mathf.Clamp01(ny),
                        HitCount = Mathf.Max(1, hits)
                    });
                }
            }

            _screenOptions = screens.OrderBy(s => s).ToArray();
        }

        private void RebuildOverlayTexture()
        {
            if (_overlayTexture != null) DestroyImmediate(_overlayTexture);
            if (_allSamples.Count == 0 || _screenOptions.Length == 0) return;

            string targetScreen = _screenOptions[Mathf.Clamp(_selectedScreenIndex, 0, _screenOptions.Length - 1)];
            float aspect = _backgroundScreenshot != null
                ? (float)_backgroundScreenshot.height / Mathf.Max(1, _backgroundScreenshot.width)
                : 9f / 16f;

            int w = _gridWidth;
            int h = Mathf.Max(64, Mathf.RoundToInt(w * aspect));
            float[,] density = new float[w, h];

            float sigma = Mathf.Max(2f, w * _radiusPercent);
            int kernelRadius = Mathf.CeilToInt(sigma * 2.5f);
            float twoSigmaSq = 2f * sigma * sigma;

            foreach (HeatmapSample s in _allSamples)
            {
                if (s.ScreenName != targetScreen) continue;

                int cx = Mathf.RoundToInt(s.NormX * (w - 1));
                // Flip Y back to Texture2D bottom-left space when writing pixels
                int cy = Mathf.RoundToInt((1f - s.NormY) * (h - 1));

                int minX = Mathf.Max(0, cx - kernelRadius);
                int maxX = Mathf.Min(w - 1, cx + kernelRadius);
                int minY = Mathf.Max(0, cy - kernelRadius);
                int maxY = Mathf.Min(h - 1, cy + kernelRadius);

                for (int x = minX; x <= maxX; x++)
                {
                    float dx = x - cx;
                    for (int y = minY; y <= maxY; y++)
                    {
                        float dy = y - cy;
                        float distSq = dx * dx + dy * dy;
                        if (distSq > kernelRadius * kernelRadius) continue;

                        density[x, y] += s.HitCount * Mathf.Exp(-distSq / twoSigmaSq);
                    }
                }
            }

            float maxDensity = 0f;
            for (int x = 0; x < w; x++)
                for (int y = 0; y < h; y++)
                    if (density[x, y] > maxDensity) maxDensity = density[x, y];

            _overlayTexture = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };

            var pixels = new Color[w * h];
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float t = maxDensity > 0f ? Mathf.Clamp01(density[x, y] / maxDensity) : 0f;
                    pixels[y * w + x] = EvaluateHeatColor(t, _opacity);
                }
            }

            _overlayTexture.SetPixels(pixels);
            _overlayTexture.Apply();
        }

        private void DrawPreviewArea()
        {
            Rect area = GUILayoutUtility.GetRect(10f, 10000f, 10f, 10000f, GUILayout.ExpandWidth(true), GUILayout.ExpandHeight(true));
            EditorGUI.DrawRect(area, new Color(0.12f, 0.12f, 0.12f, 1f));

            float targetAspect = _backgroundScreenshot != null
                ? (float)_backgroundScreenshot.width / _backgroundScreenshot.height
                : 16f / 9f;

            Rect drawRect = FitAspect(area, targetAspect);

            if (_backgroundScreenshot != null)
            {
                GUI.DrawTexture(drawRect, _backgroundScreenshot, ScaleMode.StretchToFill);
            }

            if (_overlayTexture != null)
            {
                GUI.DrawTexture(drawRect, _overlayTexture, ScaleMode.StretchToFill);
            }
        }

        private void ExportCombinedPng()
        {
            string defaultName = _screenOptions.Length > 0 ? $"Heatmap_{_screenOptions[_selectedScreenIndex]}.png" : "Heatmap.png";
            string path = EditorUtility.SaveFilePanel("Save Heatmap PNG", Application.dataPath, defaultName, "png");
            if (string.IsNullOrEmpty(path)) return;

            int w = _backgroundScreenshot.width;
            int h = _backgroundScreenshot.height;

            // Blit via RenderTexture so screenshots do not need Read/Write Enabled in Import Settings
            RenderTexture rt = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32);
            Graphics.Blit(_backgroundScreenshot, rt);

            RenderTexture prev = RenderTexture.active;
            RenderTexture.active = rt;

            Texture2D output = new Texture2D(w, h, TextureFormat.RGBA32, false);
            output.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            RenderTexture.active = prev;
            RenderTexture.ReleaseTemporary(rt);

            for (int y = 0; y < h; y++)
            {
                float v = (float)y / Mathf.Max(1, h - 1);
                for (int x = 0; x < w; x++)
                {
                    float u = (float)x / Mathf.Max(1, w - 1);
                    Color bg = output.GetPixel(x, y);
                    Color heat = _overlayTexture.GetPixelBilinear(u, v);
                    Color blended = Color.Lerp(bg, new Color(heat.r, heat.g, heat.b, 1f), heat.a);
                    blended.a = 1f;
                    output.SetPixel(x, y, blended);
                }
            }

            output.Apply();
            File.WriteAllBytes(path, output.EncodeToPNG());
            DestroyImmediate(output);
            AssetDatabase.Refresh();
            Debug.Log($"[HeatmapViewer] Saved heatmap image to: {path}");
        }

        private static Color EvaluateHeatColor(float t, float maxAlpha)
        {
            if (t < 0.04f) return Color.clear;

            Color rgb;
            if (t < 0.25f) rgb = Color.Lerp(Color.blue, Color.cyan, t / 0.25f);
            else if (t < 0.5f) rgb = Color.Lerp(Color.cyan, Color.green, (t - 0.25f) / 0.25f);
            else if (t < 0.75f) rgb = Color.Lerp(Color.green, Color.yellow, (t - 0.5f) / 0.25f);
            else rgb = Color.Lerp(Color.yellow, Color.red, (t - 0.75f) / 0.25f);

            float alpha = Mathf.SmoothStep(0f, maxAlpha, Mathf.Clamp01((t - 0.04f) / 0.2f));
            rgb.a = alpha;
            return rgb;
        }

        private static Rect FitAspect(Rect bounds, float aspect)
        {
            float boxAspect = bounds.width / Mathf.Max(1f, bounds.height);
            if (boxAspect > aspect)
            {
                float width = bounds.height * aspect;
                return new Rect(bounds.x + (bounds.width - width) * 0.5f, bounds.y, width, bounds.height);
            }
            float height = bounds.width / aspect;
            return new Rect(bounds.x, bounds.y + (bounds.height - height) * 0.5f, bounds.width, height);
        }

        private static string[] SplitCsvLine(string line) =>
            line.Split(',').Select(s => s.Trim().Trim('"')).ToArray();

        private static int FindColumn(string[] headers, params string[] candidates)
        {
            for (int i = 0; i < headers.Length; i++)
            {
                string h = headers[i].ToLowerInvariant();
                if (candidates.Any(c => h == c)) return i;
            }
            return -1;
        }
    }
}