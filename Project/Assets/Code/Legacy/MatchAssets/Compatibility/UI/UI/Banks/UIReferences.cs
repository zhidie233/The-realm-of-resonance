using System.Collections;
using Cysharp.Threading.Tasks;
using UnityEngine;
using Photon.Pun;
using Photon.Realtime;
using TMPro;
using Resonance.Foundation;
using Resonance.Core;
using Resonance.Actors;
using Resonance.Match;
using Resonance.Multiplayer;
using Resonance.World;
namespace Resonance.UI
{

    public partial class UIReferences : NetworkActorBehaviour, IInRoomCallbacks
    {
        [FlagEnum, SerializeField] private RoomUILayers m_uiMask = 0;
        public RoomUILayers UIMask
        {
            get => m_uiMask;
            set => m_uiMask = value;
        }

        public IGameResumeScreen ResumeScreen { get; set; }

        [Header("References")]
        public PlayerScoreboard playerScoreboards;
        [SerializeField] private GameObject SuicideButton = null;
        [SerializeField] private GameObject AutoTeamUI = null;
        [SerializeField] private GameObject SpectatorButton = null;
        [SerializeField] private GameObject ChangeTeamButton = null;
        [SerializeField] private TextMeshProUGUI SpawnProtectionText = null;
        [SerializeField] private TextMeshProUGUI RoomNameText = null;
        [SerializeField] private TextMeshProUGUI GameModeText = null;
        [SerializeField] private TextMeshProUGUI MaxPlayerText = null;
        [SerializeField] private TextMeshProUGUI MaxKillsText = null;
        [SerializeField] private TextMeshProUGUI ReadyPlayersText = null;
        public CanvasGroupFader blackScreen;
        public ConfirmationWindow leaveRoomConfirmation;

        private bool inTeam = false;
        private int ChangeTeamTimes = 0;

        private void Awake()
        {
            if (!NetworkWrapper.IsConnected || !NetworkWrapper.InRoom)
                return;

            PhotonNetwork.AddCallbackTarget(this);
            blackScreen.FadeOut(1);

            GetRoomInfo();
        }

        private bool roomUiReady;

        private void Start()
        {
            if (!roomUiReady) TrySetUpRoomUi();
        }

        private void TrySetUpRoomUi()
        {
            if (RoomSettings.Instance == null || !RoomSettings.Instance.RoomInfoFetched ||
                GameController.Instance == null) return;

            SetUpUI();
            roomUiReady = true;
        }

        void OnEnable()
        {
            TrySetUpRoomUi();

            EventBus.Subscribe<LocalPlayerSpawnedEvent>(OnEvt_onLocalPlayerSpawn_OnPlayerSpawn);
            EventBus.Subscribe<HealthPickedUpEvent>(OnEvt_onPickUpHealth_OnPicUpMedKit);
            EventBus.Subscribe<LocalPlayerDiedEvent>(OnEvt_onLocalPlayerDeath_OnLocalPlayerDeath);
            EventBus.Subscribe<RoundEndedEvent>(OnEvt_onRoundEnd_OnRoundFinish);
            NetworkCallbacks.LeftRoom += OnLeftRoom;
        }

        public void SetUpJoinButtons(bool forced = false)
        {
            if (!inTeam && (CanSelectTeamToJoin() || forced))
            {
                playerScoreboards.SetActiveByTeamMode(true);
            }
            else { playerScoreboards.SetActiveJoinButtons(false); }
        }

        private void OnDisable()
        {
            EventBus.Unsubscribe<LocalPlayerSpawnedEvent>(OnEvt_onLocalPlayerSpawn_OnPlayerSpawn);
            EventBus.Unsubscribe<HealthPickedUpEvent>(OnEvt_onPickUpHealth_OnPicUpMedKit);
            EventBus.Unsubscribe<LocalPlayerDiedEvent>(OnEvt_onLocalPlayerDeath_OnLocalPlayerDeath);
            EventBus.Unsubscribe<RoundEndedEvent>(OnEvt_onRoundEnd_OnRoundFinish);
            NetworkCallbacks.LeftRoom -= OnLeftRoom;
            PhotonNetwork.RemoveCallbackTarget(this);
        }

        void OnLocalPlayerDeath()
        {
        }

        void OnRoundFinish()
        {
            playerScoreboards.SetActiveByTeamMode();
            blackScreen.SetAlpha(0);
        }

        void GetRoomInfo()
        {
            GameMode mode = GetGameMode;
            RoomNameText.text = PhotonNetwork.CurrentRoom.Name.ToUpper();
            GameModeText.text = mode.GetName().ToUpper();
            int vs = (!isOneTeamMode) ? PhotonNetwork.CurrentRoom.MaxPlayers / 2 : PhotonNetwork.CurrentRoom.MaxPlayers - 1;
            MaxPlayerText.text = (!isOneTeamMode) ? string.Format("{0} VS {1}", vs, vs) : string.Format("1 VS {0}", vs);       
        }

