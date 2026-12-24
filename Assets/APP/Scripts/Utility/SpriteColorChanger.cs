using UnityEngine;
using UnityEngine.UI;
using DG.Tweening;

[RequireComponent(typeof(Image))]
public class SpriteColorChanger : MonoBehaviour, IThemeStyleable
{
    [SerializeField] private Image image;
    public Color[] color;

    private Image TargetImage
    {
        get
        {
            if (image == null) TryGetComponent(out image);
            return image;
        }
    }

    private void Awake()
    {
        _ = TargetImage;
    }

    private void OnDestroy()
    {
        if (image != null) image.DOKill();
    }

#if UNITY_EDITOR
    private void OnValidate()
    {
        if (image == null) TryGetComponent(out image);
    }
#endif

    public void ApplyTheme(int styleIndex, float duration)
    {
        ChangeColorSmooth(styleIndex, duration);
    }

    public void ChangeColor(int index)
    {
        Image img = TargetImage;
        if (img == null || color == null || index < 0 || index >= color.Length) return;

        if (Application.isPlaying) img.DOKill();
        if (img.color == color[index]) return;

        img.color = color[index];

#if UNITY_EDITOR
        if (!Application.isPlaying) UnityEditor.EditorUtility.SetDirty(img);
#endif
    }

    public void ChangeColorSmooth(int index, float duration)
    {
        if (!Application.isPlaying || duration <= 0f)
        {
            ChangeColor(index);
            return;
        }

        Image img = TargetImage;
        if (img == null || color == null || index < 0 || index >= color.Length) return;

        img.DOKill();
        img.DOColor(color[index], duration).SetUpdate(true);
    }
}
