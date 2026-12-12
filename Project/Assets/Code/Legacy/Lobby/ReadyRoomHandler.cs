using ExitGames.Client.Photon;
using Photon.Pun;
using Photon.Realtime;
using System.Collections;
using Cysharp.Threading.Tasks;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using HashTable = ExitGames.Client.Photon.Hashtable;
using Resonance.Foundation;
using Resonance.Core;
using Resonance.Actors;
using Resonance.UI;
namespace Resonance.Multiplayer
{

    [UnityEngine.Scripting.APIUpdating.MovedFrom(true, sourceAssembly: "Resonance.Runtime")]
    public class ReadyRoomHandler : NetworkActorBehaviour, IMatchmakingCallbacks, IInRoomCallbacks
    {
        public List<int> readyPlayers = new List<int>();
        static readonly RaiseEventOptions EventsAll = new RaiseEventOptions();

        private bool isLocalReady = false;
        private bool listening;
        private MatchLobby lobby;
        private LobbyUI lobbyView;
        private ReadyRoomUI readyView;

        internal void StartListening(MatchLobby owner, LobbyUI menu)
        {
            if (listening || !isActiveAndEnabled) return;
            lobby = owner;
            lobbyView = menu;
            readyView = GetComponent<ReadyRoomUI>();
            readyView.Bind(this, menu);
            listening = true;
            readyPlayers.Clear();
            PhotonNetwork.AddCallbackTarget(this);
            EventsAll.Receivers = ReceiverGroup.All;
            PhotonNetwork.NetworkingClient.EventReceived += OnEventCustom;
        }

        internal void StopListening()
        {
            if (!listening) return;
            listening = false;
            PhotonNetwork.RemoveCallbackTarget(this);
            PhotonNetwork.NetworkingClient.EventReceived -= OnEventCustom;
        }

        private void OnDisable() => StopListening();

        public void AutoJoinToTeam()
        {
            if (isOneTeamModeUpdate)
            {
                JoinToTeam(Team.All);
            }
            else
            {
                int team1Count = PhotonNetwork.PlayerList.GetPlayersInTeam(Team.Team1).Length;
                int team2Count = PhotonNetwork.PlayerList.GetPlayersInTeam(Team.Team2).Length;
                if (team1Count > team2Count) { JoinToTeam(Team.Team2); }
                else if (team1Count < team2Count) { JoinToTeam(Team.Team1); }
                else { JoinToTeam(Team.Team1); }
            }
        }

        public void JoinToTeam(Team team)
        {
            NetworkWrapper.LocalPlayer.SetPlayerTeam(team);
            ObserverMode.EnterAsSpectator = false;
        }

        void OnLocalEnterInReadyRoom()
        {
            var table = NetPropertyStore.CreateBag();
            table.Add(NetProtocol.UserRole, ProjectConfigRoot.Instance.RolePrefix);
            table.Add(NetProtocol.PlayerTotalScore, RuntimeServices.LocalPlayer.Stats.GetAllTimeScore());
            NetworkWrapper.LocalPlayer.SetCustomProperties(table);
        }
        public void SetLocalPlayerReady()
        {
            isLocalReady = !isLocalReady;
            HashTable table = new HashTable();
            table.Add(NetProtocol.WaitingState, isLocalReady ? (int)PlayerState.Ready : (int)PlayerState.NoReady);
            table.Add(NetProtocol.PlayerID, NetworkWrapper.LocalPlayer.ActorNumber);
            PhotonNetwork.RaiseEvent(NetProtocol.ReadyPlayerReadyEvent, table, EventsAll, SendOptions.SendReliable);
        }
        void OnReceivePlayerState(HashTable data)
        {
            if (!data.ContainsKey(NetProtocol.WaitingState)) return;

            PlayerState state = (PlayerState)(int)data[NetProtocol.WaitingState];
            int playerID = (int)data[NetProtocol.PlayerID];
            if (state == PlayerState.Ready)
            {
                if (!readyPlayers.Contains(playerID)) { readyPlayers.Add(playerID); }
            }
            else
            {
                if (readyPlayers.Contains(playerID)) { readyPlayers.Remove(playerID); }
            }
            OnUpdateStates();
        }
        public void StartGame()
        {
            if (!NetworkWrapper.IsMasterClient) return;

            SetWaitingState(WaitingState.Started);
        }

