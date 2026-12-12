using System;
using System.Collections.Generic;
using Resonance.Foundation;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
#endif

namespace Resonance.Core
{
    public static class GameInputDevices
    {
        public static bool IsKeyboardOrMouseKey(KeyCode key) => (int)key < (int)KeyCode.JoystickButton0;
        public static bool IsKeyboardOrMouseAxis(string name) =>
            name == "Horizontal" || name == "Vertical" || name == "Mouse X" ||
            name == "Mouse Y" || name == "Mouse ScrollWheel";

        public static bool GetKey(KeyCode key) => Button(key, GameInputType.Hold);
        public static bool GetKeyDown(KeyCode key) => Button(key, GameInputType.Down);
        public static bool GetKeyUp(KeyCode key) => Button(key, GameInputType.Up);
        public static bool GetKey(string key) => GetKey(ParseKey(key));
        public static bool GetKeyDown(string key) => GetKeyDown(ParseKey(key));
        public static bool GetKeyUp(string key) => GetKeyUp(ParseKey(key));

        public static bool GetMouseButtonDown(int button) =>
            button >= 0 && button <= 6 && GetKeyDown((KeyCode)((int)KeyCode.Mouse0 + button));

        public static Vector3 MousePosition
        {
            get
            {
#if ENABLE_INPUT_SYSTEM
                if (Mouse.current != null) return Mouse.current.position.ReadValue();
                return Vector3.zero;
#else
                return Input.mousePosition;
#endif
            }
        }

        public static bool AnyKey => AnyButton(false);
        public static bool AnyKeyDown => AnyButton(true);

        public static float GetAxisRaw(string name) => GetAxis(name);

        public static float GetAxis(string name)
        {
            if (name == "Horizontal") return DigitalAxis(KeyCode.A, KeyCode.D, KeyCode.LeftArrow, KeyCode.RightArrow);
            if (name == "Vertical") return DigitalAxis(KeyCode.S, KeyCode.W, KeyCode.DownArrow, KeyCode.UpArrow);
#if ENABLE_INPUT_SYSTEM
            var mouse = Mouse.current;
            var delta = mouse != null ? mouse.delta.ReadValue() * 0.1f : Vector2.zero;
            switch (name)
            {
                case "Mouse X": return delta.x;
                case "Mouse Y": return delta.y;
                case "Mouse ScrollWheel": return mouse != null ? mouse.scroll.ReadValue().y / 120f : 0;
                default: return 0;
            }
#else
            return name == "Mouse X" || name == "Mouse Y" || name == "Mouse ScrollWheel" ? Input.GetAxis(name) : 0;
#endif
        }

        private static float DigitalAxis(KeyCode negative, KeyCode positive, KeyCode alternateNegative, KeyCode alternatePositive)
        {
            int left = GetKey(negative) || GetKey(alternateNegative) ? 1 : 0;
            int right = GetKey(positive) || GetKey(alternatePositive) ? 1 : 0;
            return right - left;
        }

        private static KeyCode ParseKey(string key)
        {
            if (string.IsNullOrWhiteSpace(key)) return KeyCode.None;
            if (key.Length == 1 && char.IsDigit(key[0]))
                return (KeyCode)((int)KeyCode.Alpha0 + key[0] - '0');
            return Enum.TryParse(key.Replace(" ", ""), true, out KeyCode code) ? code : KeyCode.None;
        }

        private static bool Button(KeyCode key, GameInputType state)
        {
            if (key == KeyCode.None || !IsKeyboardOrMouseKey(key)) return false;
#if ENABLE_INPUT_SYSTEM
            var button = FindButton(key);
            if (button == null) return false;
            if (state == GameInputType.Down) return button.wasPressedThisFrame;
            if (state == GameInputType.Up) return button.wasReleasedThisFrame;
            return button.isPressed;
#else
            if (state == GameInputType.Down) return Input.GetKeyDown(key);
            if (state == GameInputType.Up) return Input.GetKeyUp(key);
            return Input.GetKey(key);
#endif
        }

        private static bool AnyButton(bool down)
        {
#if ENABLE_INPUT_SYSTEM
            var keyboard = Keyboard.current;
            if (keyboard != null && (down ? keyboard.anyKey.wasPressedThisFrame : keyboard.anyKey.isPressed))
                return true;
            return AnyDeviceButton(Mouse.current, down);
#else
            foreach (KeyCode key in Enum.GetValues(typeof(KeyCode)))
                if (Button(key, down ? GameInputType.Down : GameInputType.Hold)) return true;
            return false;
#endif
        }

#if ENABLE_INPUT_SYSTEM
        private static bool AnyDeviceButton(InputDevice device, bool down)
        {
            if (device == null) return false;
            foreach (var control in device.allControls)
            {
                if (control is ButtonControl button && (down ? button.wasPressedThisFrame : button.isPressed))
                    return true;
            }
            return false;
        }

        private static readonly Dictionary<KeyCode, Key> KeyboardKeys = new Dictionary<KeyCode, Key>();

        private static ButtonControl FindButton(KeyCode key)
        {
            int code = (int)key;
            if (code >= (int)KeyCode.Mouse0 && code <= (int)KeyCode.Mouse6)
            {
                var mouse = Mouse.current;
                if (mouse == null) return null;
                switch (code - (int)KeyCode.Mouse0)
                {
                    case 0: return mouse.leftButton;
                    case 1: return mouse.rightButton;
                    case 2: return mouse.middleButton;
                    case 3: return mouse.backButton;
                    case 4: return mouse.forwardButton;
                    default: return null;
                }
            }
            var keyboard = Keyboard.current;
            if (keyboard == null) return null;
            if (!KeyboardKeys.TryGetValue(key, out Key converted))
            {
                converted = ConvertKey(key);
                KeyboardKeys[key] = converted;
            }
            return converted != Key.None ? keyboard[converted] : null;
        }

        private static Key ConvertKey(KeyCode key)
        {
            int digit = (int)key - (int)KeyCode.Alpha0;
            if (digit >= 0 && digit < 10)
                return (Key)Enum.Parse(typeof(Key), "Digit" + digit);
            switch (key)
            {
                case KeyCode.Return: return Key.Enter;
                case KeyCode.LeftControl: return Key.LeftCtrl;
                case KeyCode.RightControl: return Key.RightCtrl;
                case KeyCode.BackQuote: return Key.Backquote;
                case KeyCode.KeypadPeriod: return Key.NumpadPeriod;
                case KeyCode.KeypadPlus: return Key.NumpadPlus;
                case KeyCode.KeypadMinus: return Key.NumpadMinus;
                case KeyCode.KeypadMultiply: return Key.NumpadMultiply;
                case KeyCode.KeypadDivide: return Key.NumpadDivide;
                case KeyCode.KeypadEnter: return Key.NumpadEnter;
                case KeyCode.KeypadEquals: return Key.NumpadEquals;
            }
            var name = key.ToString();
            if (name.StartsWith("Keypad", StringComparison.Ordinal))
                name = "Numpad" + name.Substring(6);
            return Enum.TryParse(name, true, out Key converted) ? converted : Key.None;
        }

#endif
    }
}
