using Cysharp.Threading.Tasks;
using Photon.Pun;
using Photon.Realtime;
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Hashtable = ExitGames.Client.Photon.Hashtable;
using Resonance.Foundation;
using Resonance.Domain.Match;
using Resonance.Core;
using Resonance.Actors;
using Resonance.Bots;
using Resonance.Match;
using Resonance.World;
using Resonance.UI;
namespace Resonance.Multiplayer
{
    public partial class GameController : NetworkActorBehaviour, IInRoomCallbacks, IConnectionCallbacks
    {
        public MatchState GameMatchState;
        public Action onAllPlayersRequiredIn;
        public List<Player> connectedPlayerList = new List<Player>();
        public List<GamePlayer> OthersActorsInScene = new List<GamePlayer>();
        public GamePlayer LocalActor { get; set; } = new GamePlayer();
        public bool IsLocalWaitingForSpawn { get; set; }
        public int Headshots { get; set; }
        public IGameMode GameModeLogic { get; private set; }
        public bool GameFinish { get; set; }
        public bool IsLocalPlaying { get; set; }
        public new GameObject LocalPlayer { get; set; }
        public PlayerRig LocalPlayerReferences { get; set; }
        public PrefabPatch OverridePlayerPrefab { get; set; }
        public string LastInstancedPlayerPrefabName { get; private set; }

        public static int LocalPlayerViewID = -1;
        public static int SuicideCount = 0;
        public static bool Joined = false;

        private int ReadyPlayersAmount = 1;
        private float StartPlayTime;
        private bool registered = false;
        private Queue<Func<GameObject, Vector3, Quaternion, Team, bool>> spawnFilters;

        void Awake()
        {
            CheckViewAllocation();
            if (!registered) { PhotonNetwork.AddCallbackTarget(this); registered = true; }

            PhotonNetwork.IsMessageQueueRunning = true;
            CommonUtil.BlockCursorForUser = false;
            PlayerTagDrawer.BlockDraw = false;
            Joined = false;
            SuicideCount = 0;
            StartPlayTime = Time.time;

            LocalActor.isRealPlayer = true;
            LocalActor.Name = PhotonNetwork.NickName;

            ReticlePainter.Instance.Show(false);
            if (RuntimeServices.GameData.UsingReadyRoom() && NetworkWrapper.LocalPlayer.GetPlayerTeam() != Team.None)
            {
                Invoke(nameof(SpawnPlayerWithCurrentTeam), 2);
            }
        }

        void Start()
        {
            if (GameModeLogic == null)
            {
                Debug.LogWarning("尚未指定游戏模式。");
            }
        }

        private void OnEnable()
        {
            EventBus.Subscribe<RemoteActorChangedEvent>(HandleRemoteActorChanged);
        }

