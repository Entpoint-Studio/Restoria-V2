using Modules;
using UnityEngine;

public class ToolBrush : Tool, IBrushTool
{
    [Header("Brush Setting (Optional)")]
    [SerializeField] private Texture2D brushTexture;
    [Range(0, 1)][SerializeField] private float brushScale = 0.5f;
    [Range(0, 1)][SerializeField] private float brushStrength = 0.5f;
    [SerializeField] private Color paintingColor = Color.white;
    [SerializeField] private float brushDepth = 0.03f;

    [Header("Animation Smoothing")]
    [SerializeField] private float animationSmoothSpeed = 10f;
    private float currentMoveX = 0f;
    private float currentMoveY = 0f;
    private float targetMoveX = 0f;
    private float targetMoveY = 0f;

    [Header("VFX")]
    [SerializeField] private ParticleSystem smokeVFX;
    [SerializeField] private ParticleSystem dustVFX;
    private Vector3 lastPosition;

    private readonly int MoveHorizontal = Animator.StringToHash("MoveHorizontal");
    private readonly int MoveVertical = Animator.StringToHash("MoveVertical");

    protected override void Awake()
    {
        base.Awake();
        DisableVfxPlayOnAwake(smokeVFX);
        DisableVfxPlayOnAwake(dustVFX);
        SetVfxState(false, true);
        lastPosition = transform.position;
    }

    protected override void OnEnable()
    {
        base.OnEnable();
        DisableVfxPlayOnAwake(smokeVFX);
        DisableVfxPlayOnAwake(dustVFX);
        SetVfxState(false, true);
        currentMoveX = 0f;
        currentMoveY = 0f;
        targetMoveX = 0f;
        targetMoveY = 0f;
        lastPosition = transform.position;
    }

    protected override void OnDisable()
    {
        SetVfxState(false, true);
        base.OnDisable();
    }

    private static void DisableVfxPlayOnAwake(ParticleSystem vfx)
    {
        if (vfx == null) return;
        var main = vfx.main;
        main.playOnAwake = false;
    }

    private void Update()
    {
        Vector3 delta = transform.position - lastPosition;
        Vector2 movement = new Vector2(delta.x, delta.y);

        if (movement.magnitude < 0.0001f)
        {
            movement = Vector2.zero;
        }
        else
        {
            movement = movement.normalized;
        }

        targetMoveX = movement.x;
        targetMoveY = movement.y;

        lastPosition = transform.position;

        if (animator != null && animator.isActiveAndEnabled)
        {
            currentMoveX = Mathf.Lerp(currentMoveX, targetMoveX, Time.deltaTime * animationSmoothSpeed);
            currentMoveY = Mathf.Lerp(currentMoveY, targetMoveY, Time.deltaTime * animationSmoothSpeed);

            animator.SetFloat(MoveHorizontal, currentMoveX);
            animator.SetFloat(MoveVertical, currentMoveY);
        }
    }

    protected override void InteractDetected() { }
    protected override void InteractEnded() { }
    protected override void PressEnded() { }
    protected override void PressStarted() { }

    private void SetVfxState(bool isPlaying, bool clearImmediate = false)
    {
        ToggleParticle(smokeVFX, isPlaying, clearImmediate);
        ToggleParticle(dustVFX, isPlaying, clearImmediate);
    }

    private void ToggleParticle(ParticleSystem vfx, bool isPlaying, bool clearImmediate)
    {
        if (vfx == null) return;

        if (isPlaying)
        {
            if (!vfx.isEmitting)
            {
                vfx.Play();
            }
        }
        else
        {
            if (vfx.isEmitting || clearImmediate)
            {
                var stopBehavior = clearImmediate
                    ? ParticleSystemStopBehavior.StopEmittingAndClear
                    : ParticleSystemStopBehavior.StopEmitting;

                vfx.Stop(true, stopBehavior);
            }
        }
    }

    protected override void ToolVFX(bool isPlaying)
    {
        SetVfxState(isPlaying);
    }

    public Texture2D GetBrush => brushTexture;
    public float BrushScale => brushScale;
    public float BrushStrength => brushStrength;
    public Color BrushColor => paintingColor;
    public Transform BrushTransform => transform;
    public float BrushDepth => brushDepth;
}