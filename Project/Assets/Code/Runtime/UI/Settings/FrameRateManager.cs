using System.Collections.Generic;
using Resonance.UI;
using UnityEngine;
using UnityEngine.UI;
namespace Resonance.Core
{

    public class FrameRateManager : MonoBehaviour
    {
        public Dropdown optionDropdown;
        private RuntimeSettingsProfile Profile => GetComponentInParent<SettingsManager>(true).Profile;

        void OnStart()
        {
            if(optionDropdown != null && Profile != null)
            {
                optionDropdown.ClearOptions();
                List<Dropdown.OptionData> ol = new List<Dropdown.OptionData>();
                var profile = Profile;
                int[] options = profile.RefreshRates;
                for (int i = 0; i < options.Length; i++)
                {
                    if(options[i] == 0) { ol.Add(new Dropdown.OptionData() { text = "UNLIMITED" }); continue; }
                    ol.Add(new Dropdown.OptionData() { text = options[i].ToString() });
                }
                optionDropdown.AddOptions(ol);
                int df = PlayerPrefs.GetInt(NetProtocol.GetUniqueKey("framerateid"), (int)profile.GetSettingOf("帧率上限"));
                optionDropdown.value = df;
                Application.targetFrameRate = profile.RefreshRates[df];
            }
        }

        public void OnChange(int option)
        {        
            Application.targetFrameRate = Profile.RefreshRates[option];
            PlayerPrefs.SetInt(NetProtocol.GetUniqueKey("framerateid"), option);
        }

        public void OnChangeCustom(int option)
        {
            Application.targetFrameRate = Profile.RefreshRates[option];
        }
    }
}
