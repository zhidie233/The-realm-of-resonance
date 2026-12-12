using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using Resonance.Core;
namespace Resonance.UI
{

    public class SingleSettingsSlider : MonoBehaviour
    {
        [Header("Settings")]
        public string SettingKeyName = "";
        public string valueFormat = "{0}";
        public float displayMultiplier = 1;

        [Header("References")]
        public Slider slider;
        public Text valueText;
        public TextMeshProUGUI valueTextTMP;

        public float currentValue { get; set; } = 0;
        private SettingsManager Manager => GetComponentInParent<SettingsManager>(true);

        private void Start() => InitializeAsync().Forget();

        private async UniTask InitializeAsync()
        {
            await ProjectConfigRoot.LoadAsync(destroyCancellationToken);
            Load();
        }

        void Load()
        {
            currentValue = (float)Manager.Profile.GetSettingOf(SettingKeyName);
            slider.value = currentValue;
            ApplyCurrentValue();
        }

        public void ApplyCurrentValue()
        {
            if (valueText != null)
                valueText.text = string.Format(valueFormat, (slider.value * displayMultiplier));
            if(valueTextTMP != null) valueTextTMP.text = string.Format(valueFormat, (slider.value * displayMultiplier));
            ApplySetting();
        }

        public void ApplySetting()
        {
            var manager = Manager;
            manager.Profile.SetSettingOf(SettingKeyName, currentValue, manager.autoSaveSettings);
        }

        public void UpdateValue(float value)
        {
            currentValue = value;
            ApplyCurrentValue();
        }

        public void SaveValue()
        {
            Manager.Profile.SaveSettings();
        }

        public void Revert()
        {
            Load();
        }

    #if UNITY_EDITOR
        private void OnValidate()
        {
            if (slider == null) return;

            if (valueText != null)
                valueText.text = string.Format(valueFormat, (slider.value * displayMultiplier).ToString("0.0"));
            if (valueTextTMP != null)
                valueTextTMP.text = string.Format(valueFormat, (slider.value * displayMultiplier).ToString("0.0"));
        }
    #endif
    }
}
