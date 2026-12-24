using UnityEngine;
using TMPro;

[RequireComponent(typeof(TMP_Text))]
public class TextFontChanger : MonoBehaviour, IThemeStyleable
{
    [SerializeField] private TMP_FontAsset[] availableFonts;
    [SerializeField] private TMP_Text targetText;

    private TMP_Text TargetText
    {
        get
        {
            if (targetText == null) TryGetComponent(out targetText);
            return targetText;
        }
    }

#if UNITY_EDITOR
    private void OnValidate()
    {
        if (targetText == null) TryGetComponent(out targetText);
    }
#endif

    public void ApplyTheme(int styleIndex, float duration)
    {
        ChangeFont(styleIndex);
    }

    public void ChangeFont(int fontIndex)
    {
        TMP_Text txt = TargetText;
        if (txt == null || availableFonts == null || fontIndex < 0 || fontIndex >= availableFonts.Length)
            return;

        if (availableFonts[fontIndex] != null && txt.font != availableFonts[fontIndex])
        {
            txt.font = availableFonts[fontIndex];
#if UNITY_EDITOR
            if (!Application.isPlaying) UnityEditor.EditorUtility.SetDirty(txt);
#endif
        }
    }
}
