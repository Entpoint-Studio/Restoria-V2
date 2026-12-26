using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using DG.Tweening;
using VContainer;

public class Inspection : MonoBehaviour
{
    public float rotateSpeed = 1f;

    private float _initialDistance;

    private Camera _mainCamera;
    private Vector3 _targetPosition;
    private Vector3 _zoomVelocity = Vector3.zero;

    private Vector3 InitialInspectPosition;
    private Quaternion InitialInspectRotation;
    private Vector3 InitialInspectScale;

    public Transform assemblyRoot;
    private bool isContain = false;
    private bool isGameFinished = false;
    private int _assemblingCount = 0;
    private bool isAssembling => _assemblingCount > 0;

    private TutorialService tutorialService;
    private GameConfigData config;
    private GameplayManager gameplayManager;

    private PlaneReference planeReference;
    private ObjectPanningService objectPanningService;

    [Header("Panning Settings")]
    [SerializeField] private float panSpeed = 0.002f;
    [Range(0.05f, 0.45f)]
    [SerializeField] private float viewportPadding = 0.15f;
    [SerializeField] private float requiredTutorialPanOffset = 0.15f;
    [SerializeField] private Renderer sphereRenderer;

    [Header("Camera Clearance")]
    [SerializeField] private float minCameraClearance = 0.1f;

    private readonly List<Renderer> _cachedRenderers = new();

    private bool _isWaitingPanTutorial;
    private Coroutine _panTutorialCoroutine;
    private bool _isWaitingResetPanTutorial;
    private Coroutine _resetPanTutorialCoroutine;

    [Inject]
    public void Construct(TutorialService tutorialService, GameConfigData config, GameplayManager gameplayManager, PlaneReference plane, ObjectPanningService objectPanningService)
    {
        this.tutorialService = tutorialService;
        this.config = config;
        this.gameplayManager = gameplayManager;
        this.planeReference = plane;
        this.objectPanningService = objectPanningService;
        this._zoomVelocity = config.inspectionZoomSpeed * Vector3.one;
    }

    void Start()
    {
        _mainCamera = Camera.main;
        _targetPosition = transform.position;
        InitialInspectPosition = transform.position;
        InitialInspectRotation = transform.rotation;
        InitialInspectScale = transform.localScale;
    }

    void OnEnable()
    {
        InteractionEvents.OnRotatePerformed += OnRotatePerformed;
        InteractionEvents.OnZoomPerformed += OnZoomPerformed;

        AssembleEvents.OnAssemblePerformed += HandleAssemblePerformed;
        AssembleEvents.OnAssembleFinished += HandleAssembleFinished;

        _mainCamera = Camera.main;

        _targetPosition = transform.position;

        _initialDistance = Vector3.Distance(
            _mainCamera.transform.position,
            transform.position
        );

        GameplayUIManager.OnGameWrapped += HandleGameWrapped;

        InteractionEvents.OnPanningPerformed += OnPanningPerformed;
        InteractionEvents.OnPanningReset += OnPanningReset;
    }

    void OnDestroy()
    {
        transform.DOKill();
    }

    void OnDisable()
    {
        if (_panTutorialCoroutine != null)
        {
            StopCoroutine(_panTutorialCoroutine);
            _panTutorialCoroutine = null;
        }
        if (_resetPanTutorialCoroutine != null)
        {
            StopCoroutine(_resetPanTutorialCoroutine);
            _resetPanTutorialCoroutine = null;
        }
        _isWaitingPanTutorial = false;
        _isWaitingResetPanTutorial = false;
        _assemblingCount = 0;

        InteractionEvents.OnRotatePerformed -= OnRotatePerformed;
        InteractionEvents.OnZoomPerformed -= OnZoomPerformed;

        AssembleEvents.OnAssemblePerformed -= HandleAssemblePerformed;
        AssembleEvents.OnAssembleFinished -= HandleAssembleFinished;

        GameplayUIManager.OnGameWrapped -= HandleGameWrapped;

        InteractionEvents.OnPanningPerformed -= OnPanningPerformed;
        InteractionEvents.OnPanningReset -= OnPanningReset;
    }

