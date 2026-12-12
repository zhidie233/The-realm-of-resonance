using UnityEngine;
using Hashtable = ExitGames.Client.Photon.Hashtable;
using Photon.Pun;
using Photon.Realtime;
using TMPro;
using System;
using Resonance.Foundation;
using Resonance.Core;
using Resonance.Actors;
using Resonance.Bots;
using Resonance.Multiplayer;
using Resonance.UI;
namespace Resonance.Match
{
    public partial class MatchTimeManager : NetworkActorBehaviour
    {
        public enum RoundFinishCause
        {
            TimeUp,
            GameModeLogic,
            GameFinish,
        }
        public struct NewRoundOptions
        {
            public bool KeepData { get; set; }
            public bool RespawnPlayer { get; set; }

            public NewRoundOptions(bool keepData)
            {
                KeepData = keepData;
                RespawnPlayer = true;
            }
        }

        public static bool HaveTimeStarted() => Instance.TimeState == RoomTimeState.Started;

        private static MatchTimeManager _instance;
        public static MatchTimeManager Instance
        {
            get
            {
                if (_instance == null) { _instance = FindObjectOfType<MatchTimeManager>(); }
                return _instance;
            }
        }

        [SerializeField] private RoomTimeState m_timeState = RoomTimeState.None;
        public RoomTimeState TimeState
        {
            get => m_timeState;
            set
            {
                m_timeState = value;
            }
        }

        public int RoundDuration { get; set; }
        public float CurrentTime { get; set; }

        public bool IsInitialized 
        { 
            get; 
            set; 
        }

        public bool IsPaused
        {
            get;
            set;
        } = false;

        private const string StartTimeKey = "RoomTime";
        private float m_serverTimeReference;
        private const int SECOND = 60;
        private bool roomClose = false;
        private bool isThisActive = true;
        private TextMeshProUGUI TimeText;
        private bool m_timeIsUp = false;
        private int finalCountDown = 10;
        private Action<RoundFinishCause> finishRoundCallback = null;

        protected virtual void Awake()
        {
            if (!NetworkWrapper.IsConnected && !ProjectConfigRoot.Instance.directConnectMode && !SoloRoom.Instance.forceOffline)
            {
                CommonUtil.LoadLevel(ProjectConfigRoot.Instance.MainMenuScene);
                return;
            }
            if(TimeText == null) TimeText = UIReferences.Instance.PlayerUI.TimeText;
            IsPaused = false;
        }

