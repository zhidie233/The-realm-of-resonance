using System;
using UnityEngine;
using Resonance.Foundation;
using Resonance.Core;
namespace Resonance.UI
{

    public class ResolutionSettings : MonoBehaviour
    {
        public enum SettingType
        {
            DisplayMode,
            Resolution,
        }

        public SettingType settingType = SettingType.DisplayMode;
        public SingleSettingsBinding settingsBinding;
        private SettingsManager Manager => GetComponentInParent<SettingsManager>(true);

        private void Start()
        {
            SetupResolutions();
            SetupDisplayMode();
        }

        private void SetupDisplayMode()
        {
            if (settingType != SettingType.DisplayMode) return;

            var modes = Enum.GetNames(typeof(FullScreenMode));
            var names = new string[modes.Length];

            for (int i = 0; i < modes.Length; i++)
            {
                names[i] = StringHelpers.NicifyVariableName(modes[i]);
                if (settingsBinding.autoUpperCase)
                {
                    names[i] = names[i].ToUpper();
                }
            }

            settingsBinding.SetOptions(names, false);

            int displayModeID = (int)Manager.Profile.GetSettingOf("Display Mode");
            if (displayModeID == -1)
            {
                settingsBinding.currentOption = (int)Screen.fullScreenMode;
                settingsBinding.ApplyCurrentValue(false);
            }
            else
            {
                settingsBinding.currentOption = displayModeID;
                settingsBinding.ApplyCurrentValue(false);
            }
        }

        private void SetupResolutions()
        {
            if (settingType != SettingType.Resolution) return;

            DisplayResolutions.Refresh(Manager.Profile);

            var nameList = DisplayResolutions.Current.GetResolutionNames();

            settingsBinding.SetOptions(nameList, false);
            settingsBinding.currentOption = DisplayResolutions.Current.CurrentResolutionRelativeID;
        }

        public void OnChangeDisplayMode(int id)
        {
            var manager = Manager;
            manager.Profile.SetSettingOf("Display Mode", id, manager.autoSaveSettings);
        }

        public void OnChangeResolution(int id)
        {
            if (DisplayResolutions.Current == null) return;

            DisplayResolutions.Current.CurrentResolutionRelativeID = id;
            DisplayResolutions.Current.CurrentResolutionAbsoluteID = DisplayResolutions.Current.resolutions[id].Index;
            var manager = Manager;
            manager.Profile.SetSettingOf("Resolution", DisplayResolutions.Current.CurrentResolutionAbsoluteID, manager.autoSaveSettings);
        }
    }
}
