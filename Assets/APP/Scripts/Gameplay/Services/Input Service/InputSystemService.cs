using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.EnhancedTouch;
using VContainer;
using VContainer.Unity;
using Touch = UnityEngine.InputSystem.EnhancedTouch.Touch;

public class InputSystemService : IInitializable, IDisposable, ITickable
{
    private readonly PlayerInputSystem inputSystem;
    private readonly GameConfigData config;
    private GameInput Input => inputSystem.Input;

    public event Action<Vector2> OnMouseMoved;

    public event Action<Vector2> OnLeftPressStarted;
    public event Action<Vector2> OnLeftPressEnded;
    public event Action OnRightPressStarted;
    public event Action OnRightPressEnded;
    public event Action<float> OnScrollPerformed;
    public event Action OnPlayerKeycodeEscapePerformed;
    public event Action OnPlayerKeycodeEnterPerformed;
    public event Action OnPlayerKeycodeTabPerformed;
    public event Action OnPlayerKeycodeTabCanceled;
    public event Action OnPlayerMiddleClickPerformed;
    public event Action OnPlayerMiddleClickCanceled;

    public event Action OnUIKeycodeEnterPerformed;
    public event Action OnUIKeycodeEscapePerformed;
    public event Action OnUIKeycodeRPerformed;
    public event Action OnUIKeycodeArrowRightPerformed;
    public event Action OnUIKeycodeArrowLeftPerformed;
    public event Action OnUIKeycodeSpaceStarted;
    public event Action OnUIKeycodeSpaceCanceled;

    private float previousPinchDistance;

    [Inject]
    public InputSystemService(PlayerInputSystem inputSystem, GameConfigData config)
    {
        this.inputSystem = inputSystem;
        this.config = config;
    }

    public void Initialize()
    {
        EnhancedTouchSupport.Enable();

#if UNITY_EDITOR
        TouchSimulation.Enable();
#endif

        Input.Player.Press.started += HandleLeftPressStarted;
        Input.Player.Press.canceled += HandleLeftPressCanceled;
        Input.Player.SecondaryPress.started += HandleRightPressStarted;
        Input.Player.SecondaryPress.canceled += HandleRightPressCanceled;
        Input.Player.ScreenPos.performed += HandleMouseMoved;
        Input.Player.Scroll.performed += HandleScrollPerformed;
        Input.Player.KeycodeEscape.performed += HandlePlayerKeycodeEscapePerformed;
        Input.Player.KeycodeEnter.performed += HandlePlayerKeycodeEnterPerformed;
        Input.Player.KeycodeTab.performed += HandlePlayerKeycodeTabPerformed;
        Input.Player.KeycodeTab.canceled += HandlePlayerKeycodeTabCanceled;
        Input.Player.MiddleClick.started += HandleMiddleClickPerformed;
        Input.Player.MiddleClick.canceled += HandleMiddleClickCanceled;



        Input.UI.KeycodeEnter.performed += HandleUIKeycodeEnterPerformed;
        Input.UI.KeycodeEscape.performed += HandleUIKeycodeEscapePerformed;
        Input.UI.KeycodeR.performed += HandleUIKeycodeRPerformed;
        Input.UI.KeycodeArrowRight.performed += HandleUIKeycodeArrowRightPerformed;
        Input.UI.KeycodeArrowLeft.performed += HandleUIKeycodeArrowLeftPerformed;
        Input.UI.KeycodeSpace.started += HandleUIKeycodeSpaceStarted;
        Input.UI.KeycodeSpace.canceled += HandleUIKeycodeSpaceCanceled;
    }

    public void Dispose()
    {
        EnhancedTouchSupport.Disable();

#if UNITY_EDITOR
        TouchSimulation.Disable();
#endif

        Input.Player.Press.started -= HandleLeftPressStarted;
        Input.Player.Press.canceled -= HandleLeftPressCanceled;
        Input.Player.SecondaryPress.started -= HandleRightPressStarted;
        Input.Player.SecondaryPress.canceled -= HandleRightPressCanceled;
        Input.Player.ScreenPos.performed -= HandleMouseMoved;
        Input.Player.Scroll.performed -= HandleScrollPerformed;
        Input.Player.KeycodeEscape.performed -= HandlePlayerKeycodeEscapePerformed;
        Input.Player.KeycodeEnter.performed -= HandlePlayerKeycodeEnterPerformed;
        Input.Player.KeycodeTab.performed -= HandlePlayerKeycodeTabPerformed;
        Input.Player.KeycodeTab.canceled -= HandlePlayerKeycodeTabCanceled;
        Input.Player.MiddleClick.started -= HandleMiddleClickPerformed;
        Input.Player.MiddleClick.canceled -= HandleMiddleClickCanceled;

        Input.UI.KeycodeEnter.performed -= HandleUIKeycodeEnterPerformed;
        Input.UI.KeycodeEscape.performed -= HandleUIKeycodeEscapePerformed;
        Input.UI.KeycodeR.performed -= HandleUIKeycodeRPerformed;
        Input.UI.KeycodeArrowRight.performed -= HandleUIKeycodeArrowRightPerformed;
        Input.UI.KeycodeArrowLeft.performed -= HandleUIKeycodeArrowLeftPerformed;
        Input.UI.KeycodeSpace.started -= HandleUIKeycodeSpaceStarted;
        Input.UI.KeycodeSpace.canceled -= HandleUIKeycodeSpaceCanceled;
    }

