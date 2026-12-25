using System;
using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;

public class CleaningSurface : MonoBehaviour, ICleanSurface, IInteractObject, IDragObject
{
    [Header("Shader Setting")]
    [SerializeField] private Shader paintingShader;
    [SerializeField] private Shader maskShader;
    [SerializeField] private bool isFullShader = false;
    private RenderTexture paintingMap;
    private RenderTexture visualSubMaskMap;
    private RenderTexture maskMap;
    private Material paintingMaterial;
    private Material maskMaterial;
    private Material paintableMaterial;
    private Renderer rend;
    private Mesh mesh;
    private CommandBuffer cb;

    [Header("Mask Color Setting")]
    [SerializeField] private Color paintingColor = Color.white;

    [Header("Computeshader components")]
    [SerializeField] private ComputeShader progressShader;
    private ComputeBuffer cBuffer;
    private int[] analysisResult;
    private int kernelMain, kernelInit, kernelDilate;
    private bool canDilateSubMask;
    public int maskPixel = 0;
    public int paintedPixel = 0;
    public float progress = 0;
    public bool isDirtRemoved = false;

    [Header("Material Integration")]
    [SerializeField] private float forceClearTreshold = 99f;
    [SerializeField] private string maskTexturePropertyName = "_SubMask";
    [SerializeField] private Texture2D maskTexture;

    public static event Action<ICleanSurface> OnCreated;
    public static event Action<ICleanSurface> OnForceClean;

    private IDragObject parentDragObject;

    private static readonly int ShineActiveId = Shader.PropertyToID("_ShineActive");
    private static readonly int ShineStartTimeId = Shader.PropertyToID("_ShineStartTime");
    private static readonly int ShineOriginId = Shader.PropertyToID("_ShineOrigin");
    private bool isShining = false;

    [Header("Shine Bounce Setting")]
    [SerializeField] private float bounceDuration = 0.45f;
    [SerializeField] private float bounceStrength = 0.15f; // Seberapa kuat membesarnya
    [SerializeField] private int bounceFrequency = 2;      // Jumlah pantulan

    private Vector3 originalScale;
    private Coroutine bounceCoroutine;

    private void Awake()
    {
        originalScale = transform.localScale;
        if (transform.parent != null)
        {
            parentDragObject = transform.parent.GetComponentInParent<IDragObject>();
        }
    }

    void Start()
    {
        SetupShader();
        maskPixel = CalculateTexture(maskMap);
        OnCreated?.Invoke(this);
    }

    private void SetupShader()
    {
        rend = GetComponent<Renderer>();
        mesh = GetComponent<MeshFilter>().sharedMesh;

        paintingMaterial = new Material(paintingShader);
        maskMaterial = new Material(maskShader);
        paintableMaterial = rend.material;

        canDilateSubMask = SystemInfo.supportsComputeShaders && progressShader != null && progressShader.HasKernel("CSDilateSubMask");
        if (canDilateSubMask)
        {
            kernelDilate = progressShader.FindKernel("CSDilateSubMask");
        }

        paintingMap = CreateRenderTexture(2048);
        maskMap = CreateRenderTexture(2048);
        if (canDilateSubMask)
        {
            visualSubMaskMap = CreateRenderTexture(2048, enableRandomWrite: true);
        }

        if (!isFullShader)
        {
            maskMaterial.SetTexture("_MaskTexture", maskTexture);
            paintingMaterial.SetTexture("_MaskTexture", maskTexture);
            paintableMaterial.SetTexture("_Mask", maskTexture);
        }

        cb = new CommandBuffer { name = $"SurfaceWorldPainter-{name}" };

        cb.SetRenderTarget(paintingMap);
        cb.ClearRenderTarget(true, true, Color.black);

        if (visualSubMaskMap != null)
        {
            cb.SetRenderTarget(visualSubMaskMap);
            cb.ClearRenderTarget(true, true, Color.black);
        }

        cb.SetRenderTarget(maskMap);
        cb.ClearRenderTarget(true, true, Color.black);
        for (int i = 0; i < mesh.subMeshCount; i++)
        {
            cb.DrawMesh(mesh, transform.localToWorldMatrix, maskMaterial, i, 0);
        }

        Graphics.ExecuteCommandBuffer(cb);
        cb.Clear();

        paintableMaterial.SetTexture(maskTexturePropertyName, visualSubMaskMap != null ? visualSubMaskMap : paintingMap);
        if (isFullShader)
        {
            // Entire mesh is cleanable: keep _Mask white so bilinear UV seam lookups never blend black gutter
            paintableMaterial.SetTexture("_Mask", Texture2D.whiteTexture);
            paintingMaterial.SetTexture("_MaskTexture", maskMap);
        }

        paintableMaterial.SetFloat(ShineStartTimeId, 0);
        paintableMaterial.SetFloat(ShineActiveId, 0);
    }

