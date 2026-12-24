using Modules.SoundSystems;
using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(Button))]
public class UISoundEffectTriggerButton : UISoundEffectTrigger
{
    [SerializeField] private bool isConfirm = true;
    private Button _button;
    private ButtonInputInstructionUI _instructionButton;

    private void Awake()
    {
        _button = GetComponent<Button>();

        // If paired with ButtonInputInstructionUI, bind to its OnClick so hold-to-confirm only plays SFX at 100%
        // (and keyboard/gamepad InputAction shortcuts also trigger confirm SFX).
        if (TryGetComponent(out _instructionButton))
        {
            _instructionButton.OnClick += PlaySound;
        }
        else if (_button != null)
        {
            _button.onClick.AddListener(PlaySound);
        }
    }

    private void OnDestroy()
    {
        if (_instructionButton != null)
        {
            _instructionButton.OnClick -= PlaySound;
        }
        if (_button != null)
        {
            _button.onClick.RemoveListener(PlaySound);
        }
    }

    public void SetConfirm(bool isConfirm)
    {
        this.isConfirm = isConfirm;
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
            AudioEvents.TriggerPlayButtonSFX(isConfirm);
        }
    }
}
