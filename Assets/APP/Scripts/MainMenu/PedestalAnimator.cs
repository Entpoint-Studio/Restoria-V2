using System.Collections.Generic;
using UnityEngine;
using DG.Tweening;

public class PedestalAnimator : MonoBehaviour
{
    [Header("Animation Settings")]
    [SerializeField] private float slideDownDistance = 2f;
    [SerializeField] private float defaultDuration = 0.5f;

    private Vector3 originalPosition;
    private bool isInitialized = false;

    private readonly Dictionary<Renderer, float> originalAlphas = new Dictionary<Renderer, float>();

    private void InitializeIfNeeded()
    {
        if (isInitialized) return;

        originalPosition = transform.localPosition;

        Renderer[] renderers = GetComponentsInChildren<Renderer>(true);
        for (int i = 0; i < renderers.Length; i++)
        {
            Renderer r = renderers[i];
            if (r == null || r.sharedMaterial == null) continue;

            if (r.sharedMaterial.HasProperty("_BaseColor"))
            {
                originalAlphas[r] = r.sharedMaterial.GetColor("_BaseColor").a;
            }
            else if (r.sharedMaterial.HasProperty("_Color"))
            {
                originalAlphas[r] = r.sharedMaterial.GetColor("_Color").a;
            }
        }

        isInitialized = true;
    }

    private void Awake()
    {
        InitializeIfNeeded();
    }

    private void OnDestroy()
    {
        transform.DOKill();

        foreach (var kvp in originalAlphas)
        {
            Renderer r = kvp.Key;
            if (r != null && r.sharedMaterial != null)
            {
                // Only kill if a material instance was created
                r.material.DOKill();
            }
        }
    }

    public void AnimatePedestal(bool show, float duration = -1f)
    {
        InitializeIfNeeded();
        float animDuration = duration > 0 ? duration : defaultDuration;

        transform.DOKill();

        if (show) gameObject.SetActive(true);

        Vector3 targetPos = show ? originalPosition : originalPosition + (Vector3.down * slideDownDistance);

        transform.DOLocalMove(targetPos, animDuration)
            .SetEase(show ? Ease.OutBack : Ease.InBack)
            .OnComplete(() =>
            {
                if (!show) gameObject.SetActive(false);
            });

        Renderer[] renderers = GetComponentsInChildren<Renderer>(true);

        for (int i = 0; i < renderers.Length; i++)
        {
            Renderer r = renderers[i];
            if (r == null || r.sharedMaterial == null) continue;

            // Ignore Quick Outline's dynamically injected outline child/materials if any
            float restoredAlpha = originalAlphas.TryGetValue(r, out float savedAlpha) ? savedAlpha : 1f;
            float targetAlpha = show ? restoredAlpha : 0f;

            r.material.DOKill();

            if (r.material.HasProperty("_BaseColor"))
            {
                r.material.DOFade(targetAlpha, "_BaseColor", animDuration);
            }
            else if (r.material.HasProperty("_Color"))
            {
                r.material.DOFade(targetAlpha, "_Color", animDuration);
            }
        }
    }
}