        void SetWaitingState(WaitingState state)
        {
            HashTable table = new HashTable();
            table.Add(NetProtocol.WaitingState, state);

            HashTable expectTable = new HashTable(1);
            object temp;
            if (PhotonNetwork.CurrentRoom.CustomProperties.TryGetValue(NetProtocol.WaitingState, out temp))
            {
                expectTable[NetProtocol.WaitingState] = temp;
            }

            PhotonNetwork.CurrentRoom.SetCustomProperties(table, expectTable);

        }
        void OnUpdateStates()
        {
            readyView.UpdateAllPlayersStates();
            if (NetworkWrapper.IsMasterClient)
            {
            }
        }
        void OnReceiveInitialInfo(HashTable data)
        {
            string source = (string)data[NetProtocol.PlayerID];
            int[] split = source.Split(","[0]).Select(x => int.Parse(x)).ToArray();
            readyPlayers.AddRange(split);
            OnUpdateStates();
        }
        public void OnEventCustom(EventData data)
        {
            if (data.CustomData == null) return;
            HashTable t = (HashTable)data.CustomData;
            switch (data.Code)
            {
                case NetProtocol.ReadyPlayerReadyEvent:
                    OnReceivePlayerState(t);
                    break;
                case NetProtocol.WaitingInitialSyncEvent:
                    OnReceiveInitialInfo(t);
                    break;
            }
        }
        public void LoadMap()
        {
            CommonUtil.LoadLevel((string)PhotonNetwork.CurrentRoom.CustomProperties[NetProtocol.SceneNameKey]);
        }
        private async UniTask WaitUntilFullyJoin()
        {
            var roomLobby = lobby;
            while (!PhotonNetwork.InRoom)
            {
                await UniTask.Yield(PlayerLoopTiming.Update, destroyCancellationToken);
            }
            if ((string)NetworkWrapper.CurrentRoom.CustomProperties[NetProtocol.RoomPassword] != string.Empty && !roomLobby.JoinedWithPassword)
            {
                PhotonNetwork.LeaveRoom();
                return;
            }
            if (NetworkWrapper.IsMasterClient)
            {
                SetWaitingState(WaitingState.Waiting);
            }
            else
            {
                if ((WaitingState)PhotonNetwork.CurrentRoom.CustomProperties[NetProtocol.WaitingState] == WaitingState.Started)
                {
                    PhotonNetwork.IsMessageQueueRunning = false;
                    LoadMap();
                    return;
                }
            }
            lobbyView.HideAll();
            OnLocalEnterInReadyRoom();
            AutoJoinToTeam();
            await UniTask.Delay(500, cancellationToken: destroyCancellationToken);
            readyView.SetActive(true);
            lobbyView.blackScreenFader.FadeOut(0.4f);
        }
        private async UniTask MoveToMap()
        {
            readyView.ShowLoadingScreen(true);
            await UniTask.Delay(2000, cancellationToken: destroyCancellationToken);
            await lobbyView.blackScreenFader.FadeInAsync(0.3f, destroyCancellationToken);
            LoadMap();
        }
        public bool IsPlayerReady(Player player)
        {
            return readyPlayers.Contains(player.ActorNumber);
        }
        public bool IsLocalReady()
        {
            return isLocalReady;
        }
        public void OnCreatedRoom()
        {
        }
        public void OnCreateRoomFailed(short returnCode, string message)
        {
        }
        public void OnFriendListUpdate(List<FriendInfo> contactList)
        {
        }
        public void OnJoinedRoom()
        {
            if (RuntimeServices.GameData.UsingReadyRoom())
            {
                WaitUntilFullyJoin().Forget();
            }
        }
        public void OnJoinRandomFailed(short returnCode, string message)
        {
        }
        public void OnJoinRoomFailed(short returnCode, string message)
        {
        }
        public void OnLeftRoom()
        {
            readyView.SetActive(false);
            if (PhotonNetwork.IsConnected)
            {
                if (!PhotonNetwork.InLobby) { PhotonNetwork.JoinLobby(); }
                else {  lobbyView.blackScreenFader.FadeOut(0.5f); }
            }
            else
            {
            }
        }
        public void OnPlayerEnteredRoom(Player newPlayer)
        {
            readyView.UpdatePlayerCount();
            if (NetworkWrapper.IsMasterClient)
            {
                HashTable table = new HashTable();
                string rp = string.Join(",", readyPlayers.Select(x => x.ToString()).ToArray());
                table.Add(NetProtocol.PlayerID, rp);
                PhotonNetwork.RaiseEvent(NetProtocol.ReadyPlayerReadyEvent, table, new RaiseEventOptions() { TargetActors = new int[] { newPlayer.ActorNumber } }, SendOptions.SendReliable);
            }
        }
        public void OnPlayerLeftRoom(Player otherPlayer)
        {
            readyView.InstancePlayerList();
            if (readyPlayers.Contains(otherPlayer.ActorNumber)) { readyPlayers.Remove(otherPlayer.ActorNumber); }
        }
        public void OnRoomPropertiesUpdate(HashTable propertiesThatChanged)
        {
            if (propertiesThatChanged.ContainsKey(NetProtocol.WaitingState))
            {
                WaitingState state = (WaitingState)propertiesThatChanged[NetProtocol.WaitingState];
                if (state == WaitingState.Started)
                {
                    PhotonNetwork.IsMessageQueueRunning = false;
                    MoveToMap().Forget();
                }
            }
            else
            {
                readyView.UpdateRoomInfoUI();
                if (propertiesThatChanged.ContainsKey(NetProtocol.GameModeKey) || propertiesThatChanged.ContainsKey(NetProtocol.TeamKey))
                {
                    if (!isOneTeamModeUpdate && NetworkWrapper.LocalPlayer.GetPlayerTeam() == Team.All)
                    {
                        AutoJoinToTeam();
                    }
                    readyView.InstancePlayerList();
                }
                if (propertiesThatChanged.ContainsKey(NetProtocol.PlayerTotalScore) || propertiesThatChanged.ContainsKey(NetProtocol.UserRole))
                {
                    readyView.InstancePlayerList();
                }
            }
        }
        public void OnPlayerPropertiesUpdate(Player targetPlayer, ExitGames.Client.Photon.Hashtable changedProps)
        {
            readyView.UpdatePlayerCount();
            readyView.InstancePlayerList();
        }
        public void OnMasterClientSwitched(Player newMasterClient)
        {
            readyView.UpdateRoomInfoUI();
        }
        [System.Serializable]
        public enum PlayerState
        {
            NoReady = 0,
            Ready = 1,
        }
        [System.Serializable]
        public enum WaitingState
        {
            Waiting = 0,
            Started = 1,
        }
    }
}
