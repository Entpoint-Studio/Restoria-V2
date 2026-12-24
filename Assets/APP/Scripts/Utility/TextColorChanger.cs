using UnityEngine;
using TMPro;
using DG.Tweening;

[RequireComponent(typeof(TMP_Text))]
public class TextColorChanger : MonoBehaviour, IThemeStyleable
{
    [SerializeField] private TMP_Text tmpText;
    public Color[] color;

    private TMP_Text TargetText
    {
        get
        {
            if (tmpText == null) TryGetComponent(out tmpText);
            return tmpText;
        }
    }

    private void Awake()
    {
        _ = TargetText;
    }

    private void OnDestroy()
    {
        if (tmpText != null) tmpText.DOKill();
    }

#if UNITY_EDITOR
    private void OnValidate()
    {
        if (tmpText == null) TryGetComponent(out tmpText);
    }
#endif

    public void ApplyTheme(int styleIndex, float duration)
    {
        ChangeColorSmooth(styleIndex, duration);
    }

    public void ChangeColor(int index)
    {
        TMP_Text txt = TargetText;
        if (txt == null || color == null || index < 0 || index >= color.Length) return;

        if (Application.isPlaying) txt.DOKill();
        if (txt.color == color[index]) return;

        txt.color = color[index];

#if UNITY_EDITOR
        if (!Application.isPlaying) UnityEditor.EditorUtility.SetDirty(txt);
#endif
    }

    public void ChangeColorSmooth(int index, float duration)
    {
        if (!Application.isPlaying || duration <= 0f)
        {
            ChangeColor(index);
            return;
        }

        TMP_Text txt = TargetText;
        if (txt == null || color == null || index < 0 || index >= color.Length) return;

        txt.DOKill();
        txt.DOColor(color[index], duration).SetUpdate(true);
    }
}
