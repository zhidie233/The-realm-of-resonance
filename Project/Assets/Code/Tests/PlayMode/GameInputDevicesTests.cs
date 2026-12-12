#if ENABLE_INPUT_SYSTEM
using NUnit.Framework;
using System.Collections;
using System.Linq;
using Resonance.Core;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;

namespace Resonance.Tests.PlayMode
{
    public sealed class GameInputDevicesTests
    {
        [Test]
        public void SavedControllerBindingsRestoreKeyboardDefaults()
        {
            var bindings = Object.Instantiate(InputHandler.InputData);
            bindings.inputVersion = System.Guid.NewGuid().ToString("N");
            var saved = Object.Instantiate(bindings.DefaultMapped);
            var jump = saved.ButtonMap.Single(binding => binding.KeyName == "Jump");
            var reload = saved.ButtonMap.Single(binding => binding.KeyName == "Reload");
            var nextWeapon = saved.ButtonMap.Single(binding => binding.KeyName == "NextWeapon");
            jump.PrimaryKey = KeyCode.JoystickButton0;
            reload.PrimaryKey = KeyCode.J;
            nextWeapon.PrimaryAxis = "RT";
            PlayerPrefs.SetString(bindings.MappedBindingKey, JsonUtility.ToJson(saved.mapped));
            try
            {
                bindings.Initialize();
                var loaded = bindings.mappedInstance.ButtonMap;
                Assert.That(loaded.Single(binding => binding.KeyName == "Jump").PrimaryKey,
                    Is.EqualTo(bindings.DefaultMapped.ButtonMap.Single(binding => binding.KeyName == "Jump").PrimaryKey));
                Assert.That(loaded.Single(binding => binding.KeyName == "Reload").PrimaryKey, Is.EqualTo(KeyCode.J));
                Assert.That(loaded.Single(binding => binding.KeyName == "NextWeapon").PrimaryAxis, Is.EqualTo("Mouse ScrollWheel"));
            }
            finally
            {
                PlayerPrefs.DeleteKey(bindings.MappedBindingKey);
                Object.Destroy(bindings.mappedInstance);
                Object.Destroy(saved);
                Object.Destroy(bindings);
            }
        }

        [UnityTest]
        public IEnumerator ReboundKeysAndMouseWorkWhileGamepadIsIgnored()
        {
            var settings = InputSystem.settings;
            var previousUpdateMode = settings.updateMode;
            var previousBackgroundBehavior = settings.backgroundBehavior;
#if UNITY_EDITOR
            var previousEditorBehavior = settings.editorInputBehaviorInPlayMode;
            settings.editorInputBehaviorInPlayMode =
                InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
#endif
            settings.updateMode = InputSettings.UpdateMode.ProcessEventsManually;
            settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            var keyboard = InputSystem.AddDevice<Keyboard>();
            var mouse = InputSystem.AddDevice<Mouse>();
            var pad = InputSystem.AddDevice<Gamepad>();
            try
            {
                var binding = new ButtonData { PrimaryKey = KeyCode.K };
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.K));
                InputSystem.Update();
                Assert.That(binding.isButton(), Is.True);

                binding.PrimaryKey = KeyCode.J;
                Assert.That(binding.isButton(), Is.False);
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.J));
                InputSystem.Update();
                Assert.That(binding.isButton(), Is.True);

                InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                InputSystem.Update();
                pad.MakeCurrent();
                var padState = new GamepadState { rightTrigger = 0.8f, leftStick = Vector2.one };
                InputSystem.QueueStateEvent(pad, padState.WithButton(GamepadButton.South));
                InputSystem.Update();
                Assert.That(pad.rightTrigger.ReadValue(), Is.GreaterThan(0.5f));
                Assert.That(GameInputDevices.GetAxis("RT"), Is.Zero);
                Assert.That(GameInputDevices.GetAxis("Horizontal"), Is.Zero);
                Assert.That(GameInputDevices.GetKey(KeyCode.JoystickButton0), Is.False);
                Assert.That(GameInputDevices.AnyKeyDown, Is.False);

                yield return null;
                InputSystem.QueueStateEvent(mouse, new MouseState().WithButton(MouseButton.Left));
                InputSystem.Update();
                Assert.That(GameInputDevices.GetMouseButtonDown(0), Is.True);
            }
            finally
            {
                InputSystem.RemoveDevice(pad);
                InputSystem.RemoveDevice(mouse);
                InputSystem.RemoveDevice(keyboard);
                settings.backgroundBehavior = previousBackgroundBehavior;
                settings.updateMode = previousUpdateMode;
#if UNITY_EDITOR
                settings.editorInputBehaviorInPlayMode = previousEditorBehavior;
#endif
            }
        }
    }
}
#endif
