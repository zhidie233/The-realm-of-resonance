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
using Resonance.World;
using Resonance.UI;
namespace Resonance.Multiplayer
{

    public partial class MatchLobby
    {
        public void AutoMatch()
        {
            if (isSeekingMatch)
                return;
            isSeekingMatch = true;
            SearchForMatch(destroyCancellationToken).Forget();
        }

        private async UniTask SearchForMatch(CancellationToken cancellationToken)
        {
            services.View.SeekingMatchUI.SetActive(true);
            await UniTask.Delay(TimeSpan.FromSeconds(3), cancellationToken: cancellationToken);
            services.Network.BeginMatch(() => !cancellationToken.IsCancellationRequested && PhotonNetwork.JoinRandomRoom(),
                StopSeeking, StopSeeking);
        }

        private void StopSeeking()
        {
            isSeekingMatch = false;
            if (this != null) services.View.SeekingMatchUI.SetActive(false);
        }

        public void JoinRoom(string roomName, string scene = null, GameMode? mode = null, bool? withBots = null)
        {
            services.Network.BeginMatch(() => PhotonNetwork.JoinRoom(roomName),
                () => services.View.blackScreenFader.FadeIn(1), scene: scene, mode: mode, withBots: withBots);
        }
        public void OnNoRoomsToJoin(short returnCode, string message)
        {
            int scid = Random.Range(0, services.Rules.SceneTable.Count);
            var mapInfo = services.Rules.SceneTable[scid];
            var allModes = mapInfo.GetAllowedGameModes(GameModes);
            int modeRandom = Random.Range(0, allModes.Length);
            var gameMode = allModes[modeRandom];
            int maxPlayersRandom = Random.Range(0, gameMode.maxPlayers.Length);
            int timeRandom = Random.Range(0, gameMode.roundTimes.Length);
            int randomGoal = Random.Range(0, gameMode.GoalValueOptions.Length);
            var roomInfo = new GameRoomInfo();
            roomInfo.roomName = string.Format("[PUBLIC] {0}{1}", NetworkWrapper.NickName.Substring(0, 2), Random.Range(0, 9999));
            roomInfo.gameMode = gameMode.gameMode;
            roomInfo.time = gameMode.roundTimes[timeRandom];
            roomInfo.sceneName = mapInfo.RealSceneName;
            roomInfo.roundStyle = gameMode.GetAllowedRoundMode();
            roomInfo.autoAssignTeams = gameMode.AutoAssignTeams;
            roomInfo.mapName = mapInfo.ShowName;
            roomInfo.goal = gameMode.GetGoalValue(randomGoal);
            roomInfo.maxPing = MaxPing[CurrentMaxPing];
            roomInfo.password = string.Empty;
            roomInfo.withBots = gameMode.botsEnabled;
            roomInfo.maxPlayers = gameMode.maxPlayers[maxPlayersRandom];
            CreateRoom(roomInfo);
        }
        public void CreateRoom()
        {
            var roomInfo = services.RoomCreatorView.BuildRoomInfo();
            CreateRoom(roomInfo);
        }
        public void CreateRoom(GameRoomInfo roomInfo)
        {
            SetLobbyMessenger(false);
            justCreatedRoomName = roomInfo.roomName;
            JoinedWithPassword = true;
            var roomOption = new ExitGames.Client.Photon.Hashtable();
            roomOption[NetProtocol.TimeRoomKey] = roomInfo.time;
            roomOption[NetProtocol.GameModeKey] = roomInfo.gameMode.ToString();
            roomOption[NetProtocol.SceneNameKey] = roomInfo.sceneName;
            roomOption[NetProtocol.RoomRoundKey] = roomInfo.roundStyle;
            roomOption[NetProtocol.TeamSelectionKey] = roomInfo.autoAssignTeams;
            roomOption[NetProtocol.CustomSceneName] = roomInfo.mapName;
            roomOption[NetProtocol.RoomGoal] = roomInfo.goal;
            roomOption[NetProtocol.MaxPing] = roomInfo.maxPing;
            roomOption[NetProtocol.RoomPassword] = roomInfo.password;
            roomOption[NetProtocol.WithBotsKey] = roomInfo.withBots;
            var options = new RoomOptions
            {
                MaxPlayers = (byte)roomInfo.maxPlayers,
                IsVisible = true,
                IsOpen = true,
                CustomRoomProperties = roomOption,
                CleanupCacheOnLeave = true,
                CustomRoomPropertiesForLobby = roomOption.Keys.Select(x => x.ToString()).ToArray(),
                PublishUserId = true,
                EmptyRoomTtl = 0,
                BroadcastPropsChangeToAll = true,
            };
            services.Network.BeginMatch(() => PhotonNetwork.CreateRoom(roomInfo.roomName, options), () =>
            {
                services.View.blackScreenFader.FadeIn(0.3f);
                if (services.Audio != null) services.Audio.StopBackground();
            }, () => SetLobbyMessenger(true), roomInfo.sceneName, roomInfo.gameMode, roomInfo.withBots);
        }
        public void SignOut()
        {
            PlayerPrefs.SetString(NetProtocol.GetUniqueKey("remembernick"), string.Empty);
            Disconnect();
            services.View.ChangeWindow("player name");
        }
        public void SetRememberMe(bool value)
        {
            rememberMe = value;
        }

