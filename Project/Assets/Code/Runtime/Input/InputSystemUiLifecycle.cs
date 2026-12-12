#if ENABLE_INPUT_SYSTEM
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.InputSystem.Utilities;
using UnityEngine.SceneManagement;

namespace Resonance.Core
{
    internal static class InputSystemUiLifecycle
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Register()
        {
            SceneManager.sceneLoaded -= ConfigureScene;
            SceneManager.sceneLoaded += ConfigureScene;
            InputSystem.onDeviceChange -= OnDeviceChange;
            InputSystem.onDeviceChange += OnDeviceChange;
        }

        private static void ConfigureScene(Scene scene, LoadSceneMode mode)
        {
            foreach (var root in scene.GetRootGameObjects())
            {
                foreach (var legacy in root.GetComponentsInChildren<StandaloneInputModule>(true))
                {
                    legacy.enabled = false;
                    if (!legacy.TryGetComponent<InputSystemUIInputModule>(out _))
                        legacy.gameObject.AddComponent<InputSystemUIInputModule>();
                }
            }
            ConfigureDevices(scene);
        }

        private static void OnDeviceChange(InputDevice device, InputDeviceChange change)
        {
            if (!(device is Keyboard || device is Mouse)) return;
            if (change != InputDeviceChange.Added && change != InputDeviceChange.Removed &&
                change != InputDeviceChange.Disconnected && change != InputDeviceChange.Reconnected) return;

            for (int i = 0; i < SceneManager.sceneCount; i++)
                ConfigureDevices(SceneManager.GetSceneAt(i));
        }

        private static void ConfigureDevices(Scene scene)
        {
            var devices = new ReadOnlyArray<InputDevice>(InputSystem.devices
                .Where(device => device is Keyboard || device is Mouse).ToArray());
            foreach (var root in scene.GetRootGameObjects())
            {
                foreach (var module in root.GetComponentsInChildren<InputSystemUIInputModule>(true))
                {
                    if (module.actionsAsset == null) module.AssignDefaultActions();
                    module.actionsAsset.devices = devices;
                }
            }
        }
    }
}
#endif