    private RenderTexture CreateRenderTexture(int size, bool enableRandomWrite = false)
    {
        RenderTexture rt = new RenderTexture(size, size, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear)
        {
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp,
            enableRandomWrite = enableRandomWrite
        };
        rt.Create();
        return rt;
    }

    private void DilateSubMask()
    {
        if (!canDilateSubMask || visualSubMaskMap == null) return;

        progressShader.SetInt("_TexSize", paintingMap.width);
        progressShader.SetTexture(kernelDilate, "InputImage", paintingMap);
        progressShader.SetTexture(kernelDilate, "MaskImage", maskMap);
        progressShader.SetTexture(kernelDilate, "DilatedOutput", visualSubMaskMap);

        int groupsX = Mathf.CeilToInt(paintingMap.width / 8f);
        int groupsY = Mathf.CeilToInt(paintingMap.height / 8f);
        progressShader.Dispatch(kernelDilate, groupsX, groupsY, 1);
    }

    int CalculateTexture(RenderTexture rt)
    {
        kernelMain = progressShader.FindKernel("CSMain");
        kernelInit = progressShader.FindKernel("CSInit");
        cBuffer = new ComputeBuffer(1, sizeof(int));
        analysisResult = new int[1];

        progressShader.SetTexture(kernelMain, "InputImage", rt);
        progressShader.SetTexture(kernelInit, "InputImage", rt);
        progressShader.SetBuffer(kernelMain, "ResultBuffer", cBuffer);
        progressShader.SetBuffer(kernelInit, "ResultBuffer", cBuffer);

        progressShader.Dispatch(kernelInit, 1, 1, 1);
        progressShader.Dispatch(kernelMain, rt.width / 8, rt.height / 8, 1);

        cBuffer.GetData(analysisResult);

        cBuffer.Release();
        cBuffer = null;

        return analysisResult[0];
    }

    public void CleanSurface(Vector3 hitPoint, Texture2D brush, Vector3 hitNormal, Vector3 direction, float scale = 0.5f, float strength = 0.5f)
    {
        var tempPercentage = paintedPixel;

        paintingMaterial.SetTexture("_BrushTexture", brush);
        paintingMaterial.SetVector("_BrushPosition", hitPoint);
        paintingMaterial.SetVector("_PaintDirection", hitNormal);
        paintingMaterial.SetFloat("_BrushScale", scale);
        paintingMaterial.SetFloat("_BrushStrength", strength);
        paintingMaterial.SetColor("_PaintingColor", paintingColor);
        paintingMaterial.SetVector("_ToolDirection", direction);

        cb.Clear();
        cb.SetRenderTarget(paintingMap);
        for (int i = 0; i < mesh.subMeshCount; i++)
        {
            cb.DrawMesh(mesh, transform.localToWorldMatrix, paintingMaterial, i, 0);
        }
        Graphics.ExecuteCommandBuffer(cb);

        DilateSubMask();
        paintedPixel = CalculateTexture(paintingMap);
        isDirtRemoved = paintedPixel > tempPercentage;

        float currentProgress = GetCleaningProgress();
        if (currentProgress >= forceClearTreshold)
        {
            ForceClean();
            OnForceClean?.Invoke(this);
        }
        else if (currentProgress >= 100f)
        {
            SetShine(true);
        }
    }