    void Update()
    {
        bool canClamp = isContain && !isGameFinished && !isAssembling && _mainCamera != null;
        if (canClamp)
        {
            Vector3 clampedTarget = ClampPositionToCameraClearance(_targetPosition, out bool targetWasClamped);
            if (targetWasClamped)
            {
                _targetPosition = clampedTarget;
                planeReference?.SetReferencePosition(_targetPosition);
            }
        }

        Vector3 nextPosition = Vector3.SmoothDamp(
            transform.position,
            _targetPosition,
            ref _zoomVelocity,
            config.inspectionSmoothTime,
            config.inspectionZoomSpeed // Parameter batas kecepatan masuk di sini
        );

        if (canClamp)
        {
            nextPosition = ClampPositionToCameraClearance(nextPosition, out bool actualWasClamped);
            if (actualWasClamped)
            {
                _zoomVelocity = Vector3.zero;
            }
        }

        transform.position = nextPosition;
    }

    public Transform GetAssemblyRoot() => assemblyRoot;

    private void HandleGameWrapped()
    {
        isGameFinished = true;
        FinishPosition();
    }

    public void OnPanningPerformed(Vector2 delta)
    {
        if (gameplayManager.isTutorialAvailable && !tutorialService.CanPanning()) return;

        if (!isContain || isGameFinished || isAssembling) return;
        if (_mainCamera == null) _mainCamera = Camera.main;

        Vector3 move = (_mainCamera.transform.right * delta.x + _mainCamera.transform.up * delta.y) * panSpeed;
        Vector3 nextTargetPos = _targetPosition + move;

        Vector3 viewportPos = _mainCamera.WorldToViewportPoint(nextTargetPos);
        viewportPos.x = Mathf.Clamp(viewportPos.x, viewportPadding, 1f - viewportPadding);
        viewportPos.y = Mathf.Clamp(viewportPos.y, viewportPadding, 1f - viewportPadding);

        _targetPosition = ClampPositionToCameraClearance(_mainCamera.ViewportToWorldPoint(viewportPos), out _);

        planeReference.SetReferencePosition(_targetPosition);

        if (gameplayManager.isTutorialAvailable && tutorialService.CurrentStage == 3 && tutorialService.CurrentModule == 1 && !_isWaitingPanTutorial)
        {
            _isWaitingPanTutorial = true;
            _panTutorialCoroutine = StartCoroutine(AdvanceTutorialStepRoutine(3, 1, () =>
            {
                _isWaitingPanTutorial = false;
                _panTutorialCoroutine = null;
            }));
        }
    }

    public void OnPanningReset()
    {
        if (gameplayManager.isTutorialAvailable && !tutorialService.CanResetPanning()) return;

        if (!isContain || isGameFinished || isAssembling) return;
        if (_mainCamera == null) _mainCamera = Camera.main;

        Vector3 initialViewport = _mainCamera.WorldToViewportPoint(InitialInspectPosition);
        Vector3 currentViewport = _mainCamera.WorldToViewportPoint(_targetPosition);

        currentViewport.x = initialViewport.x;
        currentViewport.y = initialViewport.y;

        _targetPosition = ClampPositionToCameraClearance(_mainCamera.ViewportToWorldPoint(currentViewport), out _);
        planeReference.SetReferencePosition(_targetPosition);

        if (gameplayManager.isTutorialAvailable && tutorialService.CurrentStage == 3 && tutorialService.CurrentModule == 2 && !_isWaitingResetPanTutorial)
        {
            _isWaitingResetPanTutorial = true;
            _resetPanTutorialCoroutine = StartCoroutine(AdvanceTutorialStepRoutine(3, 2, () =>
            {
                _isWaitingResetPanTutorial = false;
                _resetPanTutorialCoroutine = null;
            }));
        }
    }