        public void SetUpUI()
        {
            if (!RoomSettings.Instance.CurrentRoomInfo.autoAssignTeams)
            {
                PauseMenu.Instance.OpenMenu();
            }

            playerScoreboards.gameObject.SetActive(true);
            SetActiveChangeTeamButton(false);
            SetUpJoinButtons();
            UpdateDisplayUI();
            SuicideButton.SetActive(RoomSettings.Instance.canSuicide && GameController.Instance.IsLocalPlaying);

            if (NetworkWrapper.IsConnected)
            {
                if (MaxKillsText != null)
                {
                    int MaxKills = (int)NetworkWrapper.CurrentRoom.CustomProperties[NetProtocol.RoomGoal];
                MaxKillsText.text = string.Format("{0} 击杀", MaxKills);
                }
            }
            if (RuntimeServices.GameData.UsingReadyRoom())
            {
                if (NetworkWrapper.OfflineMode && !NetPropertyStore.ReadCurrentRoom().autoAssignTeams) return;

                SetUpJoinButtons(true);
                SpectatorButton.SetActive(false);
                ShowMenu(false);
            }
        }

        public void ShowMenu(bool active)
        {
            if (active) PauseMenu.Instance.OpenMenu();
            else PauseMenu.Instance.CloseMenu();

            SetActiveChangeTeamButton(ProjectConfigRoot.Instance.allowTeamSwitch && !isOneTeamMode && ChangeTeamTimes <= ProjectConfigRoot.Instance.teamSwitchLimit 
                && !RoomSettings.Instance.AutoAssignTeams && MatchTimeManager.HaveTimeStarted() && ObserverMode.Instance.CanSelectTeam());

            SuicideButton.SetActive(RoomSettings.Instance.canSuicide && GameController.Instance.IsLocalPlaying);

            if (!active)
            {
            }

        }

        public void SetUIMask(RoomUILayers newMask)
        {
            UIMask = newMask;
            UpdateDisplayUI();
            EventBus.Publish(new UIMaskChangedEvent(newMask));
        }

        public void Resume()
        {
            if (!GameController.Instance.FirstSpawnDone) return;

            CommonUtil.LockCursor(true);
            ShowMenu(false);
            ReticlePainter.Instance.Show(true);
            EventBus.Publish(new GamePausedEvent(false));
        }

        public void UpdateDisplayUI()
        {
            PlayerUI?.UpdateUIDisplay();
            if (playerScoreboards != null)
            {
                playerScoreboards.SetActive(UIMask.IsEnumFlagPresent(RoomUILayers.Scoreboards));
                playerScoreboards.BlockScoreboards = !UIMask.IsEnumFlagPresent(RoomUILayers.Scoreboards);
                playerScoreboards.SetActive(UIMask.IsEnumFlagPresent(RoomUILayers.Scoreboards), CanSelectTeamToJoin());
            }
        }

        public void AutoTeam(bool v)
        {
            AutoTeamUI.SetActive(v);
            if (!v)
            {
                PauseMenu.Instance.CloseMenu();
                ObserverMode.Instance.SetActiveUI(false);
                SpectatorButton.SetActive(false);
                inTeam = true;
            }
            else
            {
                if (NetworkWrapper.OfflineMode)
                {
                    AutoTeamUI.GetComponentInChildren<TextMeshProUGUI>().text = GameTexts.StartingOfflineRoom;
                }
            }
        }

        public void OnLeftRoom()
        {
            ShowMenu(false);
        }

        public void OnPlayerEnteredRoom(Player newPlayer)
        {
        }

        public void OnPlayerLeftRoom(Player otherPlayer)
        {
        }

        public void OnPlayerPropertiesUpdate(Player targetPlayer, ExitGames.Client.Photon.Hashtable changedProps)
        {
        }

        public void OnMasterClientSwitched(Player newMasterClient)
        {
        }

        public void OnRoomPropertiesUpdate(ExitGames.Client.Photon.Hashtable propertiesThatChanged)
        {
        } 

        private static UIReferences _instance;
        public static UIReferences Instance
        {
            get
            {
                if (_instance == null) { _instance = FindObjectOfType<UIReferences>(); }
                return _instance;
            }
        }

        private PlayerUIBank _PlayerBank;
        public PlayerUIBank PlayerUI
        {
            get
            {
                if (_PlayerBank == null) { _PlayerBank = transform.GetComponentInChildren<PlayerUIBank>(true); }
                return _PlayerBank;
            }
        }

        private void OnEvt_onLocalPlayerSpawn_OnPlayerSpawn(LocalPlayerSpawnedEvent e) => OnPlayerSpawn();
        private void OnEvt_onPickUpHealth_OnPicUpMedKit(HealthPickedUpEvent e) => OnPicUpMedKit(e.Amount);
        private void OnEvt_onLocalPlayerDeath_OnLocalPlayerDeath(LocalPlayerDiedEvent e) => OnLocalPlayerDeath();
        private void OnEvt_onRoundEnd_OnRoundFinish(RoundEndedEvent e) => OnRoundFinish();
    }
}
