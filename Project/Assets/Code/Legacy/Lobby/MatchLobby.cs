using Photon.Pun;
using Photon.Realtime;
using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Random = UnityEngine.Random;
using Resonance.Foundation;
using Resonance.Core;
using Resonance.Domain.Networking;
using Resonance.World;
using Resonance.UI;
namespace Resonance.Multiplayer
{

    [UnityEngine.Scripting.APIUpdating.MovedFrom(true, sourceAssembly: "Resonance.Runtime")]
    public partial class MatchLobby : NetworkActorBehaviour, IConnectionCallbacks, ILobbyCallbacks, IMatchmakingCallbacks, ILegacyLobby
    {
        [Header("Photon")]
        public ServerRegionCode DefaultServer = ServerRegionCode.usw;
        [GameToggle] public bool ShowPhotonStatistics;

        [Header("Room Options")]
        public int[] MaxPing = new int[] { 100, 200, 500, 1000 };

        public LobbyConnectionState connectionState { get; private set; } = LobbyConnectionState.Disconnected;
        public int CurrentMaxPing { get; set; }
        public int ServerRegionID { get; set; } = -1;
        public GameModeSettings[] GameModes { get; set; }
        public bool rememberMe { get; set; }
        public string justCreatedRoomName { get; set; }
        public string CachePlayerName { get; set; }
        public bool JoinedWithPassword { get; set; } = false;
        public Action onShowMenu;

        private LobbyServices services;
        private RoomInfo checkingRoom;
        private bool quittingApp = false;
        private bool isSeekingMatch = false;
        bool alreadyLoadHome = false;
        private bool autoRejoinLobby = false;

        void Awake()
        {
            services = new LobbyServices(gameObject.scene, RuntimeScope.Root.Container);
            _ = services.Network;
            SetupPhotonSettings();
            CommonUtil.BlockCursorForUser = false;
            CommonUtil.LockCursor(false);
        }

        private void OnEnable()
        {
            PhotonNetwork.AddCallbackTarget(this);
            services.ReadyRoom?.StartListening(this, services.View);
        }

        private void Start()
        {
            services.Audio?.PlayBackground();
            services.View.InitializeLegacy(this);
            InitialLoadProcess(destroyCancellationToken).Forget();
        }

        private void Update()
        {
            if (NetworkWrapper.IsConnected && ProjectConfigRoot.isDataCached)
                services.View.PlayerNameText.text = RuntimeServices.LocalPlayer.FullNickName();
        }

        bool ILegacyLobby.ShowStatistics => ShowPhotonStatistics;
        int ILegacyLobby.CheckPlayerName(string name) => services.Rules.CheckPlayerName(name);
        void ILegacyLobby.ShowMenu() => onShowMenu?.Invoke();

        void SetupPhotonSettings()
        {
            PhotonNetwork.UseRpcMonoBehaviourCache = true;
            NetworkWrapper.OfflineMode = false;
            NetworkWrapper.IsMessageQueueRunning = true;
            PhotonNetwork.EnableCloseConnection = true;
            PhotonNetwork.PhotonServerSettings.AppSettings.FixedRegion = DefaultServer.ToString();
        }

        private async UniTask InitialLoadProcess(CancellationToken cancellationToken)
        {
            services.Loading
                .SetActive(true)
                .SetText(GameTexts.LoadingLocalContent);

            if (!ProjectConfigRoot.isDataCached)
            {
                await ProjectConfigRoot.LoadAsync(cancellationToken);
                await UniTask.Yield(PlayerLoopTiming.LastPostLateUpdate, cancellationToken);
            }

            SetUpGameModes();
            services.View.Setup();

            await services.View.blackScreenFader.FadeOutAsync(1, cancellationToken);

            services.Loading
                .SetActive(true);

            GetPlayerName();
        }

        void OnDisable()
        {
            services.ReadyRoom?.StopListening();
            PhotonNetwork.RemoveCallbackTarget(this);
        }

        public void ConnectPhoton()
        {
            if (NetworkWrapper.IsConnected) return;

            connectionState = LobbyConnectionState.Connecting;
            PhotonNetwork.GameVersion = services.Rules.buildVersion;
            AuthenticationValues authValues = new AuthenticationValues(NetworkWrapper.NickName);

            PhotonNetwork.AuthValues = authValues;
            if (ServerRegionID == -1 || !PhotonNetwork.PhotonServerSettings.AppSettings.UseNameServer)
            {
                PhotonNetwork.ConnectUsingSettings();
            }
            else
            {
                ConnectToServerRegion(ServerRegionID, true);
            }

            services.Loading
                .SetActive(true)
                .SetText(GameTexts.ConnectingToGameServer);
        }
        public void ConnectToServerRegion(int id, bool initialConnection = false)
        {
            if (PhotonNetwork.IsConnected && !initialConnection)
            {
                connectionState = LobbyConnectionState.ChangingRegion;
                services.Loading.SetActive(true)
               .SetText(GameTexts.ConnectingToGameServer);

                ServerRegionID = id;
                Invoke(nameof(DelayDisconnect), 0.2f);
                return;
            }

            if (!string.IsNullOrEmpty(PhotonNetwork.PhotonServerSettings.AppSettings.AppIdRealtime))
            {
                connectionState = LobbyConnectionState.Connecting;
                var code = ServerRegionCode.usw;
                if (id > 3) { id++; }
                code = (ServerRegionCode)id;
                PhotonNetwork.NetworkingClient.AppId = PhotonNetwork.PhotonServerSettings.AppSettings.AppIdRealtime;
                PhotonNetwork.ConnectToRegion(code.ToString());
                PlayerPrefs.SetString(NetProtocol.GetUniqueKey("preferredregion"), code.ToString());
            }
            else
            {
                Debug.LogWarning("切换服务器需要 AppId，请在 PhotonServerSettings 中填写。");
            }
        }

