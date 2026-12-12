using System.Collections.Generic;
using UnityEngine;
using Resonance.Foundation;
namespace Resonance.Core
{
    [CreateAssetMenu(fileName = "InputManager", menuName = "项目/Input/Manager")]
    public class InputBindings : ScriptableObject
    {

        [SerializeField, ScriptableDrawer] private ButtonMapped Mapped = null;
        public string inputVersion = "1.0.0";
        [GameToggle] public bool runWithButton = false;

        public ButtonMapped mappedInstance { get; set; }
        private Dictionary<string, ButtonData> cachedKeys = new Dictionary<string, ButtonData>();
        public const string KEYS = "resonancerealm.input.bindings";

        public void Initialize() => LoadMapped();

        void LoadMapped()
        {
            cachedKeys.Clear();
            mappedInstance = Instantiate(Mapped);
            if (PlayerPrefs.HasKey(MappedBindingKey))
            {
                string json = PlayerPrefs.GetString(MappedBindingKey);
                mappedInstance.mapped = JsonUtility.FromJson<Mapped>(json);
                RestoreUnsupportedBindings();
            }
        }

        private void RestoreUnsupportedBindings()
        {
            foreach (var binding in mappedInstance.ButtonMap)
            {
                var original = Mapped.ButtonMap.Find(item => item.KeyName == binding.KeyName);
                if (binding.PrimaryIsAxis ? !GameInputDevices.IsKeyboardOrMouseAxis(binding.PrimaryAxis)
                    : !GameInputDevices.IsKeyboardOrMouseKey(binding.PrimaryKey))
                {
                    binding.PrimaryKey = original?.PrimaryKey ?? KeyCode.None;
                    binding.PrimaryAxis = original?.PrimaryAxis ?? "";
                    binding.PrimaryIsAxis = original?.PrimaryIsAxis ?? false;
                    binding.AxisValue = original?.AxisValue ?? binding.AxisValue;
                }
                if (binding.AlternativeIsAxis ? !GameInputDevices.IsKeyboardOrMouseAxis(binding.AlternativeAxis)
                    : !GameInputDevices.IsKeyboardOrMouseKey(binding.AlternativeKey))
                {
                    binding.AlternativeKey = original?.AlternativeKey ?? KeyCode.None;
                    binding.AlternativeAxis = original?.AlternativeAxis ?? "";
                    binding.AlternativeIsAxis = original?.AlternativeIsAxis ?? false;
                    binding.AxisValue = original?.AxisValue ?? binding.AxisValue;
                }
            }
        }

        public bool GetButton(string key)
        {
            if (!IsCached(key)) return false;
            return cachedKeys[key].isButton();
        }

        public bool GetButtonDown(string key)
        {
            if (!IsCached(key)) return false;
            return cachedKeys[key].isButtonDown();
        }

        public bool GetButtonUp(string key)
        {
            if (!IsCached(key)) return false;
            return cachedKeys[key].isButtonUp();
        }
        public string GetButtonName(string key)
        {
            if (!IsCached(key)) return "None";
            return cachedKeys[key].GetInputName();
        }

        private bool IsCached(string key)
        {
            if(mappedInstance == null) { Initialize(); }
            if (!cachedKeys.ContainsKey(key))
            {
                int index = mappedInstance.ButtonMap.FindIndex(x => x.KeyName.Equals(key));
                if (index >= 0) { cachedKeys.Add(key, mappedInstance.ButtonMap[index]); }
                else
                {
                    return false;
                }
            }
            return true;
        }

        public void SaveMappedInstance()
        {
            string json = JsonUtility.ToJson(mappedInstance.mapped);
            PlayerPrefs.SetString(MappedBindingKey, json);
        }

        public void RevertMappedInstance()
        {
            LoadMapped();
        }

        public string MappedBindingKey => Mapped == null ? KEYS : $"{KEYS}.{(short)Mapped.inputType}.{inputVersion}";
        public ButtonMapped DefaultMapped => Mapped;

    }
}
