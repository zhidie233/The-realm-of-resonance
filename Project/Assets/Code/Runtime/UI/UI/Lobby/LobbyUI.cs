using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using Resonance.Foundation;
using Resonance.Core;
using VContainer;
namespace Resonance.UI
{

    public partial class LobbyUI : MonoBehaviour
    {
        public string MainWindowName = "room list";
        public List<WindowUI> windows = new List<WindowUI>();
        public List<PopUpWindows> popUpWindows = new List<PopUpWindows>();

        [Header("References")]
        public CanvasGroup FadeAlpha;
        public GameObject PhotonStatisticsUI;
        public GameObject PhotonGamePrefab;
        public GameObject EnterPasswordUI;
        public GameObject SeekingMatchUI;
        public TextMeshProUGUI PlayerNameText = null;
        [SerializeField] private TextMeshProUGUI PasswordLogText = null;

        public Image LevelIcon;
        public TMP_InputField PlayerNameField = null;
        [SerializeField] private TMP_Dropdown ServersDropdown = null;
        public LevelUI m_LevelUI;
        public GameObject overAllEmptyLoading;
        public ConfirmationWindow confirmationWindow;
        public ConfirmationWindow messageWindow;
        public ConfirmationWindow connectionPopupMessage;
        public CanvasGroupFader blackScreenFader;

        private string currentWindow = "";
        private CancellationTokenSource windowTransition;
        private FusionLobbyPanel fusion;
        private ILegacyLobby legacy;

        internal void InitializeLegacy(ILegacyLobby controller)
        {
            legacy = controller;
            EventBus.Subscribe<GameSettingsChangedEvent>(OnEvt_onGameSettingsChange_ApplyRuntimeSettings);
            windows.ForEach(x => { if (x.UIRoot != null) { x.UIRoot.SetActive(false); } });
            if (PhotonStatisticsUI != null) { PhotonStatisticsUI.SetActive(legacy.ShowStatistics); }
            blackScreenFader.SetAlpha(1);
        }

        void OnDisable()
        {
            windowTransition?.Cancel();
            EventBus.Unsubscribe<GameSettingsChangedEvent>(OnEvt_onGameSettingsChange_ApplyRuntimeSettings);
        }

        public void ChangeWindow(string window)
        {
            if (window == "quit" && fusion != null)
            {
                Quit();
                return;
            }
            if (window == currentWindow) return;
            WindowUI w = windows.Find(x => x.Name == window);
            if (w == null) return;

            windowTransition?.Cancel();
            var operation = CancellationTokenSource.CreateLinkedTokenSource(destroyCancellationToken);
            windowTransition = operation;
            ChangeWindowAsync(w, operation).Forget();
            currentWindow = window;
            fusion?.SetRoomListVisible(window == "room list");
        }

        public void SetEnableWindow(string windowName, bool active)
        {
            WindowUI w = windows.Find(x => x.Name == windowName);
            if (w == null || w.UIRoot == null) return;

            w.UIRoot.SetActive(active);
            if (w.MenuButton != null) w.MenuButton.interactable = !active;
        }

        public void Home()
        {
            ChangeWindow(MainWindowName);
            legacy?.ShowMenu();
        }
        public void HideAll()
        {
            windowTransition?.Cancel();
            currentWindow = "";
            windows.ForEach(item => { if (item.UIRoot != null) item.UIRoot.SetActive(false); });
        }

        private async UniTask ChangeWindowAsync(WindowUI window, CancellationTokenSource operation)
        {
            try
            {
                await ApplyWindowAsync(window, operation.Token);
            }
            finally
            {
                if (ReferenceEquals(windowTransition, operation)) windowTransition = null;
                operation.Dispose();
            }
        }

        private async UniTask ApplyWindowAsync(WindowUI window, CancellationToken cancellationToken)
        {
            for (int i = 0; i < windows.Count; i++)
            {
                WindowUI w = windows[i];
                if (w.UIRoot == null) continue;

                if (w.isPersistent)
                {
                    w.UIRoot.SetActive(!window.hidePersistents);
                }
                else
                {
                    if (w.MenuButton != null) w.MenuButton.interactable = true;
                    w.UIRoot.SetActive(false);
                }
                window.UIRoot.SetActive(true);
                if (window.MenuButton != null) window.MenuButton.interactable = false;
                if (window.showTopMenu)
                {
                    SetEnableWindow("top menu", true);
                }
            }

            if (window.playFadeInOut)
            {
                await CanvasGroupFader.AnimateAlphaAsync(FadeAlpha, 0, 1, 0.5f, cancellationToken);
            }
        }

        public void ShowPopUpWindow(string popUpName)
        {
            PopUpWindows w = popUpWindows.Find(x => x.Name == popUpName);
            if (w == null || w.Window == null) return;

            w.Window.SetActive(true);
        }

        public void SignOut()
        {
            if (fusion != null) fusion.SignOut();
            else legacy.SignOut();
        }

        public void Setup()
        {
            LoadSettings();
            FullSetUp();
        }

        public void LoadSettings()
        {
            ApplyRuntimeSettings();
            legacy?.ApplySavedLobbyState();

            InputHandler.Initialize();
        }

