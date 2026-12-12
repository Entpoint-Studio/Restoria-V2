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

    [Inject]
    public ObjectPanningService(
        InputSystemService inputSystemService,
        GameConfigData config,
        ObjectDetectionService detectionService,
        TutorialService tutorialService)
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

        isMiddleClicking = true;
        hasLastPosition = false; // Reset agar frame pertama tidak loncat
    }

    private void HandleMiddleClickCanceled()
    {
        isMiddleClicking = false;
        hasLastPosition = false;
    }

    private void HandleMouseMove(Vector2 currentMousePosition)
    {
        if (!isMiddleClicking) return;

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
}