using System;
using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(CanvasScaler))]
public class CanvasWidthAndHeightController : MonoBehaviour
{
    public static event Action OnResolutionChanged;

    private CanvasScaler _canvasScaler;
    private int _lastScreenWidth;
    private int _lastScreenHeight;

    private void Start()
    {
        _canvasScaler = GetComponent<CanvasScaler>();
        UpdateCanvasScaler();
    }

    private void Update()
    {
        if (Screen.width != _lastScreenWidth || Screen.height != _lastScreenHeight)
        {
            UpdateCanvasScaler();
        }
    }

    public void UpdateCanvasScaler()
    {
        if (_canvasScaler == null) return;

        _canvasScaler.matchWidthOrHeight = CalculateMatchFloatValue();

        _lastScreenWidth = Screen.width;
        _lastScreenHeight = Screen.height;
        OnResolutionChanged?.Invoke();
    }

    public float CalculateMatchFloatValue()
    {
        if (Screen.height <= 0) return 0.5f;

        float value = ((float)Screen.width / Screen.height) - 1f;

        if (value < 0.35f)
            value = 0f;
        else if (value > 0.85f)
            value = 1f;

        return value;
    }
}
