using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AddressableAssets;
using Hashtable = ExitGames.Client.Photon.Hashtable;
using Photon.Pun;
using Photon.Realtime;
using ExitGames.Client.Photon;
using Resonance.Core;
using Resonance.Foundation;
using Resonance.Match;
using VContainer;
using VContainer.Unity;
namespace Resonance.Multiplayer
{

    public class NetworkWrapper : NetworkActorBehaviour, IMatchmakingCallbacks, IConnectionCallbacks
    {

        [HideInInspector] public bool hasPingKick = false;
        public bool hasAFKKick { get; set; }
        static readonly RaiseEventOptions EventsAll = new RaiseEventOptions();
        private List<NetworkEventCallbacks> callbackList = new List<NetworkEventCallbacks>();

        private LifetimeScope matchScope;
        private CancellationTokenSource matchStartup;
        private bool roomRequestInFlight;

        private void Awake()
        {
            gameObject.name = "Game Network";
            DontDestroyOnLoad(gameObject);
            EventsAll.Receivers = ReceiverGroup.All;
        }

        private void OnEnable()
        {
            PhotonNetwork.AddCallbackTarget(this);
            PhotonNetwork.NetworkingClient.EventReceived += OnEventCustom;
        }

        private void OnDisable()
        {
            PhotonNetwork.RemoveCallbackTarget(this);
            PhotonNetwork.NetworkingClient.EventReceived -= OnEventCustom;
            ReleaseMatchAssets();
        }

        internal void BeginMatch(Func<bool> start, Action onStarted = null, Action onFailed = null,
            string scene = null, GameMode? mode = null, bool? withBots = null)
        {
            if (matchStartup != null || roomRequestInFlight || PhotonNetwork.InRoom)
            {
                onFailed?.Invoke();
                return;
            }

            matchStartup = CancellationTokenSource.CreateLinkedTokenSource(destroyCancellationToken);
            StartMatch(start, onStarted, onFailed, matchStartup, scene, mode, withBots ?? true).Forget();
        }

        private async UniTask StartMatch(Func<bool> start, Action onStarted, Action onFailed,
            CancellationTokenSource startup, string scene, GameMode? mode, bool includeBots)
        {
            var cancellationToken = startup.Token;
            bool started = false;
            try
            {
                if (matchScope == null)
                {
                    matchScope = RuntimeScope.Root.CreateChild(builder =>
                        builder.Register<MatchAssetPreloader>(
                            resolver =>
                            {
                                var config = resolver.Resolve<ProjectConfigRoot>();
                                return new MatchAssetPreloader(config.factions, config.matchContent,
                                    resolver.Resolve<LifetimeScope>(), scene, mode, includeBots);
                            },
                            Lifetime.Scoped), "MatchScope");
                    await matchScope.Container.Resolve<MatchAssetPreloader>().LoadAsync(cancellationToken);
                }

                cancellationToken.ThrowIfCancellationRequested();
                if (matchScope.Container.Resolve<MatchAssetPreloader>().IsReady)
                {
                    roomRequestInFlight = true;
                    started = start();
                }
            }
            finally
            {
                if (ReferenceEquals(matchStartup, startup))
                {
                    matchStartup = null;
                    if (!started) ReleaseMatchAssets();
                }
                startup.Dispose();
            }

            if (started) onStarted?.Invoke();
            else onFailed?.Invoke();
        }

        internal GameObject ResolveMatchPrefab(AssetReferenceGameObject reference, GameObject legacyPrefab) =>
            reference == null || !reference.RuntimeKeyIsValid()
                ? legacyPrefab
                : GetMatchPrefab(reference.AssetGUID);

        private GameObject GetMatchPrefab(string guid) => matchScope == null
            ? null
            : matchScope.Container?.Resolve<MatchAssetPreloader>().FindPrefab(guid);

        private void ReleaseMatchAssets()
        {
            roomRequestInFlight = false;
            var startup = matchStartup;
            matchStartup = null;
            startup?.Cancel();

            if (matchScope != null)
            {
                matchScope.Dispose();
                matchScope = null;
                RuntimeHud.Current?.Reset();
            }
        }

        public void OnLeftRoom() => ReleaseMatchAssets();
        public void OnDisconnected(DisconnectCause cause) => ReleaseMatchAssets();
        public void OnCreateRoomFailed(short returnCode, string message) => ReleaseMatchAssets();
        public void OnJoinRoomFailed(short returnCode, string message) => ReleaseMatchAssets();

        public void OnJoinedRoom() => roomRequestInFlight = false;
        public void OnCreatedRoom() { }
        public void OnJoinRandomFailed(short returnCode, string message) => roomRequestInFlight = false;
        public void OnFriendListUpdate(List<FriendInfo> friendList) { }
        public void OnConnected() { }
        public void OnConnectedToMaster() { }
        public void OnRegionListReceived(RegionHandler regionHandler) { }
        public void OnCustomAuthenticationResponse(Dictionary<string, object> data) { }
        public void OnCustomAuthenticationFailed(string debugMessage) { }

