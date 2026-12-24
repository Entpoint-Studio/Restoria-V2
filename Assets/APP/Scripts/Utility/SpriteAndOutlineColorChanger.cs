using System;
using UnityEngine;
using UnityEngine.UI;
using DG.Tweening;

[RequireComponent(typeof(Image))]
[RequireComponent(typeof(UnityEngine.UI.Outline))]
public class SpriteAndOutlineColorChanger : MonoBehaviour, IThemeStyleable
{
    [SerializeField] private Image image;
    [SerializeField] private UnityEngine.UI.Outline outline;
    [SerializeField] private SpriteOutlineSettings[] settings;

    private Tween _outlineTween;

    public Image ImageComponent => TargetImage;
    public UnityEngine.UI.Outline OutlineComponent => TargetOutline;

    private Image TargetImage
    {
        get
        {
            if (image == null) TryGetComponent(out image);
            return image;
        }
    }

    private UnityEngine.UI.Outline TargetOutline
    {
        get
        {
            if (outline == null) TryGetComponent(out outline);
            return outline;
        }
    }

    private void Awake()
    {
        _ = TargetImage;
        _ = TargetOutline;
    }

    private void OnDestroy()
    {
        KillTweens();
    }

#if UNITY_EDITOR
    private void OnValidate()
    {
        if (image == null) TryGetComponent(out image);
        if (outline == null) TryGetComponent(out outline);
    }
#endif

    public void ApplyTheme(int styleIndex, float duration)
    {
        ChangeColorSmooth(styleIndex, duration);
    }

    public void ChangeColor(int index)
    {
        if (settings == null || index < 0 || index >= settings.Length)
            return;

        KillTweens();

        Image img = TargetImage;
        if (img != null)
        {
            img.color = settings[index].imageColor;
#if UNITY_EDITOR
            if (!Application.isPlaying) UnityEditor.EditorUtility.SetDirty(img);
#endif
        }

        UnityEngine.UI.Outline outl = TargetOutline;
        if (outl != null)
        {
            if (outl is Shadow shadow)
            {
                shadow.effectColor = settings[index].outlineColor;
            }
#if UNITY_EDITOR
            if (!Application.isPlaying) UnityEditor.EditorUtility.SetDirty(outl);
#endif
        }
    }

    public void ChangeColorSmooth(int index, float duration)
    {
        if (!Application.isPlaying || duration <= 0f)
        {
            ChangeColor(index);
            return;
        }

        if (settings == null || index < 0 || index >= settings.Length)
            return;

        KillTweens();

        Image img = TargetImage;
        if (img != null)
        {
            img.DOColor(settings[index].imageColor, duration).SetUpdate(true);
        }

        UnityEngine.UI.Outline outl = TargetOutline;
        if (outl != null)
        {
            if (outl is Shadow shadow)
            {
                Color targetColor = settings[index].outlineColor;
                _outlineTween = DOTween.To(
                        () => shadow.effectColor,
                        c => { if (shadow != null) shadow.effectColor = c; },
                        targetColor,
                        duration)
                    .SetTarget(shadow)
                    .SetUpdate(true);
            }

        }
    }

    private void KillTweens()
    {
        if (_outlineTween != null && _outlineTween.IsActive())
        {
            _outlineTween.Kill();
            _outlineTween = null;
        }

        if (image != null)
        {
            image.DOKill();
        }
    }

    [Serializable]
    private struct SpriteOutlineSettings
    {
        public Color imageColor;
        public Color outlineColor;
    }
}
