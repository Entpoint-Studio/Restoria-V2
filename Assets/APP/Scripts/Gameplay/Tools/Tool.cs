using System;
using DG.Tweening;
using Modules.SoundSystems;
using UnityEngine;

public abstract class Tool : MonoBehaviour, IInteractObject, IToolObject, IPressObject
{
    [Header("Brush Information")]
    [SerializeField] private ToolType toolType;
    [SerializeField] private Outline outline;

    [Header("Animation Settings")]
    [SerializeField] protected float returnAnimDuration = 0.5f;
    [SerializeField] protected float followMouseSpeed = 0.1f;
    [SerializeField] protected float SurfaceMoveSpeed = 0.1f;
    [SerializeField] protected float SurfaceRotateSpeed = 0.1f;

    [Header("Initial Placement")]
    // [SerializeField] protected ToolOrigin origin;
    protected Vector3 initialPosition;
    protected Quaternion initialRotation;
    protected Collider col;
    protected Sequence returnSequence;
    protected bool isReturning;
    protected bool isUsed;
    private bool hasInitializedTransform;
    private int currentAudioId = -1;

    [Header("Audio settings")]
    [SerializeField] protected AudioKey audioKey;
    [SerializeField] protected SoundType soundType;

    [Header("Animation Settings")]
    [SerializeField] protected Animator animator;

    protected virtual void Awake()
    {
        initialPosition = transform.position;
        initialRotation = transform.rotation;
        hasInitializedTransform = true;
        col = GetComponent<Collider>();
        if (animator != null) animator.enabled = false;
    }

    protected virtual void OnEnable()
    {
        TutorialService.OnTutorialHighlightOn += HandleTutorialHighlightOn;
        TutorialService.OnTutorialHighlightOff += HandleTutorialHighlightOff;
    }

    protected virtual void OnDisable()
    {
        TutorialService.OnTutorialHighlightOn -= HandleTutorialHighlightOn;
        TutorialService.OnTutorialHighlightOff -= HandleTutorialHighlightOff;

        returnSequence?.Kill();
        returnSequence = null;
        transform.DOKill();
        isReturning = false;
        isUsed = false;
        if (animator != null) animator.enabled = false;
        PlaySfx(false);
        PlayVfx(false);

        if (hasInitializedTransform)
        {
            transform.SetPositionAndRotation(initialPosition, initialRotation);
        }
    }

    private void HandleTutorialHighlightOn(ToolType toolType)
    {
        if (this.toolType == toolType) outline.enabled = true;
    }

    private void HandleTutorialHighlightOff(ToolType toolType)
    {
        if (this.toolType == toolType) outline.enabled = false;
    }

    public void OnPressStarted() => PressStarted();
    public void OnPressEnded() => PressEnded();

    public void OnInteractDetected() => InteractDetected();
    public void OnInteractEnded() => InteractEnded();
    public bool IsStickingToSurface => IsStickingToSurface;


    public AudioKey ToolSFX => audioKey;

    public ToolType ToolId => toolType;

    // public IInteractObject GetOrigin() => origin;


    public void SetColliderEnable(bool isActive)
    {
        col.enabled = isActive;
    }

    public void Use()
    {
        // origin.SetColliderEnable(true);
        returnSequence?.Kill();
        returnSequence = null;
        transform.DOKill();
        isReturning = false;
        if (col != null) col.enabled = false;
        isUsed = true;
        if (animator != null) animator.enabled = true;
    }

    public void Return()
    {
        transform.DOKill();
        returnSequence?.Kill();
        returnSequence = null;

        if (col != null) col.enabled = false;

        isUsed = false;
        if (animator != null) animator.enabled = false;
        PlaySfx(false);
        PlayVfx(false);

        if (!gameObject.activeInHierarchy)
        {
            isReturning = false;
            if (hasInitializedTransform)
            {
                transform.SetPositionAndRotation(initialPosition, initialRotation);
            }
            if (col != null) col.enabled = true;
            return;
        }

        isReturning = true;
        returnSequence = DOTween.Sequence();

        returnSequence.Join(transform.DOMove(initialPosition, returnAnimDuration).SetEase(Ease.OutBack).SetUpdate(true));
        returnSequence.Join(transform.DORotateQuaternion(initialRotation, returnAnimDuration).SetEase(Ease.OutBack).SetUpdate(true));

        returnSequence.OnComplete(() =>
        {
            returnSequence = null;
            isReturning = false;
            if (col != null) col.enabled = true;
        });

        // if (origin != null) origin.SetColliderEnable(false);
    }

    public void FollowMouse(Vector3 worldPos)
    {
        if (isReturning) return;
        transform.DOKill();
        transform.DOMove(worldPos, followMouseSpeed).SetEase(Ease.OutQuad);
    }

    public void StickToSurface(Vector3 position, Quaternion rotation)
    {
        if (isReturning) return;

        transform.DOKill();
        transform.DOMove(position, SurfaceMoveSpeed).SetEase(Ease.OutQuad);
        transform.DORotateQuaternion(rotation, SurfaceRotateSpeed).SetEase(Ease.OutQuad);
    }

    protected abstract void InteractDetected();
    protected abstract void InteractEnded();
    protected abstract void PressStarted();
    protected abstract void PressEnded();
    protected abstract void ToolVFX(bool isPlaying);

    public void PlaySfx(bool isPlaying)
    {
        if (soundType == SoundType.Once)
        {
            if (isPlaying)
            {
                SoundSystem.Instance.PlayAudio(audioKey, 1f, false, true, false);
            }
        }
        else
        {
            if (isPlaying)
            {
                bool isAlreadyPlaying = false;
                if (currentAudioId != -1)
                {
                    Audio activeAudio = SoundSystem.Instance.GetAudio(currentAudioId);
                    if (activeAudio != null && activeAudio.IsPlaying)
                    {
                        isAlreadyPlaying = true;
                    }
                }

                if (!isAlreadyPlaying)
                {
                    currentAudioId = SoundSystem.Instance.PlayAudio(audioKey, 1f, true, true, false);
                }
            }
            else
            {
                if (currentAudioId != -1)
                {
                    SoundSystem.Instance.StopAudio(currentAudioId);
                    currentAudioId = -1;
                }
            }
        }
    }

    public void PlayVfx(bool isPlaying) { ToolVFX(isPlaying); }
}