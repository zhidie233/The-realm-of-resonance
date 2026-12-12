using Photon.Pun;
using Photon.Realtime;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Hashtable = ExitGames.Client.Photon.Hashtable;
using Resonance.Foundation;
using Resonance.Core;
using Resonance.Match;
using Resonance.Multiplayer;
using Resonance.World;
using Resonance.Domain.Networking;
namespace Resonance.Bots
{

    public partial class AIManager : NetworkActorBehaviour
    {
        [Header("设置")]
        public int updateBotsLookAtEach = 50;
        [HideInInspector] public List<Transform> AllBotsTransforms = new List<Transform>();
        [HideInInspector] public List<GameBotProperties> BotsStatistics = new List<GameBotProperties>();
        public bool BotsActive { get; set; }
        public bool HasMasterInfo { get; set; } = false;

        public delegate void EEvent(List<GameBotProperties> stats);
        public static EEvent OnMaterStatsReceived;
        public delegate void StatEvent(GameBotProperties stat);
        public static StatEvent OnBotStatUpdate;

        private GameController MatchController;
        private List<PlayersSlots> Team1PlayersSlots = new List<PlayersSlots>();
        private List<PlayersSlots> Team2PlayersSlots = new List<PlayersSlots>();
        private List<string> BotsNames = new List<string>();
        private List<AIBotCore> SpawningBots = new List<AIBotCore>();
        private List<string> lastLifeBots = new List<string>();
        private int NumberOfBots = 5;
        private List<AIBotCore> AllBots = new List<AIBotCore>();
        private List<PlayerReferencesCommon> targetsLists = new List<PlayerReferencesCommon>();
        private bool isMasterAlreadyInTeam = false;

        private void Awake()
        {
            MatchController = GameController.Instance;
            BotsNames.AddRange(GameTexts.RandomNames);
            NetworkCallbacks.PlayerPropertiesUpdate += OnPhotonPlayerPropertiesChanged;
            NetworkCallbacks.PlayerEnteredRoom += OnPlayerEnter;
            NetworkCallbacks.MasterClientSwitched += OnMasterClientSwitched;
            NetworkCallbacks.PlayerLeftRoom += OnPlayerLeft;

            if (!NetworkWrapper.IsConnected)
                return;

            CheckViewAllocation();
            BotsActive = (bool)NetworkWrapper.CurrentRoom.CustomProperties[NetProtocol.WithBotsKey];
            NumberOfBots = NetworkWrapper.CurrentRoom.MaxPlayers;

            EventBus.Subscribe<RemoteActorChangedEvent>(OnEvt_onRemoteActorChange_OnRemotePlayerChange);
            EventBus.Subscribe<LocalPlayerDiedEvent>(OnEvt_onLocalPlayerDeath_OnLocalDeath);
            EventBus.Subscribe<LocalPlayerSpawnedEvent>(OnEvt_onLocalPlayerSpawn_OnLocalPlayerSpawn);
        }

        private void Start()
        {
            FirstSpawn();
            if (RuntimeServices.GameData.UsingReadyRoom() && NetworkWrapper.IsMasterClient)
            {
                this.InvokeAfter(2, SyncBotsDataToAllOthers);
            }
        }
        void FirstSpawn()
        {
            if (NetworkWrapper.IsMasterClient)
            {
                SetUpSlots(true);
                if (BotsActive)
                {
                    if (isOneTeamMode)
                    {
                        int requiredBots = EmptySlotsCount(Team.All);
                        for (int i = 0; i < requiredBots; i++)
                        {
                            SpawnBot(null, Team.All);
                        }
                    }
                    else
                    {
                        int half = EmptySlotsCount(Team.Team1);
                        for (int i = 0; i < half; i++)
                        {
                            SpawnBot(null, Team.Team1);
                        }
                        half = EmptySlotsCount(Team.Team2);
                        for (int i = 0; i < half; i++)
                        {
                            SpawnBot(null, Team.Team2);
                        }
                    }
                }
            }
        }

        private void OnDisable()
        {
            NetworkCallbacks.PlayerPropertiesUpdate -= OnPhotonPlayerPropertiesChanged;
            NetworkCallbacks.PlayerEnteredRoom -= OnPlayerEnter;
            NetworkCallbacks.MasterClientSwitched -= OnMasterClientSwitched;
            NetworkCallbacks.PlayerLeftRoom -= OnPlayerLeft;
            EventBus.Unsubscribe<RemoteActorChangedEvent>(OnEvt_onRemoteActorChange_OnRemotePlayerChange);
            EventBus.Unsubscribe<LocalPlayerDiedEvent>(OnEvt_onLocalPlayerDeath_OnLocalDeath);
            EventBus.Unsubscribe<LocalPlayerSpawnedEvent>(OnEvt_onLocalPlayerSpawn_OnLocalPlayerSpawn);
        }
        void SyncBotsDataToAllOthers()
        {
            if (!NetworkWrapper.IsMasterClient) return;

            Player[] players = NetworkWrapper.PlayerList;
            string line = GetCompiledBotsData();
            photonView.RPC(nameof(SyncAllBotsStats), RpcTarget.Others, line, 0);
            line = GetCompiledSlotsData();
            photonView.RPC(nameof(SyncAllBotsStats), RpcTarget.Others, line, 1);
            EventBus.Publish(new BotsInitializedEvent());
        }
        public string GetCompiledBotsData()
        {
            string line = string.Empty;
            for (int i = 0; i < BotsStatistics.Count; i++)
            {
                GameBotProperties b = BotsStatistics[i];
                line += string.Format("{0},{1},{2},{3},{4},{5}|", b.Name, b.Kills, b.Deaths, b.Score, (int)b.Team, b.ViewID);
            }
            return line;
        }
        public string GetCompiledSlotsData()
        {
            string line = string.Empty;
            for (int i = 0; i < Team1PlayersSlots.Count; i++)
            {
                var d = Team1PlayersSlots[i];
                line += string.Format("{0},{1}|", d.Player, d.Bot);
            }
            line += "&";
            if (!isOneTeamMode)
            {
                for (int i = 0; i < Team2PlayersSlots.Count; i++)
                {
                    var d = Team2PlayersSlots[i];
                    line += string.Format("{0},{1}|", d.Player, d.Bot);
                }
            }
            return line;
        }
    }
}
