using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Users;
using System;
using System.Collections.Generic;

public enum CursorState
{
    DefaultRounded,
    Crosshair,
    GrabClose,
    GrabOpen,
    Hover,
    Rotate
}

public enum CursorAlignment
{
    TopLeft,
    Center,
    Custom
}

[Serializable]
public struct CursorConfig
{
    public CursorState state;
    public Texture2D texture;

    [Header("Hotspot Settings")]
    public CursorAlignment alignment;

    public Vector2 customClickPosition;

    public Vector2 GetHotspot()
    {
        if (texture == null) return Vector2.zero;

        switch (alignment)
        {
            case CursorAlignment.Center: return new Vector2(texture.width / 2f, texture.height / 2f);
            case CursorAlignment.TopLeft: return Vector2.zero;
            case CursorAlignment.Custom:
            default: return customClickPosition;
        }
    }
}

public class CursorController : MonoBehaviour
{
    public static CursorController instance;

    [Header("Cursor Configurations")]
    [SerializeField] private List<CursorConfig> cursorConfigs = new List<CursorConfig>();
    [SerializeField] private bool hideOnController = true;

    private readonly Dictionary<CursorState, CursorConfig> _configMap = new Dictionary<CursorState, CursorConfig>();
    private PlayerInput playerInput;
    private bool usingController;
    private bool cursorVisible = true;

    private CursorState currentState = CursorState.DefaultRounded;
    private CursorState _lastAppliedVisualState;
    private bool _hasAppliedCursorOnce;
    private bool isCursorLocked = false;

    private bool hasOverride = false;
    private CursorState overrideState;

    private void Awake()
    {
#if !UNITY_EDITOR && (UNITY_IOS || UNITY_ANDROID)
        Destroy(gameObject);
        return;
#endif

        if (instance == null)
        {
            instance = this;
            transform.SetParent(null);
            DontDestroyOnLoad(gameObject);
        }
        else
        {
            Destroy(gameObject);
            return;
        }

        RebuildConfigLookup();
        InputUser.onChange += HandleOnInputChanged;
    }

    private void Start()
    {
#if !UNITY_EDITOR && (UNITY_IOS || UNITY_ANDROID)
        return;
#endif
        SetCursorState(CursorState.DefaultRounded);
        UpdateControllerStatus();
    }

    private void OnDestroy()
    {
        InputUser.onChange -= HandleOnInputChanged;
    }

#if UNITY_EDITOR
    private void OnValidate()
    {
        RebuildConfigLookup();
        _hasAppliedCursorOnce = false;
    }
#endif

    private void RebuildConfigLookup()
    {
        _configMap.Clear();
        if (cursorConfigs == null) return;

        for (int i = 0; i < cursorConfigs.Count; i++)
        {
            CursorConfig cfg = cursorConfigs[i];
            _configMap[cfg.state] = cfg;
        }
    }

    public void SetCursorState(CursorState newState)
    {
        if (isCursorLocked) return;

        currentState = newState;
        UpdateCursorVisuals();
    }

    public void LockCursorState(CursorState lockedState)
    {
        isCursorLocked = true;
        currentState = lockedState;
        UpdateCursorVisuals();
    }

    public void UnlockCursorState()
    {
        isCursorLocked = false;
        UpdateCursorVisuals();
    }

    public void SetOverrideCursor(CursorState tempState)
    {
        hasOverride = true;
        overrideState = tempState;
        UpdateCursorVisuals();
    }

    public void ClearOverrideCursor()
    {
        hasOverride = false;
        UpdateCursorVisuals();
    }

    private void UpdateCursorVisuals()
    {
        CursorState stateToShow = hasOverride ? overrideState : currentState;

        // Avoid redundant native Cursor.SetCursor hardware rebinds if state hasn't changed
        if (_hasAppliedCursorOnce && _lastAppliedVisualState == stateToShow)
        {
            return;
        }

        if (_configMap.Count == 0 && cursorConfigs.Count > 0)
        {
            RebuildConfigLookup();
        }

        if (_configMap.TryGetValue(stateToShow, out CursorConfig config))
        {
            _hasAppliedCursorOnce = true;
            _lastAppliedVisualState = stateToShow;

            if (config.texture != null)
            {
                Cursor.SetCursor(config.texture, config.GetHotspot(), CursorMode.Auto);
            }
            else
            {
                Cursor.SetCursor(null, Vector2.zero, CursorMode.Auto);
            }
        }
    }

    private void HandleOnInputChanged(InputUser user, InputUserChange change, InputDevice device)
    {
        if (change == InputUserChange.ControlSchemeChanged ||
            change == InputUserChange.ControlsChanged ||
            change == InputUserChange.DevicePaired ||
            change == InputUserChange.DeviceUnpaired)
        {
            UpdateControllerStatus();
        }
    }

    private void UpdateControllerStatus()
    {
        playerInput = UIPlatformUtility.ResolvePrimaryPlayerInput(playerInput);
        if (playerInput == null) return;

        usingController = UIPlatformUtility.IsUsingController(playerInput);
        UpdateCursorVisibility();
    }

    private void UpdateCursorVisibility()
    {
        bool shouldBeVisible = !(hideOnController && usingController);
        if (cursorVisible != shouldBeVisible) SetCursorVisible(shouldBeVisible);
    }

    private void SetCursorVisible(bool visible)
    {
        cursorVisible = visible;
        Cursor.visible = visible;
        Cursor.lockState = visible ? CursorLockMode.None : CursorLockMode.Locked;
    }
}
