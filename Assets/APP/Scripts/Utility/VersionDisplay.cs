using TMPro;
using UnityEngine;

public class VersionDisplay : MonoBehaviour
{
    [SerializeField] private TMP_Text textVersion;

    private void Awake()
    {
        if (textVersion == null) TryGetComponent(out textVersion);
        if (textVersion != null)
        {
            textVersion.text = $"Version: {Application.version}";
        }
    }
}