    private IEnumerator AdvanceTutorialStepRoutine(int expectedStage, int expectedModule, System.Action onFinished)
    {
        yield return new WaitForSeconds(1.5f);

        while (tutorialService != null &&
               tutorialService.CurrentStage == expectedStage &&
               tutorialService.CurrentModule == expectedModule &&
               (!tutorialService.IsTutorialActive || tutorialService.IsProcessing))
        {
            yield return null;
        }

        if (tutorialService != null && tutorialService.CanCompleteStep(expectedStage, expectedModule))
        {
            tutorialService.CompleteAndAdvance(true);
        }
        else
        {
            onFinished?.Invoke();
        }
    }

    public void OnRotatePerformed(Vector2 delta)
    {
        // if (isDragging) return;
        if (gameplayManager.isTutorialAvailable && !tutorialService.CanRotate()) return;

        if (!isContain || isAssembling) return;
        if (_mainCamera == null) return;

        float rotateY = -delta.x;
        float rotateX = delta.y;

        // Axis from camera
        Vector3 cameraRight = _mainCamera.transform.right;
        Vector3 cameraUp = _mainCamera.transform.up;

        // Rotate horizontal (left right)
        transform.Rotate(cameraUp, rotateY, Space.World);

        // Rotate vertical (up down)
        transform.Rotate(cameraRight, rotateX, Space.World);

        _targetPosition = ClampPositionToCameraClearance(_targetPosition, out bool rotatedClamped);
        if (rotatedClamped)
        {
            planeReference?.SetReferencePosition(_targetPosition);
        }

        //rotate tutorial
        if (!tutorialService.IsProcessing && tutorialService.CurrentStage == 0 && tutorialService.CurrentModule == 2)
        {
            //TUTORIAL [CHISEL]
            tutorialService.CompleteAndAdvance(true);
            tutorialService.TriggerHighlight(true, ToolType.Chisel);
        }
    }

    public void OnZoomPerformed(float zoomDelta)
    {
        // if (isDragging) return;
        if (gameplayManager.isTutorialAvailable && !tutorialService.CanZoom()) return;
        if (!isContain || isGameFinished || isAssembling) return;
        if (_mainCamera == null) _mainCamera = Camera.main;

        Vector3 direction = (_targetPosition - _mainCamera.transform.position).normalized;

        float currentDistance = Vector3.Distance(
            _mainCamera.transform.position,
            _targetPosition
        );

        float zoomStepSpeed = 0.05f;
        float targetDistance = currentDistance + (zoomDelta * zoomStepSpeed);

        targetDistance = Mathf.Clamp(targetDistance, gameplayManager.zoomValue, _initialDistance);

        _targetPosition = ClampPositionToCameraClearance(_mainCamera.transform.position + direction * targetDistance, out _);

        planeReference.SetReferencePosition(_targetPosition);

        //zoom tutorial
        if (!tutorialService.IsProcessing && tutorialService.CurrentStage == 0 && tutorialService.CurrentModule == 1)
        {
            //TUTORIAL [ROTATE]
            tutorialService.CompleteAndAdvance(true);
        }
    }

    public void ResetPosition()
    {
        transform.SetPositionAndRotation(InitialInspectPosition, InitialInspectRotation);
        transform.localScale = InitialInspectScale;
        _targetPosition = InitialInspectPosition;
        planeReference.SetReferencePosition(_targetPosition);
        _zoomVelocity = Vector3.zero;
        _assemblingCount = 0;
    }

    public void RotateHorizontally(float deltaX)
    {
        if (isGameFinished)
        {
            if (_mainCamera == null) _mainCamera = Camera.main;
            Vector3 cameraUp = _mainCamera != null ? _mainCamera.transform.up : Vector3.up;
            float rotateY = -deltaX * rotateSpeed * 0.2f;
            transform.Rotate(cameraUp, rotateY, Space.World);
        }
    }

