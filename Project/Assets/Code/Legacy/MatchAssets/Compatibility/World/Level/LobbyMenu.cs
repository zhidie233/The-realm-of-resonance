using Cysharp.Threading.Tasks;
using UnityEngine;
using System;
using Resonance.Foundation;
using Resonance.Core;
using Resonance.Match;
using Resonance.Multiplayer;
using Resonance.UI;
namespace Resonance.World
{

    [DefaultExecutionOrder(-800)]
    public class LobbyMenu : NetworkActorBehaviour
    {
        public enum ControlFocus
        {
            None,
            Chat,
            InputBinding
        }

        [Range(0.0f, 5)]
        public float DelayLeave = 1.5f;
        public Action<Team> onWaitUntilRoundFinish;
        public bool isCursorLocked
        {
            get;
            private set;
        }
        public ControlFocus CurrentControlFocus
        {
            get;
            set;
        } = ControlFocus.None;
        public bool isPaused
        {
            get => PauseMenu.IsMenuOpen;
        }
        public bool isApplicationQuitting
        {
            get;
            private set;
        } = false;

        protected virtual void Awake()
        {
            if (!isConnected)
                return;

            var hud = UIReferences.Instance;
            hud.PlayerUI.PlayerUICanvas.enabled = false;
        }

        protected virtual void OnEnable()
        {
            EventBus.Subscribe<LocalPlayerSpawnedEvent>(OnEvt_onLocalPlayerSpawn_OnPlayerSpawn);
            EventBus.Subscribe<LocalPlayerDiedEvent>(OnEvt_onLocalPlayerDeath_OnPlayerLocalDeath);
            EventBus.Subscribe<InputBindingFocusChangedEvent>(OnInputBindingFocusChanged);
            NetworkCallbacks.LeftRoom += OnLeftRoom;
        }

        protected virtual void OnDisable()
        {
            EventBus.Unsubscribe<LocalPlayerSpawnedEvent>(OnEvt_onLocalPlayerSpawn_OnPlayerSpawn);
            EventBus.Unsubscribe<LocalPlayerDiedEvent>(OnEvt_onLocalPlayerDeath_OnPlayerLocalDeath);
            EventBus.Unsubscribe<InputBindingFocusChangedEvent>(OnInputBindingFocusChanged);
            NetworkCallbacks.LeftRoom -= OnLeftRoom;
        }

        void OnPlayerSpawn()
        {
            UIReferences.Instance.PlayerUI.PlayerUICanvas.enabled = true;
            GameController.Instance.IsLocalPlaying = true;
        }

        void OnPlayerLocalDeath()
        {
            UIReferences.Instance.PlayerUI.PlayerUICanvas.enabled = false;
            GameController.Instance.IsLocalPlaying = false;
        }

        protected virtual void Update()
        {
            isCursorLocked = CommonUtil.GetCursorState;
            PauseControl();
            ScoreboardInput();
        }
        void PauseControl()
        {
            if (GameInputDevices.GetKey(KeyCode.LeftAlt))
            {
                if (GameInputDevices.GetMouseButtonDown(0))
                {
                    CommonUtil.LockCursor(true);
                }
            }

            if (GameInputDevices.GetKeyDown(KeyCode.Escape))
            {
                CommonUtil.LockCursor(false);
            }

            if (CurrentControlFocus == ControlFocus.InputBinding) return;

            if (GameInput.Pause()) TogglePause();
        }
        public void TogglePause()
        {
            if (!GameController.Instance.FirstSpawnDone || GameController.Instance.GameFinish) return;

            bool paused = isPaused;
            paused = !paused;
            UIReferences.Instance.ShowMenu(paused);
            CommonUtil.LockCursor(!paused);
            ReticlePainter.Instance?.Show(!paused);
            EventBus.Publish(new GamePausedEvent(paused));
        }

        void ScoreboardInput()
        {
            if (GameController.Instance.GameFinish || PauseMenu.IsMenuOpen) return;

            if (GameInput.Scoreboard())
            {
                PauseMenu.Instance.SetActiveLayouts(PauseMenu.LayoutPart.Body);
                PauseMenu.Instance.OpenWindow("scoreboard");
            }
            else if (GameInput.Scoreboard(GameInputType.Up))
            {
                PauseMenu.Instance.CloseWindow("scoreboard");
            }
        }
        public void OnAutoTeam()
        {
            CommonUtil.LockCursor(true);
            GameController.Instance.IsLocalPlaying = true;
        }

        public void JoinTeam(int id)
        {
            Team team = (Team)id;
            string tn = team.GetTeamName();
            string joinText = isOneTeamMode ? GameTexts.JoinedInMatch : GameTexts.JoinIn;

            if (isOneTeamMode)
            {
                KillReportEntry.Instance.SendMessageEvent(string.Format("{0} {1}", NetworkWrapper.NickName, joinText));
            }
            else
            {
                string jt = string.Format("{0} {1}", joinText, tn);
                KillReportEntry.Instance.SendTeamHighlightMessage(NetworkWrapper.NickName, jt, team);
            }
            CommonUtil.LockCursor(true);
            if (GetGameMode.GetGameModeInfo().spawnOnRoundBegin == GameModeSettings.OnRoundBegin.WaitUntilRoundFinish && GameController.Instance.GameMatchState == MatchState.Playing)
            {
                if (onWaitUntilRoundFinish != null) { onWaitUntilRoundFinish.Invoke(team); }
                GameController.Instance.SetLocalPlayerToTeam(team);
                return;
            }
            GameController.Instance.SpawnPlayer(team);
        }
        public void LeaveRoom(bool save = true)
        {
            if (NetworkWrapper.IsConnected && NetworkWrapper.InRoom)
            {
                NetworkWrapper.CleanBuffer();
                NetworkWrapper.LeaveRoom();
            }
            else
            {
    #if UNITY_EDITOR
                if (isApplicationQuitting) { return; }
    #endif
                CommonUtil.LoadLevel(ProjectConfigRoot.Instance.MainMenuScene);
            }
        }
        public void OnLeftRoom()
        {
            LobbyCamera.Instance?.SetActive(true);
            NetworkWrapper.IsMessageQueueRunning = false;
            MatchTimeManager.Instance.enabled = false;
            if (UIReferences.Instance != null)
                UIReferences.Instance.FinalFade(true).Forget();
        }

        void OnApplicationQuit()
        {
            isApplicationQuitting = true;
        }

        private static LobbyMenu _instance;
        public static LobbyMenu Instance
        {
            get
            {
                if (_instance == null) { _instance = FindObjectOfType<LobbyMenu>(); }
                return _instance;
            }
        }

        private void OnEvt_onLocalPlayerSpawn_OnPlayerSpawn(LocalPlayerSpawnedEvent e) => OnPlayerSpawn();
        private void OnEvt_onLocalPlayerDeath_OnPlayerLocalDeath(LocalPlayerDiedEvent e) => OnPlayerLocalDeath();

        private void OnInputBindingFocusChanged(InputBindingFocusChangedEvent change)
        {
            if (change.Scene != gameObject.scene) return;
            if (change.IsCapturing)
                CurrentControlFocus = ControlFocus.InputBinding;
            else if (CurrentControlFocus == ControlFocus.InputBinding)
                CurrentControlFocus = ControlFocus.None;
        }
    }
}
