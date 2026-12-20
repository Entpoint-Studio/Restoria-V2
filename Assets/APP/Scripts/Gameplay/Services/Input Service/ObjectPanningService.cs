using System;
using UnityEngine;
using VContainer;
using VContainer.Unity;

public class ObjectPanningService : IInitializable, IDisposable
{
    private readonly InputSystemService inputSystemService;

    private bool isMiddleClicking;
    private bool hasLastPosition;
    private Vector2 lastMousePosition;

    private float lastMiddleClickTime = -1f;
    private const float DoubleClickThreshold = 0.3f;

    private bool isPanningEnabled = true;
    private bool isResetPanningEnabled = true;

    [Inject]
    public ObjectPanningService(
        InputSystemService inputSystemService)
    {
        this.inputSystemService = inputSystemService;
    }

    public void Initialize()
    {
        inputSystemService.OnPlayerMiddleClickPerformed += HandleMiddleClickPerformed;
        inputSystemService.OnPlayerMiddleClickCanceled += HandleMiddleClickCanceled;
        InteractionEvents.OnMouseMoved += HandleMouseMove;
    }

    public void Dispose()
    {
        inputSystemService.OnPlayerMiddleClickPerformed -= HandleMiddleClickPerformed;
        inputSystemService.OnPlayerMiddleClickCanceled -= HandleMiddleClickCanceled;
        InteractionEvents.OnMouseMoved -= HandleMouseMove;
    }

    private void HandleMiddleClickPerformed()
    {
        if (!isPanningEnabled) return;

        if (isResetPanningEnabled)
        {
            float currentTime = Time.unscaledTime;

            if (currentTime - lastMiddleClickTime <= DoubleClickThreshold)
            {
                InteractionEvents.OnPanningReset?.Invoke();
                lastMiddleClickTime = -1f;
            }
            else
            {
                lastMiddleClickTime = currentTime;
            }
        }

        isMiddleClicking = true;
        hasLastPosition = false;
    }

    private void HandleMiddleClickCanceled()
    {
        isMiddleClicking = false;
        hasLastPosition = false;
    }

    private void HandleMouseMove(Vector2 currentMousePosition)
    {
        if (!isPanningEnabled || !isMiddleClicking) return;

        if (!hasLastPosition)
        {
            lastMousePosition = currentMousePosition;
            hasLastPosition = true;
            return;
        }

        Vector2 delta = currentMousePosition - lastMousePosition;
        lastMousePosition = currentMousePosition;

        if (delta.sqrMagnitude > 0f)
        {
            InteractionEvents.OnPanningPerformed?.Invoke(delta);
        }
    }

    public void SetPanningEnabled(bool enabled)
    {
        isPanningEnabled = enabled;

        if (!enabled)
        {
            isMiddleClicking = false;
            hasLastPosition = false;
            lastMiddleClickTime = -1f;
        }
    }

    public void SetResetPanningEnabled(bool enabled)
    {
        isResetPanningEnabled = enabled;

        if (!enabled)
        {
            lastMiddleClickTime = -1f;
        }
    }
}