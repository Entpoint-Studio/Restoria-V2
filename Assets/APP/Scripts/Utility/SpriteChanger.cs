using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(Image))]
public class SpriteChanger : MonoBehaviour, IThemeStyleable
{
    [SerializeField] private Image image;
    [SerializeField] private Sprite[] sprites;

    public Image ImageComponent => TargetImage;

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

#if UNITY_EDITOR
    private void OnValidate()
    {
        if (image == null) TryGetComponent(out image);
    }
#endif

    public void ApplyTheme(int styleIndex, float duration)
    {
        ChangeSprite(styleIndex);
    }

    public void ChangeSprite(int index)
    {
        if (sprites == null || index < 0 || index >= sprites.Length)
            return;

        ChangeSprite(sprites[index]);
    }

    public void ChangeSprite(Sprite sprite)
    {
        Image img = TargetImage;
        if (img == null || img.sprite == sprite) return;

        img.sprite = sprite;

#if UNITY_EDITOR
        if (!Application.isPlaying) UnityEditor.EditorUtility.SetDirty(img);
#endif
    }
}
