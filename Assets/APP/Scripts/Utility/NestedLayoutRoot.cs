using System.Collections;
using UnityEngine;

[DisallowMultipleComponent]
[RequireComponent(typeof(RectTransform))]
public class NestedLayoutRoot : MonoBehaviour
{
    [Tooltip("Optional CanvasGroup to hide 1-frame pop when instantiating complex prefabs.")]
    [SerializeField] private CanvasGroup canvasGroup;

    private RectTransform _rootRect;
    private Coroutine _rebuildCoroutine;
    private bool _rebuildQueued;
    private bool _restoreAlphaOnComplete;

    private RectTransform RootRect
    {
        get
        {
            if (_rootRect == null)
                _rootRect = transform as RectTransform;
            return _rootRect;
        }
    }

    private void Awake()
    {
        _rootRect = transform as RectTransform;
    }

    private void OnDisable()
    {
        // Prevent a stuck invisible UI if the object is disabled mid-frame while hidden
        if (_restoreAlphaOnComplete && canvasGroup != null)
        {
            canvasGroup.alpha = 1f;
        }

        _rebuildQueued = false;
        _restoreAlphaOnComplete = false;
        _rebuildCoroutine = null;
    }

    /// <summary>
    /// Queues a single bottom-up rebuild for the end of the current frame,
    /// no matter how many child fitters call this.
    /// </summary>
    public void RequestRebuild(bool hideUntilReady = false)
    {
        if (!isActiveAndEnabled) return;

        if (hideUntilReady && canvasGroup != null)
        {
            canvasGroup.alpha = 0f;
            _restoreAlphaOnComplete = true;
        }

        if (_rebuildQueued) return;

        _rebuildQueued = true;
        _rebuildCoroutine = StartCoroutine(CoalescedRebuildRoutine());
    }

    /// <summary>
    /// Forces an immediate bottom-up pass right now and cancels any queued batch for this frame.
    /// </summary>
    public void RebuildImmediate()
    {
        if (!isActiveAndEnabled) return;

        if (_rebuildCoroutine != null)
        {
            StopCoroutine(_rebuildCoroutine);
            _rebuildCoroutine = null;
        }

        _rebuildQueued = false;

        Canvas.ForceUpdateCanvases();
        UILayoutUtility.RebuildBottomUpImmediate(RootRect);

        if (_restoreAlphaOnComplete && canvasGroup != null)
        {
            canvasGroup.alpha = 1f;
        }
        _restoreAlphaOnComplete = false;
    }

    private IEnumerator CoalescedRebuildRoutine()
    {
        // Wait one frame tick so all dynamic text updates and child spawns finish first
        yield return null;

        _rebuildCoroutine = null;
        _rebuildQueued = false;

        Canvas.ForceUpdateCanvases();
        UILayoutUtility.RebuildBottomUpImmediate(RootRect);

        if (_restoreAlphaOnComplete && canvasGroup != null)
        {
            canvasGroup.alpha = 1f;
        }
        _restoreAlphaOnComplete = false;
    }
}