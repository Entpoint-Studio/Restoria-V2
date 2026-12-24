using System;
using UnityEngine;
using UnityEngine.InputSystem;

// [CreateAssetMenu(fileName = "GamePad Icon Manager", menuName = "New GamePad Icon Manager")]
public class GamePadIconManager : ScriptableObject
{
    [SerializeField] private MouseKeyboardIcons mouseKeyboard;
    [SerializeField] private GamepadIcons xbox;
    [SerializeField] private GamepadIcons nintendo;
    [SerializeField] private GamepadIcons ps4;

    public Sprite GetIcon(string controlPathOrDisplay, string deviceLayoutName, string unusedControlPath = null)
    {
        if (string.IsNullOrEmpty(deviceLayoutName) || string.IsNullOrEmpty(controlPathOrDisplay))
            return null;

        if (InputSystem.IsFirstLayoutBasedOnSecond(deviceLayoutName, "Mouse"))
        {
            return mouseKeyboard.GetSprite(controlPathOrDisplay);
        }

        if (InputSystem.IsFirstLayoutBasedOnSecond(deviceLayoutName, "Keyboard"))
        {
            return null;
        }

        if (InputSystem.IsFirstLayoutBasedOnSecond(deviceLayoutName, "DualShockGamepad") ||
            InputSystem.IsFirstLayoutBasedOnSecond(deviceLayoutName, "DualSenseGamepadHID"))
        {
            return ps4.GetSprite(controlPathOrDisplay);
        }

        if (InputSystem.IsFirstLayoutBasedOnSecond(deviceLayoutName, "SwitchProControllerHID"))
        {
            return nintendo.GetSprite(controlPathOrDisplay);
        }

        if (InputSystem.IsFirstLayoutBasedOnSecond(deviceLayoutName, "XInputController") ||
            InputSystem.IsFirstLayoutBasedOnSecond(deviceLayoutName, "Gamepad"))
        {
            // Also acts as fallback for generic <Gamepad> bindings in Edit Mode & generic controllers
            return xbox.GetSprite(controlPathOrDisplay);
        }

        return null;
    }

    [Serializable]
    public struct MouseKeyboardIcons
    {
        public Sprite mouseLeftClick;
        public Sprite mouseRightClick;
        public Sprite mouseMiddleClick;
        public Sprite mouseScoll;

        public Sprite GetSprite(string controlPath)
        {
            if (string.IsNullOrEmpty(controlPath)) return null;

            switch (controlPath)
            {
                case "leftButton": return mouseLeftClick;
                case "rightButton": return mouseRightClick;
                case "middleButton": return mouseMiddleClick;
                case "scroll/y":
                case "scroll": return mouseScoll;
            }
            return null;
        }
    }

    [Serializable]
    public struct GamepadIcons
    {
        public Sprite buttonSouth;
        public Sprite buttonNorth;
        public Sprite buttonEast;
        public Sprite buttonWest;
        public Sprite startButton;
        public Sprite selectButton;
        public Sprite leftTrigger;
        public Sprite rightTrigger;
        public Sprite leftShoulder;
        public Sprite rightShoulder;
        public Sprite dpad;
        public Sprite dpadUp;
        public Sprite dpadDown;
        public Sprite dpadLeft;
        public Sprite dpadRight;
        public Sprite leftStick;
        public Sprite rightStick;
        public Sprite leftStickPress;
        public Sprite rightStickPress;

        public Sprite GetSprite(string controlPath)
        {
            if (string.IsNullOrEmpty(controlPath)) return null;

            // Fast case-insensitive comparisons avoid allocating a new string when already lowercase
            string normalized = HasUpperCase(controlPath) ? controlPath.ToLowerInvariant() : controlPath;

            switch (normalized)
            {
                case "buttonsouth": return buttonSouth;
                case "buttonnorth": return buttonNorth;
                case "buttoneast": return buttonEast;
                case "buttonwest": return buttonWest;
                case "start": return startButton;
                case "select": return selectButton;
                case "lefttrigger": return leftTrigger;
                case "righttrigger": return rightTrigger;
                case "leftshoulder": return leftShoulder;
                case "rightshoulder": return rightShoulder;
                case "dpad": return dpad;
                case "dpad/up": return dpadUp;
                case "dpad/down": return dpadDown;
                case "dpad/left": return dpadLeft;
                case "dpad/right": return dpadRight;
                case "leftstick":
                case "left stick":
                case "ls/up":
                case "ls/down":
                case "ls/left":
                case "ls/right":
                case "leftstick/up":
                case "leftstick/down":
                case "leftstick/left":
                case "leftstick/right":
                    return leftStick;
                case "rightstick":
                case "right stick":
                case "rs/up":
                case "rs/down":
                case "rs/left":
                case "rs/right":
                case "rightstick/up":
                case "rightstick/down":
                case "rightstick/left":
                case "rightstick/right":
                    return rightStick;
                case "leftstickpress": return leftStickPress;
                case "rightstickpress": return rightStickPress;
            }
            return null;
        }

        private static bool HasUpperCase(string s)
        {
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                if (c >= 'A' && c <= 'Z') return true;
            }
            return false;
        }
    }
}
