using System;
using System.Collections.Generic;
using UnityEngine.SceneManagement;

namespace Modules.AnalyticsSystems
{
    public sealed class ScreenContextTracker : IScreenContextTracker, IDisposable
    {
        private readonly List<string> _overlayStack = new List<string>();
        private readonly Dictionary<string, string> _sceneAliases = new Dictionary<string, string>();
        private string _baseScreen = "Startup";

        public string CurrentScreen => _overlayStack.Count > 0
            ? _overlayStack[_overlayStack.Count - 1]
            : _baseScreen;

        public ScreenContextTracker()
        {
            ApplySceneName(SceneManager.GetActiveScene().name);
            SceneManager.activeSceneChanged += HandleSceneChanged;
        }

        public void Dispose()
        {
            SceneManager.activeSceneChanged -= HandleSceneChanged;
        }

        public void RegisterSceneAlias(string sceneName, string defaultScreenName)
        {
            if (string.IsNullOrEmpty(sceneName) || string.IsNullOrEmpty(defaultScreenName)) return;
            _sceneAliases[sceneName] = defaultScreenName;

            if (SceneManager.GetActiveScene().name == sceneName)
            {
                _baseScreen = defaultScreenName;
            }
        }

        public void SetBaseScreen(string screenName)
        {
            if (!string.IsNullOrEmpty(screenName)) _baseScreen = screenName;
        }

        public void PushOverlay(string screenName)
        {
            if (string.IsNullOrEmpty(screenName)) return;
            _overlayStack.Remove(screenName);
            _overlayStack.Add(screenName);
        }

        public void PopOverlay(string screenName)
        {
            if (string.IsNullOrEmpty(screenName)) return;
            _overlayStack.Remove(screenName);
        }

        public void ClearOverlays() => _overlayStack.Clear();

        public bool IsAnyOverlayActive(IReadOnlyCollection<string> screenNames)
        {
            if (screenNames == null || _overlayStack.Count == 0) return false;

            for (int i = 0; i < _overlayStack.Count; i++)
            {
                foreach (string blocked in screenNames)
                {
                    if (_overlayStack[i] == blocked) return true;
                }
            }
            return false;
        }

        private void HandleSceneChanged(Scene oldScene, Scene newScene)
        {
            _overlayStack.Clear();
            ApplySceneName(newScene.name);
        }

        private void ApplySceneName(string sceneName)
        {
            if (string.IsNullOrEmpty(sceneName)) return;
            _baseScreen = _sceneAliases.TryGetValue(sceneName, out string alias) ? alias : sceneName;
        }
    }
}