    public float GetCleaningProgress()
    {
        if (maskPixel == 0) return 0f;
        float currentProgress = ((float)paintedPixel / maskPixel) * 100f;
        progress = Mathf.Clamp(currentProgress, 0f, 100f);
        return progress;
    }

    public bool IsCleanable()
    {
        var parent = GetComponentInParent<IClean>();
        if (parent != null) return parent.IsCleanable();
        return false;
    }

    private void OnDestroy()
    {
        if (paintingMap != null) paintingMap.Release();
        if (visualSubMaskMap != null) visualSubMaskMap.Release();
        if (maskMap != null) maskMap.Release();
        if (paintingMaterial != null) Destroy(paintingMaterial);
        if (maskMaterial != null) Destroy(maskMaterial);
        cb?.Release();
    }

    public void ForceClean()
    {
        if (cb != null && paintingMap != null)
        {
            cb.Clear();
            cb.SetRenderTarget(paintingMap);
            cb.ClearRenderTarget(true, true, paintingColor);
            if (visualSubMaskMap != null)
            {
                cb.SetRenderTarget(visualSubMaskMap);
                cb.ClearRenderTarget(true, true, paintingColor);
            }
            Graphics.ExecuteCommandBuffer(cb);
            paintableMaterial.SetFloat("_DirtStrength", 0f);

            paintedPixel = maskPixel;
            progress = 100f;

            SetShine(true);
        }
    }

    public void SetShine(bool isActive, Vector3? origin = null)
    {
        if (paintableMaterial == null) return;

        if (isActive)
        {
            if (isShining) return;
            isShining = true;

            Vector3 shineOrigin = origin ?? rend.bounds.center;
            paintableMaterial.SetVector(ShineOriginId, shineOrigin);
            paintableMaterial.SetFloat(ShineStartTimeId, Time.time);
            paintableMaterial.SetFloat(ShineActiveId, 1f);

            // Trigger efek bounce
            if (bounceCoroutine != null) StopCoroutine(bounceCoroutine);
            bounceCoroutine = StartCoroutine(BounceRoutine());
        }
        else
        {
            isShining = false;
            paintableMaterial.SetFloat(ShineActiveId, 0f);
        }

        AudioEvents.TriggerPlayCustomSFX(Modules.SoundSystems.AudioKey.SFX_Shining);
    }

    private IEnumerator BounceRoutine()
    {
        float elapsed = 0f;

        while (elapsed < bounceDuration)
        {
            elapsed += Time.deltaTime;
            float t = elapsed / bounceDuration;

            // Efek pantulan yang makin lama makin mereda (damped sine wave)
            float damper = 1f - t;
            float bounce = Mathf.Sin(t * Mathf.PI * bounceFrequency * 2f) * bounceStrength * damper;

            transform.localScale = originalScale * (1f + bounce);
            yield return null;
        }

        transform.localScale = originalScale;
        bounceCoroutine = null;
    }

    public void OnInteractDetected() { }
    public void OnInteractEnded() { }
    public void SetColliderEnable(bool isActive) { }

    public void OnDragStarted(Vector3 worldPos) => parentDragObject?.OnDragStarted(worldPos);
    public void OnDragPerformed(Vector3 worldPos) => parentDragObject?.OnDragPerformed(worldPos);
    public void OnDragEnded(Vector3 worldPos) => parentDragObject?.OnDragEnded(worldPos);

    public void ShowClue(bool isShowing)
    {
        if (isShowing)
        {
            paintableMaterial.SetFloat("_ClueStrength", 1);
        }
        else
        {
            paintableMaterial.SetFloat("_ClueStrength", 0);
        }
    }

    public bool IsDustRemoved()
    {
        if (progress == 100) return false;
        return isDirtRemoved;
    }

    // private void OnGUI()
    // {
    //     GUI.DrawTexture(new Rect(10, 10, 256, 256), maskMap, ScaleMode.ScaleToFit, false, 1);
    //     GUI.DrawTexture(new Rect(10, 400, 256, 256), paintingMap, ScaleMode.ScaleToFit, false, 1);
    // }
}