using UnityEngine;
using UnityEngine.UI;

[AddComponentMenu("Layout/Better Content Size Fitter")]
public class BetterContentSizeFitter : ContentSizeFitter
{
    private RectTransform _rectTransform;
    private RectTransform _parentRectTransform;
    private NestedLayoutRoot _cachedLayoutRoot;
    private bool _hierarchyCached;

    private RectTransform CachedRectTransform
    {
        get
        {
            if (_rectTransform == null)
                _rectTransform = transform as RectTransform;
            return _rectTransform;
        }
    }

    protected override void OnEnable()
    {
        base.OnEnable();
        CacheHierarchy();
    }

    protected override void OnTransformParentChanged()
    {
        base.OnTransformParentChanged();
        CacheHierarchy();
    }

    private void CacheHierarchy()
    {
        _parentRectTransform = transform.parent as RectTransform;
        // True includes inactive parents so pooling/instantiating inside a hidden window still finds the root
        _cachedLayoutRoot = GetComponentInParent<NestedLayoutRoot>(true);
        _hierarchyCached = true;
    }

    /// <summary>
    /// Routes the rebuild to the nearest NestedLayoutRoot for coalesced bottom-up batching,
    /// or falls back to rebuilding this node and its immediate parent if standalone.
    /// </summary>
    public void RefreshContent(bool forceImmediate = false, bool hideRootUntilReady = false)
    {
        if (!IsActive()) return;

        if (!_hierarchyCached)
        {
            CacheHierarchy();
        }

        // 1. Connected Path: Delegate to NestedLayoutRoot if an active one exists above us
        if (_cachedLayoutRoot != null && _cachedLayoutRoot.isActiveAndEnabled)
        {
            if (forceImmediate)
            {
                _cachedLayoutRoot.RebuildImmediate();
            }
            else
            {
                _cachedLayoutRoot.RequestRebuild(hideRootUntilReady);
            }
            return;
        }

        // 2. Fallback Path: Standalone fitter with no NestedLayoutRoot in parents
        RectTransform rect = CachedRectTransform;
        if (rect == null) return;

        if (forceImmediate)
        {
            LayoutRebuilder.ForceRebuildLayoutImmediate(rect);
            if (_parentRectTransform != null)
            {
                LayoutRebuilder.ForceRebuildLayoutImmediate(_parentRectTransform);
            }
        }
        else
        {
            LayoutRebuilder.MarkLayoutForRebuild(rect);
            if (_parentRectTransform != null)
            {
                LayoutRebuilder.MarkLayoutForRebuild(_parentRectTransform);
            }
        }
    }
}