        void ILegacyLobby.ApplySavedLobbyState()
        {
            rememberMe = !string.IsNullOrEmpty(PlayerPrefs.GetString(NetProtocol.GetUniqueKey("remembernick"), string.Empty));
            var network = services.Network;
            if (network.hasPingKick)
            {
                services.View.ShowPopUpWindow("ping kick");
                network.hasPingKick = false;
            }
            if (network.hasAFKKick)
            {
                services.View.ShowPopUpWindow("afk kick");
                network.hasAFKKick = false;
            }
        }

        void ILegacyLobby.ApplyBackgroundVolume(float volume)
        {
            RuntimeServices.MusicVolume = volume;

            var audio = services.Audio;
            audio.ForceStopAllFades();
            audio.BackgroundVolume = volume;
            audio.MaxBackgroundVolume = volume;
        }

        public void CheckRoomPassword(RoomInfo room)
        {
            services.View.EnterPasswordUI.SetActive(true);
            checkingRoom = room;
        }

        void ILegacyLobby.SetRegionDropdown()
        {
            var dropdown = services.View.RegionDropdown;
            if (!PhotonNetwork.PhotonServerSettings.AppSettings.UseNameServer)
            {
                dropdown.gameObject.SetActive(false);
                return;
            }

            string key = PlayerPrefs.GetString(NetProtocol.GetUniqueKey("preferredregion"), DefaultServer.ToString());
            string[] regions = Enum.GetNames(typeof(ServerRegionCode));
            for (int index = 0; index < regions.Length; index++)
            {
                if (key != regions[index]) continue;
                int selection = index > 4 ? index - 1 : index;
                dropdown.value = selection;
                ServerRegionID = selection;
                break;
            }
            dropdown.RefreshShownValue();
            dropdown.onValueChanged.AddListener(services.View.ChangeServerCloud);
        }
        public bool SetRoomPassword(string pass)
        {
            if (checkingRoom == null)
            {
                return false;
            }
            if ((string)checkingRoom.CustomProperties[NetProtocol.RoomPassword] == pass && checkingRoom.PlayerCount < checkingRoom.MaxPlayers)
            {
                JoinedWithPassword = true;
                if (PhotonNetwork.GetPing() < (int)checkingRoom.CustomProperties[NetProtocol.MaxPing])
                {
                    JoinRoom(checkingRoom.Name, (string)checkingRoom.CustomProperties[NetProtocol.SceneNameKey], checkingRoom.GetGameMode(), checkingRoom.AllowsBots());
                }
                return true;
            }
            else
            {
                return false;
            }
        }
        public void LoadLocalLevel(string level)
        {
            services.View.blackScreenFader.FadeIn(0.75f, () =>
             {
                 CommonUtil.LoadLevel(level);
             });
        }
        private async UniTask MoveToGameScene(CancellationToken cancellationToken)
        {
            SetLobbyMessenger(false);
            if (services.Audio != null) { services.Audio.StopBackground(); }
            if (!NetworkWrapper.InRoom)
                await UniTask.WaitUntil(() => NetworkWrapper.InRoom, cancellationToken: cancellationToken);
            NetworkWrapper.IsMessageQueueRunning = false;
            CommonUtil.LoadLevel((string)NetworkWrapper.CurrentRoom.CustomProperties[NetProtocol.SceneNameKey]);
        }
        void SetUpGameModes()
        {
            var gameModeTable = new List<GameModeSettings>();
            for (int i = 0; i < services.Rules.gameModeTable.Count; i++)
            {
                if (services.Rules.gameModeTable[i].isEnabled)
                {
                    gameModeTable.Add(services.Rules.gameModeTable[i]);
                }
            }
            GameModes = gameModeTable.ToArray();
        }
        private void OnApplicationQuit()
        {
            quittingApp = true;
            ProjectConfigRoot.isDataCached = false;
            Disconnect();
        }
        void SetLobbyMessenger(bool connect)
        {
            var messenger = services.Messenger;
            if (messenger == null) return;
            if (!services.Rules.lobbyChatEnabled) return;
            if (connect)
            {
                messenger.Connect(PhotonNetwork.PhotonServerSettings.AppSettings.AppIdChat,
                    services.Rules.buildVersion, NetworkWrapper.NickName);
            }
            else { messenger.Disconnect(); }
        }
    }
}
