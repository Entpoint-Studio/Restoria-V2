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
    private bool isAssembling = false;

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

    private bool _isWaitingPanTutorial;
    private Tween _panTutorialTween;
    private bool _isWaitingResetPanTutorial;
    private Tween _resetPanTutorialTween;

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
        _panTutorialTween?.Kill();
        _resetPanTutorialTween?.Kill();
    }

    void OnDisable()
    {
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
        // if (isDragging) return;
        // transform.position = Vector3.SmoothDamp(
        //     transform.position,
        //     _targetPosition,
        //     ref _zoomVelocity,
        //     config.inspectionSmoothTime
        // );
        transform.position = Vector3.SmoothDamp(
            transform.position,
            _targetPosition,
            ref _zoomVelocity,
            config.inspectionSmoothTime,
            config.inspectionZoomSpeed // Parameter batas kecepatan masuk di sini
        );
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

        _targetPosition = _mainCamera.ViewportToWorldPoint(viewportPos);

        planeReference.SetReferencePosition(_targetPosition);

        if (gameplayManager.isTutorialAvailable && tutorialService.CurrentStage == 3 && tutorialService.CurrentModule == 1 && !_isWaitingPanTutorial)
        {
            _isWaitingPanTutorial = true;
            _panTutorialTween = DOVirtual.DelayedCall(1.5f, () =>
            {
                tutorialService.CompleteAndAdvance(true);
            });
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

        _targetPosition = _mainCamera.ViewportToWorldPoint(currentViewport);
        planeReference.SetReferencePosition(_targetPosition);

        if (gameplayManager.isTutorialAvailable && tutorialService.CurrentStage == 3 && tutorialService.CurrentModule == 2 && !_isWaitingResetPanTutorial)
        {
            _isWaitingResetPanTutorial = true;
            _resetPanTutorialTween = DOVirtual.DelayedCall(1.5f, () =>
            {
                tutorialService.CompleteAndAdvance(true);
            });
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

        _targetPosition = _mainCamera.transform.position + direction * targetDistance;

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
    private void HandleAssemblePerformed() => isAssembling = true;
    private void HandleAssembleFinished() => isAssembling = false;

}