        public void Disconnect()
        {
            SetLobbyMessenger(false);
            if (NetworkWrapper.IsConnected)
            {
                PhotonNetwork.Disconnect();
            }
        }

        void DelayDisconnect() => PhotonNetwork.Disconnect();
        private readonly Dictionary<string, RoomInfo> visibleRooms = new Dictionary<string, RoomInfo>();

        public void ServerList(List<RoomInfo> roomList)
        {
            foreach (var room in roomList)
            {
                if (!room.IsOpen || !room.IsVisible || room.RemovedFromList)
                    visibleRooms.Remove(room.Name);
                else
                    visibleRooms[room.Name] = room;
            }
            var rows = visibleRooms.Values.Where(room => room.Name != justCreatedRoomName)
                .Select(CreateRoomRow).ToArray();
            services.RoomList.Render(rows);
        }

        private LobbyRoomRow CreateRoomRow(RoomInfo room)
        {
            var summary = new NetworkRoomSummary(room.Name, room.PlayerCount, room.MaxPlayers);
            var properties = room.CustomProperties;
            bool requiresPassword = !string.IsNullOrEmpty((string)properties[NetProtocol.RoomPassword]);
            string goal = $"{properties[NetProtocol.RoomGoal]} {room.GetGameMode().GetModeInfo().GoalName}";
            return new LobbyRoomRow(summary, () => SelectListedRoom(room, requiresPassword),
                (string)properties[NetProtocol.CustomSceneName], (string)properties[NetProtocol.GameModeKey],
                goal, $"{(int)properties[NetProtocol.MaxPing]} ms", requiresPassword);
        }

        private void SelectListedRoom(RoomInfo room, bool requiresPassword)
        {
            if (PhotonNetwork.GetPing() >= (int)room.CustomProperties[NetProtocol.MaxPing])
            {
                services.View.ShowPopUpWindow("max room ping");
                return;
            }
            if (requiresPassword)
                CheckRoomPassword(room);
            else if (room.PlayerCount < room.MaxPlayers)
                JoinRoom(room.Name, (string)room.CustomProperties[NetProtocol.SceneNameKey], room.GetGameMode(), room.AllowsBots());
        }

        public void SetNickName(string nick)
        {
            nick = nick.Replace("\n", "").Trim();
            if (services.Rules.guardDuplicateSessions)
            {
                if (string.IsNullOrEmpty(NetworkWrapper.NickName))
                {
                    CachePlayerName = nick;
                }
                else NetworkWrapper.NickName = nick;
            }
            else NetworkWrapper.NickName = nick;
            if (rememberMe)
            {
                PlayerPrefs.SetString(NetProtocol.GetUniqueKey("remembernick"), nick);
            }
        }
        void GetPlayerName()
        {

            if (string.IsNullOrEmpty(NetworkWrapper.NickName))
            {
                GeneratePlayerName();
            }
            else
            {
                GoToMainMenu();
            }
        }
        void GeneratePlayerName()
        {
            connectionState = LobbyConnectionState.WaitingForUserName;
            if (!rememberMe)
            {
                string storedNick = NetProtocol.GetUniqueKey("playername");
                if (!PlayerPrefs.HasKey(storedNick) || !services.Rules.persistNickname)
                {
                    CachePlayerName = string.Format(services.Rules.visitorNameFormat, Random.Range(1, 9999));
                }
                else if (services.Rules.persistNickname)
                {
                    CachePlayerName = PlayerPrefs.GetString(storedNick, string.Format(services.Rules.visitorNameFormat, Random.Range(1, 9999)));
                }
                services.View.PlayerNameField.text = CachePlayerName;
                SetNickName(CachePlayerName);
                services.View.ChangeWindow("player name");
                services.Loading.HideIn(0.2f, true);
            }
            else
            {
                CachePlayerName = PlayerPrefs.GetString(NetProtocol.GetUniqueKey("remembernick"));
                if (string.IsNullOrEmpty(CachePlayerName))
                {
                    rememberMe = false;
                    GeneratePlayerName();
                    return;
                }
                SetNickName(CachePlayerName);
                GoToMainMenu();
            }
        }
        void GoToMainMenu()
        {
            if (!NetworkWrapper.IsConnected)
            {
                ConnectPhoton();
            }
            else
            {
                if (!PhotonNetwork.InLobby)
                {
                    if (PhotonNetwork.NetworkClientState != ClientState.JoiningLobby)
                    {
                        PhotonNetwork.JoinLobby();
                    }
                }
                else
                {
                    if (string.IsNullOrEmpty(NetworkWrapper.NickName))
                    {
                        Debug.LogError("玩家昵称尚未通过验证。");
                    }
                    connectionState = LobbyConnectionState.Connected;
                    if (!alreadyLoadHome) { services.View.Home(); alreadyLoadHome = true; }
                    SetLobbyMessenger(true);
                    ResetValues();
                    services.Loading.HideIn(0.2f, true);
                    autoRejoinLobby = true;
                    PhotonNetwork.LeaveLobby();
                }
            }
        }
        public void SetPlayerName(string InputName)
        {
            CachePlayerName = InputName;
            PlayerPrefs.SetString(NetProtocol.GetUniqueKey("playername"), CachePlayerName);
            SetNickName(CachePlayerName);
            ConnectPhoton();
        }
        public bool EnterPassword(string password)
        {
            if (services.Rules.CheckPasswordUse(CachePlayerName, password))
            {
                SetNickName(CachePlayerName);
                ConnectPhoton();
                return true;
            }
            else
            {
                return false;
            }
        }
    }
}
