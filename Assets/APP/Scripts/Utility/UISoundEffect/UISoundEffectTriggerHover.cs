using Modules.SoundSystems;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class UISoundEffectTriggerHover : UISoundEffectTrigger, ISelectHandler, IPointerEnterHandler
{
    private Selectable _selectable;

    private void Awake()
    {
        TryGetComponent(out _selectable);
    }

    private bool IsInteractable()
    {
        return _selectable == null || _selectable.IsInteractable();
    }

    protected override void PlaySound()
    {
        base.PlaySound();
        if (customKey != AudioKey.None)
        {
            AudioEvents.TriggerPlayCustomSFX(customKey);
        }
        else
        {
            AudioEvents.TriggerPlayUIComponentSelectedSFX();
        }
    }

    void IPointerEnterHandler.OnPointerEnter(PointerEventData eventData)
    {
        if (UIPlatformUtility.IsMobilePlatform() || !IsInteractable()) return;
        PlaySound();
    }

    void ISelectHandler.OnSelect(BaseEventData eventData)
    {
        if (eventData is PointerEventData || !IsInteractable()) return;
        PlaySound();
    }
}