        private void ApplyRuntimeSettings()
        {
            var settings = RuntimeScope.Root.Container.Resolve<ProjectConfigRoot>().RuntimeSettings;
            if (settings == null) return;

            var resolution = DisplayResolutions.Current == null
                ? RuntimeSettingsProfile.ResolutionApplication.ApplyCurrent
                : RuntimeSettingsProfile.ResolutionApplication.NoApply;
            settings.ApplySettings(resolution, false);
            Application.targetFrameRate = settings.RefreshRates[(int)settings.GetSettingOf("帧率上限")];
            legacy?.ApplyBackgroundVolume((float)settings.GetSettingOf("音乐音量"));
        }

        public void FullSetUp()
        {
            if (LevelIcon != null) LevelIcon.gameObject.SetActive(false);

            legacy?.SetRegionDropdown();
        }

        public void ResetSettings()
        {
            LoadSettings();
            FullSetUp();
        }

        public void Quit()
        {
            confirmationWindow.AskConfirmation(GameTexts.QuitGameConfirmation, () =>
             {
    #if UNITY_EDITOR
                 EditorApplication.ExecuteMenuItem("Edit/Play");
    #else
                 Application.Quit();
    #endif
             });
        }

        public WindowUI AddMainMenuOption(string name, GameObject window, bool showTopMenu = true)
        {
            var refWindow = windows.Find(x => x.Name == "home");

            if (window == null)
            {
                window = new GameObject(name);
                RectTransform rectTransform = window.AddComponent<RectTransform>();
                rectTransform.SetParent(refWindow.UIRoot.transform.parent, false);

                var refRect = refWindow.UIRoot.GetComponent<RectTransform>();
                rectTransform.anchorMin = refRect.anchorMin;
                rectTransform.anchorMax = refRect.anchorMax;
                rectTransform.pivot = refRect.pivot;
                rectTransform.sizeDelta = refRect.sizeDelta;
                rectTransform.anchoredPosition = refRect.anchoredPosition;
            }

            var templateButton = refWindow.MenuButton;
            var btnNew = Instantiate(templateButton.gameObject, templateButton.transform.parent, false);
            btnNew.name = name;
            Button btn = btnNew.GetComponent<Button>();
            btn.onClick.RemoveAllListeners();

            if (!Application.isPlaying)
            {
    #if UNITY_EDITOR
                UnityEditor.Events.UnityEventTools.UnregisterPersistentListener(btn.onClick, 0);
                var targetInfo = UnityEngine.Events.UnityEvent.GetValidMethodInfo(this, nameof(ChangeWindow), new Type[] { typeof(string) });
                UnityEngine.Events.UnityAction<string> methodDelegate = Delegate.CreateDelegate(typeof(UnityEngine.Events.UnityAction<string>), this, targetInfo) as UnityEngine.Events.UnityAction<string>;
                UnityEditor.Events.UnityEventTools.AddStringPersistentListener(btn.onClick, methodDelegate, name);
    #endif
            }
            else
            {
                btn.onClick.AddListener(() => ChangeWindow(name));
            }

            var btnText = btn.GetComponentInChildren<TextMeshProUGUI>(true);
            btnText.text = name.ToUpper();

            var windowUI = new WindowUI()
            {
                Name = name,
                UIRoot = window,
                MenuButton = btn,
                showTopMenu = showTopMenu,
                playFadeInOut = true
            };
            windows.Add(windowUI);

    #if UNITY_EDITOR
            if (!Application.isPlaying)
            {
                UnityEditor.EditorUtility.SetDirty(btn);
                UnityEditor.EditorUtility.SetDirty(btnText);
                UnityEditor.EditorUtility.SetDirty(this);
            }
    #endif
            return windows[windows.Count - 1];
        }

        public static void ShowEmptyLoading(bool active) => Instance.overAllEmptyLoading.SetActive(active);
        public static void ShowOverAllMessage(string text) => Instance.messageWindow?.ShowMessage(text);
        public static void ShowConfirmationWindow(string text, Action onAccept, Action onCancel = null) => Instance.confirmationWindow?.AskConfirmation(text, onAccept, onCancel);

        public void SetRememberMe(bool value)
        {
            if (fusion != null) fusion.SetRememberNickname(value);
            else legacy.SetRememberMe(value);
        }

        [System.Serializable]
        public class WindowUI
        {
            public string Name;
            public GameObject UIRoot;
            public Button MenuButton;
            public bool isPersistent = false;
            public bool hidePersistents = false;
            public bool playFadeInOut = false;
            public bool showTopMenu = true;
        }

        [System.Serializable]
        public class PopUpWindows
        {
            public string Name;
            public GameObject Window;
        }

        [System.Serializable]
        public class LevelUI
        {
            public GameObject Root;
            public Image Icon;
            public TextMeshProUGUI LevelNameText;
        }

        private static LobbyUI _instance;
        public static LobbyUI Instance
        {
            get
            {
                if (_instance == null)
                {
                    _instance = FindObjectOfType<LobbyUI>();
                }
                return _instance;
            }
        }

        private void OnEvt_onGameSettingsChange_ApplyRuntimeSettings(GameSettingsChangedEvent e) => ApplyRuntimeSettings();
    }
}
