using UnityEngine;
using UnityEngine.Events;

public class FPSDisplay : MonoBehaviour
{
    [SerializeField] private TextAnchor position = TextAnchor.LowerRight;
    [SerializeField] private float updateInterval = 0.5f;
    [Space]
    public FPSUpdateFloatEvent OnUpdateFPSFloat;
    public FPSUpdateStringEvent OnUpdateFPSString;

    private int frameCounter;
    private float timeCounter;
    private float fps;
    private string cachedFpsText = "0.00";

    private int w;
    private int h;
    private readonly GUIStyle style = new GUIStyle();
    private Rect rect;

    private void Awake()
    {
        if (Debug.isDebugBuild)
        {
            DontDestroyOnLoad(gameObject);
        }
        else
        {
            Destroy(gameObject);
        }
    }

    private void Start()
    {
        OnScreenSizeChanged();
    }

    private void OnGUI()
    {
        style.alignment = position;

        if (fps < 10f)
            style.normal.textColor = Color.red;
        else if (fps < 30f)
            style.normal.textColor = Color.yellow;
        else
            style.normal.textColor = Color.green;

        GUI.Label(rect, cachedFpsText, style);
    }

    private void Update()
    {
        if (timeCounter < updateInterval)
        {
            timeCounter += Time.unscaledDeltaTime;
            frameCounter++;
        }
        else
        {
            fps = timeCounter > 0f ? (frameCounter / timeCounter) : 0f;
            cachedFpsText = fps.ToString("F2");

            OnUpdateFPSFloat?.Invoke(fps);
            OnUpdateFPSString?.Invoke(cachedFpsText);

            frameCounter = 0;
            timeCounter = 0f;
        }

        if (w != Screen.width || h != Screen.height)
        {
            OnScreenSizeChanged();
        }
    }

    private void OnScreenSizeChanged()
    {
        w = Screen.width;
        h = Screen.height;
        rect = new Rect(0, 0, w, h);
        style.fontSize = h * 2 / 100;
    }
}

[System.Serializable]
public class FPSUpdateFloatEvent : UnityEvent<float> { }

[System.Serializable]
public class FPSUpdateStringEvent : UnityEvent<string> { }
