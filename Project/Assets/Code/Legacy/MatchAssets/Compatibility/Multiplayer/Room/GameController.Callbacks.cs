using Cysharp.Threading.Tasks;
using Photon.Pun;
using Photon.Realtime;
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Hashtable = ExitGames.Client.Photon.Hashtable;
using Resonance.Foundation;
using Resonance.Core;
using Resonance.Actors;
using Resonance.Bots;
using Resonance.Match;
using Resonance.World;
using Resonance.UI;
namespace Resonance.Multiplayer
{
    public partial class GameController
    {
        private void OnApplicationQuit()
        {
            PhotonNetwork.Disconnect();
        }
        public void OnPlayerEnteredRoom(Player newPlayer)
        {
            if (NetworkWrapper.IsMasterClient)
            {
                photonView.RPC(nameof(RPCSyncGame), newPlayer, GameMatchState);
            }
            if (newPlayer.GetPlayerTeam() != Team.None)
            {
                var playerData = new GamePlayer()
                {
                    Name = newPlayer.NickName,
                    Team = newPlayer.GetPlayerTeam(),
                    isRealPlayer = true,
                    isAlive = false,
                };
                RegisterGamePlayer(playerData);
            }
        }
        public void OnPlayerLeftRoom(Player otherPlayer)
        {
        }
        public void OnRoomPropertiesUpdate(Hashtable propertiesThatChanged)
        {
        }
        private void NotifyModeOfJoin(Player player) => GameModeLogic?.OnOtherPlayerEnter(player.ActorNumber);

        private void NotifyModeOfLeave(Player player) => GameModeLogic?.OnOtherPlayerLeave(player.ActorNumber);

        private void NotifyModeOfScoreChange(Hashtable changedProperties)
        {
            if (GameModeLogic == null || NetworkWrapper.CurrentRoom == null) return;
            if (changedProperties.ContainsKey(NetProtocol.Team1Score) ||
                changedProperties.ContainsKey(NetProtocol.Team2Score))
            {
                var room = NetworkWrapper.CurrentRoom;
                GameModeLogic.OnTeamScoresChanged(room.GetRoomScore(Team.Team1), room.GetRoomScore(Team.Team2));
            }
        }

        public void OnPlayerPropertiesUpdate(Player targetPlayer, Hashtable changedProps)
        {
            if (changedProps.ContainsKey(NetProtocol.TeamKey))
            {
                if ((string)changedProps[NetProtocol.TeamKey] != Team.None.ToString())
                {
                    CheckPlayersInMatch();
                }
                else
                {
                    if (GameMatchState == MatchState.Waiting)
                    {
                        UIReferences.Instance.SetReadyPlayersText(string.Format(GameTexts.ReadyPlayers, PhotonNetwork.PlayerList.Length, ReadyPlayersAmount), true);
                    }
                }
            }
        }
        public void OnMasterClientSwitched(Player newMasterClient)
        {
            RoomChat.Instance?.SetChatLocally($"We have a new MasterClient: {newMasterClient.NickName}");
        }
        public void OnConnected()
        {
        }
        public void OnConnectedToMaster()
        {
        }
        public void OnDisconnected(DisconnectCause cause)
        {
    #if UNITY_EDITOR
            if (LobbyMenu.Instance.isApplicationQuitting) { return; }
    #endif
            PhotonNetwork.IsMessageQueueRunning = false;
            CommonUtil.LoadLevel(ProjectConfigRoot.Instance.OnDisconnectScene);
        }
        public void OnRegionListReceived(RegionHandler regionHandler)
        {
        }
        public void OnCustomAuthenticationResponse(Dictionary<string, object> data)
        {
        }
        public void OnCustomAuthenticationFailed(string debugMessage)
        {
        }
    }
}
