using UnityEngine;
using UnityEngine.UI;
using TMPro;
using Resonance.Core;
using VContainer;
namespace Resonance.UI
{

    public class SettingsManager : MonoBehaviour
    {
        public int defaultWindow = 0;
        public WindowUI[] windows;

        [Header("Settings")]
        public bool autoSaveSettings = false;
        public bool applySettingsOnChange = false;

        [Header("References")]
        public TextMeshProUGUI titleText;

        private int currentWindow = -1;
        internal RuntimeSettingsProfile Profile =>
            RuntimeScope.Root.Container.Resolve<ProjectConfigRoot>().RuntimeSettings;

        private void Awake()
        {
            ChangeWindow(defaultWindow);
        }
        public void ChangeWindow(int id)
        {
            if (currentWindow == id) return;

            foreach (var item in windows)
            {
                item?.SetActive(false);
                item.button.interactable = true;
            }
            windows[id].SetActive(true);

            if(titleText != null)
            {
                titleText.text = windows[id].Window.name.ToUpper();
            }
        }

        public void RevertAll()
        {
            var all = transform.GetComponentsInChildren<SingleSettingsBinding>(true);
            foreach (var item in all)
            {
                item.Revert();
            }
            var alls = transform.GetComponentsInChildren<SingleSettingsSlider>(true);
            foreach (var item in alls)
            {
                item.Revert();
            }

            var im = transform.GetComponentInChildren<InputUI>();
            if(im != null)
            {
                im.RevertChanges();
            }
        }

        public void ApplySettings()
        {
            var profile = Profile;
            profile.SaveSettings();
            profile.ApplySettings(RuntimeSettingsProfile.ResolutionApplication.ApplyUserSelected);

            var im = transform.GetComponentInChildren<InputUI>();
            if (im != null)
            {
                im.ApplyChanges();
            }
        }

        [System.Serializable]
        public class WindowUI
        {
            public GameObject Window;
            public Button button;

            public void SetActive(bool active)
            {
                Window.SetActive(active);
                button.interactable = !active;
            }
        }

    }
}