    private void HandleMiddleClickCanceled(InputAction.CallbackContext context)
    {
        OnPlayerMiddleClickCanceled?.Invoke();
    }

    private void HandleMiddleClickPerformed(InputAction.CallbackContext context)
    {
        OnPlayerMiddleClickPerformed?.Invoke();
    }

    public void Tick()
    {
#if UNITY_EDITOR || UNITY_IOS || UNITY_ANDROID
        if (Touch.activeTouches.Count == 2)
        {
            Touch touch0 = Touch.activeTouches[0];
            Touch touch1 = Touch.activeTouches[1];

            float currentPinchDistance = Vector2.Distance(touch0.screenPosition, touch1.screenPosition);

            if (touch0.phase == UnityEngine.InputSystem.TouchPhase.Began || touch1.phase == UnityEngine.InputSystem.TouchPhase.Began)
            {
                previousPinchDistance = currentPinchDistance;
            }
            else if (touch0.phase == UnityEngine.InputSystem.TouchPhase.Moved || touch1.phase == UnityEngine.InputSystem.TouchPhase.Moved)
            {
                float pinchDelta = currentPinchDistance - previousPinchDistance;
                float dpi = Screen.dpi > 0 ? Screen.dpi : 160f;
                float normalizedPinchDelta = pinchDelta / dpi;

                OnScrollPerformed?.Invoke(-normalizedPinchDelta * config.inspectionPinchSensitivity);

                previousPinchDistance = currentPinchDistance;
            }
        }
#endif
    }

    public void ChangeInputState(InputStateType state) => inputSystem.ChangeInputState(state);
    private void HandleLeftPressStarted(InputAction.CallbackContext context) => OnLeftPressStarted?.Invoke(GetMousePosition());
    private void HandleLeftPressCanceled(InputAction.CallbackContext context) => OnLeftPressEnded?.Invoke(GetMousePosition());
    private void HandleRightPressStarted(InputAction.CallbackContext context) => OnRightPressStarted?.Invoke();
    private void HandleRightPressCanceled(InputAction.CallbackContext context) => OnRightPressEnded?.Invoke();
    private void HandleMouseMoved(InputAction.CallbackContext context)
    {
        Vector2 vectorValue = context.ReadValue<Vector2>();
        OnMouseMoved?.Invoke(vectorValue);
        InteractionEvents.OnMouseMoved?.Invoke(vectorValue);
    }
    private void HandleScrollPerformed(InputAction.CallbackContext context) => OnScrollPerformed?.Invoke(context.ReadValue<float>());
    private void HandlePlayerKeycodeEscapePerformed(InputAction.CallbackContext context) => OnPlayerKeycodeEscapePerformed?.Invoke();
    private void HandlePlayerKeycodeEnterPerformed(InputAction.CallbackContext context) => OnPlayerKeycodeEnterPerformed?.Invoke();
    private void HandlePlayerKeycodeTabPerformed(InputAction.CallbackContext context)
    {
        OnPlayerKeycodeTabPerformed?.Invoke();
        InteractionEvents.OnTabPerformed?.Invoke();
    }
    private void HandlePlayerKeycodeTabCanceled(InputAction.CallbackContext context)
    {
        OnPlayerKeycodeTabCanceled?.Invoke();
        InteractionEvents.OnTabCanceled?.Invoke();
    }
    private void HandleUIKeycodeEnterPerformed(InputAction.CallbackContext context) => OnUIKeycodeEnterPerformed?.Invoke();
    private void HandleUIKeycodeEscapePerformed(InputAction.CallbackContext context) => OnUIKeycodeEscapePerformed?.Invoke();
    private void HandleUIKeycodeRPerformed(InputAction.CallbackContext context) => OnUIKeycodeRPerformed?.Invoke();
    private void HandleUIKeycodeArrowRightPerformed(InputAction.CallbackContext context) => OnUIKeycodeArrowRightPerformed?.Invoke();
    private void HandleUIKeycodeArrowLeftPerformed(InputAction.CallbackContext context) => OnUIKeycodeArrowLeftPerformed?.Invoke();
    private void HandleUIKeycodeSpaceStarted(InputAction.CallbackContext context) => OnUIKeycodeSpaceStarted?.Invoke();
    private void HandleUIKeycodeSpaceCanceled(InputAction.CallbackContext context) => OnUIKeycodeSpaceCanceled?.Invoke();

    public Vector2 GetMousePosition()
    {
        if (Pointer.current != null)
        {
            Vector2 startPosition = Pointer.current.position.ReadValue();
            return startPosition;
        }

        return Vector2.zero;
    }
}