        public void AddCallback(byte code, Action<Hashtable> callback)
        {
            callbackList.Add(new NetworkEventCallbacks() { Code = code, Callback = callback });
        }

        public static void AddNetworkCallback(byte code, Action<Hashtable> callback)
        {
            if (Instance == null) return;
            Instance.AddCallback(code, callback);
        }

        public void RemoveCallback(Action<Hashtable> callback)
        {
            NetworkEventCallbacks e = callbackList.Find(x => x.Callback == callback);
            if (e != null) { callbackList.Remove(e); }
        }

        public static void RemoveNetworkCallback(Action<Hashtable> callback)
        {
            if (Instance == null) return;
            Instance.RemoveCallback(callback);
        }

        public void OnEventCustom(EventData data)
        {
            if (data.CustomData == null) return;

            switch (data.Code)
            {
                case NetProtocol.KillFeedEvent:
                    KillReportEntry.Instance?.OnMessageReceive((Hashtable)data.CustomData);
                    break;
                default:
                    if(callbackList.Count > 0)
                    {
                        for (int i = 0; i < callbackList.Count; i++)
                        {
                            if(callbackList[i].Code == data.Code)
                            {
                                Hashtable hashTable = (Hashtable)data.CustomData;
                                callbackList[i].Callback.Invoke(hashTable);
                            }
                        }
                    }
                    break;
            }
        }

        public void SendDataOverNetwork(byte code, Hashtable data)
        {
            SendOptions so = new SendOptions();
            PhotonNetwork.RaiseEvent(code, data, EventsAll, so);
        }

        public void SendDataOverNetworkToPlayer(byte code, Hashtable data, Player targetPlayer) =>
            SendDataOverNetworkToPlayer(code, data, targetPlayer.ActorNumber);

        internal void SendDataOverNetworkToPlayer(byte code, Hashtable data, int targetId)
        {
            SendOptions so = new SendOptions();
            RaiseEventOptions reo = new RaiseEventOptions();
            reo.TargetActors = new[] { targetId };
            reo.CachingOption = EventCaching.DoNotCache;
            PhotonNetwork.RaiseEvent(code, data, reo, so);
        }

        public void OnPingKick()
        {
            hasPingKick = true;
        }

        private void OnApplicationQuit()
        {
            ProjectConfigRoot.Instance.ResetInstance();
            Resources.UnloadUnusedAssets();
        }

        public static new Player LocalPlayer { get { return PhotonNetwork.LocalPlayer; } }
        public static Player MasterClient => PhotonNetwork.MasterClient;
        public static string NickName
        {
            get => PhotonNetwork.NickName;
            set => PhotonNetwork.NickName = value;
        }
        public static bool IsConnected { get { return PhotonNetwork.IsConnected; } }
        public static bool IsConnectedInRoom { get { return PhotonNetwork.IsConnected && PhotonNetwork.InRoom; } }
        public static bool IsMasterClient => PhotonNetwork.IsMasterClient;
        public static bool InRoom => PhotonNetwork.InRoom;
        public static Room CurrentRoom => PhotonNetwork.CurrentRoom;
        public static Player[] PlayerList => PhotonNetwork.PlayerList;
        public static Player[] PlayerListOthers => PhotonNetwork.PlayerListOthers;
        public static double Time => PhotonNetwork.Time;
        public static bool OfflineMode
        {
            get => PhotonNetwork.OfflineMode;
            set => PhotonNetwork.OfflineMode = value;
        }
        public static bool IsMessageQueueRunning
        {
            get => PhotonNetwork.IsMessageQueueRunning;
            set => PhotonNetwork.IsMessageQueueRunning = value;
        }

        public static void LeaveRoom(bool becomeInactive = true) => PhotonNetwork.LeaveRoom(becomeInactive);

        public static Hashtable GetRoomProperties()
        {
            return CurrentRoom.CustomProperties;
        }

        public static void SetRoomProperties(Hashtable propertiesToSet, Hashtable expectedProperties = null, WebFlags webFlags = null)
        {
            CurrentRoom.SetCustomProperties(propertiesToSet, expectedProperties, webFlags);
        }

        public static void CleanBuffer()
        {      
            PhotonNetwork.OpCleanActorRpcBuffer(LocalPlayer.ActorNumber);
            PhotonNetwork.OpRemoveCompleteCacheOfPlayer(LocalPlayer.ActorNumber);
        }

        public static int GetPing() => PhotonNetwork.GetPing();

        public static void Destroy(GameObject targetGo) => PhotonNetwork.Destroy(targetGo);

        public class NetworkEventCallbacks
        {
            public byte Code;
            public Action<Hashtable> Callback;
        }

        internal static NetworkWrapper GetOrCreate() =>
            Instance != null ? Instance : _instance = new GameObject("Game Network").AddComponent<NetworkWrapper>();

        private static NetworkWrapper _instance;
        public static NetworkWrapper Instance
        {
            get
            {
                if (_instance == null)
                    _instance = FindObjectOfType<NetworkWrapper>();
                return _instance;
            }
        }
    }
}