        private void OnDisable()
        {
            EventBus.Unsubscribe<RemoteActorChangedEvent>(HandleRemoteActorChanged);
            if (registered)
                PhotonNetwork.RemoveCallbackTarget(this);
            if (GameModeLogic != null)
            {
                NetworkCallbacks.PlayerEnteredRoom -= NotifyModeOfJoin;
                NetworkCallbacks.RoomPropertiesUpdate -= NotifyModeOfScoreChange;
                NetworkCallbacks.PlayerLeftRoom -= NotifyModeOfLeave;
                EventBus.Unsubscribe<LocalPlayerDiedEvent>(HandleLocalPlayerDeathForMode);
            }
        }
        public bool IsGameMode(GameMode mode, IGameMode logic)
        {
            bool isIt = GetGameMode == mode;
            if (isIt)
            {
                if (GameModeLogic != null)
                {
                    Debug.LogError("已指定过游戏模式，每局只能指定一个。");
                    return false;
                }
                GameModeLogic = logic;
                NetworkCallbacks.PlayerEnteredRoom += NotifyModeOfJoin;
                NetworkCallbacks.RoomPropertiesUpdate += NotifyModeOfScoreChange;
                NetworkCallbacks.PlayerLeftRoom += NotifyModeOfLeave;
                EventBus.Subscribe<LocalPlayerDiedEvent>(HandleLocalPlayerDeathForMode);
            }
            return isIt;
        }
        public void SetPointFromLocalPlayer(int points, GameMode mode)
        {
            if (GameModeLogic == null) return;
            if (mode != GetGameMode) return;
            GameModeLogic.OnLocalPoint(points, NetworkWrapper.LocalPlayer.GetPlayerTeam());
        }
        public void SetPoint(int points, GameMode mode, Team team)
        {
            if (GameModeLogic == null) return;
            if (mode != GetGameMode) return;
            GameModeLogic.OnLocalPoint(points, team);
        }
        public void OnLocalPlayerKill()
        {
            if (GameModeLogic == null) return;
            GameModeLogic.OnLocalPlayerKill();
        }
        public bool isLocalPlayerWinner()
        {
            if (GameModeLogic == null) return false;
            return GameModeLogic.isLocalPlayerWinner;
        }
        public bool WaitForPlayers(int MinPlayers)
        {
            if (MinPlayers > 1)
            {
                if (isOneTeamMode)
                {
                    if (PhotonNetwork.PlayerList.Length >= MinPlayers) return false;
                }
                else
                {
                    if (PhotonNetwork.PlayerList.Length >= MinPlayers)
                    {
                        if (PhotonNetwork.PlayerList.GetPlayersInTeam(Team.Team1).Length > 0 && PhotonNetwork.PlayerList.GetPlayersInTeam(Team.Team2).Length > 0)
                        {
                            if (onAllPlayersRequiredIn != null) { onAllPlayersRequiredIn.Invoke(); }
                            return false;
                        }
                    }
                }
            }
            ReadyPlayersAmount = MinPlayers;
            SetGameState(MatchState.Waiting);
            return true;
        }
        [PunRPC]
        void RPCSyncGame(MatchState state)
        {
            GameMatchState = state;
            if (!NetworkWrapper.IsMasterClient)
            {
                MatchTimeManager.Instance.Init();
            }
        }
        public void SetGameState(MatchState state)
        {
            if (!NetworkWrapper.IsMasterClient)
            {
                return;
            }
            else
            {
                if (state == MatchState.Starting)
                {
                    if (GetGameMode.GetGameModeInfo().HideRoomAfterStart)
                    {
                        PhotonNetwork.CurrentRoom.IsVisible = false;
                        PhotonNetwork.CurrentRoom.IsOpen = false;
                    }
                }
            }
            CheckViewAllocation();
            PhotonNetwork.RegisterPhotonView(photonView);
            photonView.RPC(nameof(RPCMatchState), RpcTarget.All, state);
        }
        [PunRPC]
        void RPCMatchState(MatchState state)
        {
            GameMatchState = state;
            EventBus.Publish(new MatchStateChangedEvent(state));
            CheckPlayersInMatch();
        }
        private void CheckPlayersInMatch()
        {
            var ui = UIReferences.Instance;
            var clock = MatchTimeManager.Instance;
            if (clock.IsInitialized || GameMatchState != MatchState.Waiting)
            {
                ui.SetReadyPlayersText("", false);
                return;
            }

            var players = PhotonNetwork.PlayerList;
            int total = players.Length;
            int team1 = 0;
            int team2 = 0;
            bool needsTeams = !isOneTeamMode;
            if (needsTeams)
            {
                team1 = players.GetPlayersInTeam(Team.Team1).Length;
                team2 = players.GetPlayersInTeam(Team.Team2).Length;
                var bots = AIManager.Instance;
                if (bots.BotsActive)
                {
                    total += bots.BotsStatistics.Count;
                    team1 += bots.GetAllBotsInTeam(Team.Team1).Count;
                    team2 += bots.GetAllBotsInTeam(Team.Team2).Count;
                }
            }

            var readiness = MatchStartRules.Evaluate(total, ReadyPlayersAmount, needsTeams, team1, team2);
            if (readiness == MatchReadiness.WaitingForPlayers)
            {
                ui.SetReadyPlayersText(string.Format(GameTexts.ReadyPlayers, players.Length, ReadyPlayersAmount), true);
                return;
            }
            if (readiness == MatchReadiness.WaitingForTeams)
            {
                ui.SetReadyPlayersText(GameTexts.WaitingTeamBalance, true);
                return;
            }

            if (NetworkWrapper.IsMasterClient) clock.InitAfterWaiting();
            SetGameState(MatchState.Starting);
            clock.SetTimeState(RoomTimeState.Started, true);
            onAllPlayersRequiredIn?.Invoke();
            ui.SetReadyPlayersText("", false);
        }

        public Camera CameraRendered => CameraOwnerTag.Resolve(gameObject.scene);
        private bool _enterInGame = false;
        public bool FirstSpawnDone
        {
            get
            {
                return _enterInGame;
            }
            set
            {
                _enterInGame = value;
            }
        }
        public float PlayedTime => (Time.time - StartPlayTime);
        private static GameController _instance;
        public static GameController Instance
        {
            get
            {
                if (_instance == null) { _instance = FindObjectOfType<GameController>(); }
                return _instance;
            }
        }
        private void HandleLocalPlayerDeathForMode(LocalPlayerDiedEvent _) => GameModeLogic?.OnLocalPlayerDeath();

        private void HandleRemoteActorChanged(RemoteActorChangedEvent e) => OnRemoteActorChange(e.Data);
    }
}