        private void Start()
        {
            if (!NetworkWrapper.IsConnected)
                return;
            if (NetworkWrapper.IsMasterClient)
            {
                Init();
            }
            else
            {
                RemoteInit();
            }
        }
        protected virtual void OnEnable()
        {
            NetworkCallbacks.MasterClientSwitched += OnMasterClientSwitch;
            NetworkCallbacks.RoomPropertiesUpdate += OnRoomPropertiesChange;
        }
        protected virtual void OnDisable()
        {
            NetworkCallbacks.MasterClientSwitched -= OnMasterClientSwitch;
            NetworkCallbacks.RoomPropertiesUpdate -= OnRoomPropertiesChange;
        }
        public void SetActive(bool active)
        {
            isThisActive = active;
        }
        public void Init()
        {
            if (GameController.Instance.GameMatchState == MatchState.Waiting && !isThisActive)
            {
                UIReferences.Instance.SetReadyPlayersText(string.Format(GameTexts.ReadyPlayers, NetworkWrapper.PlayerList.Length, 2), true);
                return;
            }
            if (ProjectConfigRoot.Instance.prematchCountdownEnabled)
            {
                CountDownHandler.Instance.StartCountDown();
                return;
            }
            else
            {
                SetTimeState(RoomTimeState.Started, true);
            }
            GetTime(true);
        }
        public void InitAfterWaiting()
        {
            GetTime(true);
            photonView.RPC(nameof(RpcStartTime), RpcTarget.AllBuffered, 3);
        }
        void RemoteInit()
        {
            if (TimeState == RoomTimeState.StartedAfterCountdown)
            {
                SetTimeState(RoomTimeState.Started);
                GetTime(false);
                return;
            }
            if (NetworkWrapper.CurrentRoom.CustomProperties.ContainsKey(NetProtocol.TimeState))
            {
                TimeState = (RoomTimeState)(int)NetworkWrapper.CurrentRoom.CustomProperties[NetProtocol.TimeState];
                if (TimeState == RoomTimeState.Started)
                {
                    GetTime(false);
                }
                SetTimeState(TimeState);
            }
        }
        public void InitAfterCountdown()
        {
            RoundDuration = (int)NetworkWrapper.CurrentRoom.CustomProperties[NetProtocol.TimeRoomKey];
            m_serverTimeReference = (float)NetworkWrapper.Time;
            if (NetworkWrapper.IsMasterClient)
            {
                Hashtable startTimeProp = new Hashtable();
                startTimeProp.Add(StartTimeKey, m_serverTimeReference);
                NetworkWrapper.CurrentRoom.SetCustomProperties(startTimeProp);
                SetTimeState(RoomTimeState.Started, true);
            }
            else
            {
                SetTimeState(RoomTimeState.StartedAfterCountdown);
                GetTime(false);
            }
            if (!IsInitialized) { GameController.Instance.SetGameState(MatchState.Playing); }
            IsInitialized = true;
            IsPaused = false;
        }
        public void GetTime(bool ResetReference)
        {
            if (NetworkWrapper.CurrentRoom.CustomProperties[NetProtocol.TimeRoomKey] != null)
            {
                RoundDuration = (int)NetworkWrapper.CurrentRoom.CustomProperties[NetProtocol.TimeRoomKey];
            }
            if (NetworkWrapper.IsMasterClient)
            {
                if (ResetReference)
                {
                    m_serverTimeReference = (float)NetworkWrapper.Time;
                    Hashtable startTimeProp = new Hashtable();
                    startTimeProp.Add(StartTimeKey, m_serverTimeReference);
                    NetworkWrapper.CurrentRoom.SetCustomProperties(startTimeProp);
                }
            }
            else
            {
                if (NetworkWrapper.CurrentRoom.CustomProperties[StartTimeKey] != null)
                {
                    m_serverTimeReference = (float)NetworkWrapper.CurrentRoom.CustomProperties[StartTimeKey];
                }
            }
            if (!IsInitialized) { GameController.Instance.SetGameState(MatchState.Playing); }
            IsInitialized = true;
        }
        public void SetTimeState(RoomTimeState state, bool sync = false)
        {
            if (sync && NetworkWrapper.IsMasterClient)
            {
                Hashtable table = new Hashtable();
                table.Add(NetProtocol.TimeState, (int)state);
                NetworkWrapper.CurrentRoom.SetCustomProperties(table);
            }
            TimeState = state;
            if (TimeState == RoomTimeState.Started)
            {
                EventBus.Publish(new MatchStartedEvent());
            }
        }
        protected virtual void Update()
        {
            UpdateTime();
            DisplayTime();
        }
        private void UpdateTime()
        {
            if (!IsInitialized || IsPaused || m_timeIsUp || !isThisActive)
                return;
            float seconds = RoundDuration - ((float)NetworkWrapper.Time - m_serverTimeReference);
            if (seconds > 0.0001f)
            {
                CurrentTime = seconds;
                if (CurrentTime <= 30 && !roomClose && NetworkWrapper.IsMasterClient)
                {
                    roomClose = true;
                    if (RoomSettings.Instance.CurrentRoomInfo.roundStyle == RoundStyle.OneMatch)
                    {
                    }
                }
            }
            else if (seconds <= 0.001 && GetTimeServed == true)
            {
                CurrentTime = 0;
                FinishRound(RoundFinishCause.TimeUp);
            }
            else
            {
                Refresh();
            }
        }
        public void Pause(bool doPause)
        {
            IsPaused = doPause;
        }
        public void RestartTime()
        {
            if (NetworkWrapper.CurrentRoom.CustomProperties[NetProtocol.TimeRoomKey] != null)
            {
                RoundDuration = (int)NetworkWrapper.CurrentRoom.CustomProperties[NetProtocol.TimeRoomKey];
            }
            m_serverTimeReference = (float)NetworkWrapper.Time;
            if (NetworkWrapper.IsMasterClient)
            {
                Hashtable startTimeProp = new Hashtable();
                startTimeProp.Add(StartTimeKey, m_serverTimeReference);
                NetworkWrapper.CurrentRoom.SetCustomProperties(startTimeProp);
            }
        }
        public void SetTimeTextRender(TextMeshProUGUI timeText, bool disableCurrent = true)
        {
            if (disableCurrent)
            {
                if (TimeText != null) TimeText.gameObject.SetActive(false);
                else UIReferences.Instance.PlayerUI.TimeText.gameObject.SetActive(false);                            
            }
            TimeText = timeText;
        }
        public bool IsTimeUp() => m_timeIsUp;
        void OnMasterClientSwitch(Player newMaster)
        {
            if (newMaster.ActorNumber == NetworkWrapper.LocalPlayer.ActorNumber)
            {
                if (TimeState == RoomTimeState.Countdown)
                {
                    CountDownHandler.Instance.StartCountDown();
                }
            }
        }
        void OnRoomPropertiesChange(Hashtable props)
        {
            if (props.ContainsKey(StartTimeKey) && !NetworkWrapper.IsMasterClient)
            {
                RemoteInit();
            }
        }
        private bool GetTimeServed => Time.timeSinceLevelLoad > 7;
    }
}