    public void FinishPosition()
    {
        isGameFinished = true;

        transform.DOKill();
        transform.DOMove(InitialInspectPosition, config.inspectionResetDuration).SetEase(Ease.OutBack);
        transform.DORotateQuaternion(Quaternion.Euler(gameplayManager.finalRotation), config.inspectionResetDuration).SetEase(Ease.OutBack);
        transform.DOScale(InitialInspectScale * gameplayManager.finalScaleMultiplier, config.inspectionResetDuration).SetEase(Ease.OutBack);

        _targetPosition = InitialInspectPosition;
        _zoomVelocity = Vector3.zero;
    }

    public void SetSphereRenderer(bool isActive)
    {
        if (sphereRenderer == null) return;
        sphereRenderer.enabled = isActive;
    }

    public void SetInspectionUsage(bool status) => isContain = status;
    private void HandleAssemblePerformed() => _assemblingCount++;
    private void HandleAssembleFinished() => _assemblingCount = Mathf.Max(0, _assemblingCount - 1);

    private Vector3 ClampPositionToCameraClearance(Vector3 candidatePosition, out bool wasClamped)
    {
        wasClamped = false;
        if (_mainCamera == null || assemblyRoot == null) return candidatePosition;

        Transform camTf = _mainCamera.transform;
        Vector3 camPos = camTf.position;
        Vector3 camForward = camTf.forward;

        float maxReach = ComputeForwardReachTowardCamera();
        float minPivotDepth = _mainCamera.nearClipPlane + minCameraClearance + maxReach;

        Vector3 offset = candidatePosition - camPos;
        float currentDepth = Vector3.Dot(offset, camForward);
        if (currentDepth >= minPivotDepth) return candidatePosition;

        wasClamped = true;

        float sqrDist = offset.sqrMagnitude;
        if (sqrDist > 1e-6f)
        {
            Vector3 rayDir = offset / Mathf.Sqrt(sqrDist);
            float cosTheta = Vector3.Dot(rayDir, camForward);
            if (cosTheta > 0.15f)
            {
                return camPos + rayDir * (minPivotDepth / cosTheta);
            }
        }

        return candidatePosition + camForward * (minPivotDepth - currentDepth);
    }

    private float ComputeForwardReachTowardCamera()
    {
        Vector3 camForward = _mainCamera.transform.forward;
        Vector3 pivotPos = transform.position;
        float maxReach = 0f;

        assemblyRoot.GetComponentsInChildren(false, _cachedRenderers);
        for (int i = 0; i < _cachedRenderers.Count; i++)
        {
            Renderer r = _cachedRenderers[i];
            if (r == null || !r.enabled) continue;
            if (!(r is MeshRenderer) && !(r is SkinnedMeshRenderer)) continue;

            float reach;
            if (r is MeshRenderer && r.TryGetComponent(out MeshFilter mf) && mf.sharedMesh != null)
            {
                Bounds localBounds = mf.sharedMesh.bounds;
                Transform rt = r.transform;
                Vector3 centerOffset = rt.TransformPoint(localBounds.center) - pivotPos;
                Vector3 ext = localBounds.extents;
                float halfExtentAlongForward =
                    Mathf.Abs(Vector3.Dot(camForward, rt.TransformVector(ext.x, 0f, 0f))) +
                    Mathf.Abs(Vector3.Dot(camForward, rt.TransformVector(0f, ext.y, 0f))) +
                    Mathf.Abs(Vector3.Dot(camForward, rt.TransformVector(0f, 0f, ext.z)));
                reach = Vector3.Dot(-camForward, centerOffset) + halfExtentAlongForward;
            }
            else
            {
                Bounds worldBounds = r.bounds;
                Vector3 centerOffset = worldBounds.center - pivotPos;
                Vector3 ext = worldBounds.extents;
                float halfExtentAlongForward =
                    Mathf.Abs(camForward.x) * ext.x +
                    Mathf.Abs(camForward.y) * ext.y +
                    Mathf.Abs(camForward.z) * ext.z;
                reach = Vector3.Dot(-camForward, centerOffset) + halfExtentAlongForward;
            }

            if (reach > maxReach)
            {
                maxReach = reach;
            }
        }

        return maxReach;
    }

}