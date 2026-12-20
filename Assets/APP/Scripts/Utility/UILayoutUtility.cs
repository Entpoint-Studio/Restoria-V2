using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Pool;
using UnityEngine.UI;

public static class UILayoutUtility
{
    /// <summary>
    /// Rebuilds a nested UI hierarchy from the deepest child up to the root
    /// without allocating garbage.
    /// </summary>
    public static void RebuildBottomUpImmediate(RectTransform root)
    {
        if (root == null || !root.gameObject.activeInHierarchy) return;

        // Rent a temporary list from Unity's built-in pool (zero GC allocation)
        List<ILayoutController> controllers = ListPool<ILayoutController>.Get();
        List<RectTransform> targets = ListPool<RectTransform>.Get();

        try
        {
            // Collect only RectTransforms that actually drive layout (LayoutGroups & ContentSizeFitters)
            CollectLayoutRects(root, controllers, targets);

            // Iterate backwards: deepest children are at the end of the list, root is at index 0
            for (int i = targets.Count - 1; i >= 0; i--)
            {
                LayoutRebuilder.ForceRebuildLayoutImmediate(targets[i]);
            }
        }
        finally
        {
            ListPool<ILayoutController>.Release(controllers);
            ListPool<RectTransform>.Release(targets);
        }
    }

    private static void CollectLayoutRects(
        Transform current,
        List<ILayoutController> scratchControllers,
        List<RectTransform> results)
    {
        if (!current.gameObject.activeSelf) return;

        if (current is RectTransform rect)
        {
            scratchControllers.Clear();
            current.GetComponents(scratchControllers);

            // Check if this node has at least one active LayoutGroup or ContentSizeFitter
            for (int i = 0; i < scratchControllers.Count; i++)
            {
                if (scratchControllers[i] is Behaviour behaviour && behaviour.enabled)
                {
                    results.Add(rect);
                    break;
                }
            }
        }

        int childCount = current.childCount;
        for (int i = 0; i < childCount; i++)
        {
            CollectLayoutRects(current.GetChild(i), scratchControllers, results);
        }
    }
}