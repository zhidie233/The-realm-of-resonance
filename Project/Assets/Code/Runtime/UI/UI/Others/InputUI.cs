using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using System.Text.RegularExpressions;
using Cysharp.Threading.Tasks;
using Resonance.Foundation;
using Resonance.Core;
namespace Resonance.UI
{
    internal readonly struct InputBindingFocusChangedEvent
    {
        internal InputBindingFocusChangedEvent(Scene scene, bool isCapturing)
        {
            Scene = scene;
            IsCapturing = isCapturing;
        }

        internal Scene Scene { get; }
        internal bool IsCapturing { get; }
    }

    public class InputUI : MonoBehaviour
    {
        [GameToggle] public bool autoHideOnMobile = true;
        public GameObject KeyBindingTemplate;
        public RectTransform ListPanel;
        public ConfirmationWindow confirmationWindow;
        public GameObject RevertButton, ApplyButton;

        private bool m_isFetching = false;
        public bool isFetchingKey 
        {
            get => m_isFetching;
            set
            {
                if (m_isFetching == value) return;
                m_isFetching = value;
                EventBus.Publish(new InputBindingFocusChangedEvent(gameObject.scene, value));
            }
        } 

        private bool initialized = false;
        private InputBindingUI currentFetchInput;
        private Array keyCodeList;
        private ButtonData pendingResetButton;
        private List<InputBindingUI> cachedBindings = new List<InputBindingUI>();
        private KeyCode pendingKey;
        private string confirmMessage; 

        void Awake()
        {
            if (GameCursor.IsMobile && autoHideOnMobile)
            {
                gameObject.SetActive(false);
            }
        }

        private void Start() => InitializeAsync().Forget();

        private async UniTask InitializeAsync()
        {
            keyCodeList = Enum.GetValues(typeof(KeyCode));
            KeyBindingTemplate.SetActive(false);
            if (ApplyButton != null) ApplyButton.SetActive(false);
           if(RevertButton!= null) RevertButton.SetActive(false);

            await ProjectConfigRoot.LoadAsync(destroyCancellationToken);

            if (!initialized)
            {
                InstanceKeys();
            }
        }

        private void OnDisable()
        {
            if (isFetchingKey)
            {
                currentFetchInput?.CancelChange();
                isFetchingKey = false;
            }

            if (ApplyButton != null && ApplyButton.activeSelf)
            {
                RevertChanges();
            }
        }

        void InstanceKeys()
        {
            var input = InputHandler.InputData;
            input.Initialize();
            if (input.mappedInstance == null) { return; }
            cachedBindings.ForEach(x => { Destroy(x.gameObject); });
            cachedBindings.Clear();
            List<ButtonData> buttons = input.mappedInstance.ButtonMap;
            GameObject template;
            for (int i = 0; i < buttons.Count; i++)
            {
                template = Instantiate(KeyBindingTemplate) as GameObject;
                template.transform.SetParent(ListPanel, false);
                template.SetActive(true);
                InputBindingUI script = template.GetComponent<InputBindingUI>();
                script.Set(buttons[i], this);
                cachedBindings.Add(script);
            }
            initialized = true;
        }

        public bool ChangeKeyFor(InputBindingUI button)
        {
            if (isFetchingKey) return false;

            isFetchingKey = true;
            currentFetchInput = button;
            return true;
        }

        private void Update()
        {
            WaitForInput();
        }

        void WaitForInput()
        {
            if (!isFetchingKey) return;

            if (GameInputDevices.AnyKeyDown)
            {
                foreach (KeyCode vKey in keyCodeList)
                {
                    if (GameInputDevices.GetKeyDown(vKey))
                    {
                        if (vKey == KeyCode.Escape)
                        {
                            currentFetchInput.CancelChange();
                            isFetchingKey = false;
                            break;
                        }

                        pendingKey = vKey;
                        if (isKeyUsed(vKey))
                        {
                            confirmationWindow.AskConfirmation(confirmMessage, () => { ConfirmChange(true); }, () => { ConfirmChange(false); });
                            isFetchingKey = false;
                            break;
                        }

                        OnDetect();
                        break;
                    }
                }
            }

        }

        void OnDetect()
        {
            currentFetchInput.OnChanged(pendingKey);
            isFetchingKey = false;
            if (ApplyButton != null) ApplyButton.SetActive(true);
            if (RevertButton != null) RevertButton.SetActive(true);
        }
        public void ConfirmChange(bool confirm)
        {
            if (confirm)
            {
                OnDetect();
                cachedBindings.ForEach(x =>
                {
                    if (x.CachedData.KeyName.Equals(pendingResetButton.KeyName))
                    {
                        x.ResetKey(pendingKey);
                    }
                });
            }
            else
            {
                currentFetchInput.CancelChange();
                isFetchingKey = false;
            }
        }

        public void ApplyChanges()
        {
            InputHandler.InputData.SaveMappedInstance();
            if(ApplyButton != null)
            ApplyButton.SetActive(false);
            if (RevertButton != null) RevertButton.SetActive(false);
        }

        public void RevertChanges()
        {
            InputHandler.InputData.RevertMappedInstance();
            InstanceKeys();
            if (ApplyButton != null) ApplyButton.SetActive(false);
            if (RevertButton != null) RevertButton.SetActive(false);
        }

        bool isKeyUsed(KeyCode key)
        {
            foreach (var data in InputHandler.InputData.mappedInstance.ButtonMap)
            {
                if (data.PrimaryKey == key || data.AlternativeKey == key)
                {
                    if (data.KeyName.Equals(currentFetchInput.CachedData.KeyName)) continue;

                    string keyName = Regex.Replace(key.ToString(), "[A-Z]", " $0").Trim();
                    confirmMessage = $"The key <b>{keyName}</b> is already used for <b>{data.Description}</b>, you want to change it anyway?";
                    pendingResetButton = data;
                    return true;
                }
            }
            return false;
        }

    }
}
