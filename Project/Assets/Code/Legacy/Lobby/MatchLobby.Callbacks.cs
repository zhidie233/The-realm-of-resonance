using Photon.Pun;
using Photon.Realtime;
using System;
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
        public void OnConnected()
        {
            if (PhotonNetwork.PhotonServerSettings.AppSettings.UseNameServer)
            {
            }
            else
            {
            }
        }
        public void OnConnectedToMaster()
        {
            PhotonNetwork.JoinLobby();
        }
        public void OnJoinedLobby()
        {
            if (autoRejoinLobby)
            {
                autoRejoinLobby = false;
                return;
            }
            services.View.Home();
            if (string.IsNullOrEmpty(NetworkWrapper.NickName))
            {
                connectionState = LobbyConnectionState.Authenticating;
                RequestSessionVerification();
                services.Loading.SetText(GameTexts.VerifyingSession);
            }
            else
            {
                connectionState = LobbyConnectionState.Connected;
                services.Loading.SetActive(true).HideIn(2, true);
            }
            SetLobbyMessenger(true);
            ResetValues();
        }
        private void RequestSessionVerification()
        {
            var user = new string[] { CachePlayerName };
            PhotonNetwork.FindFriends(user);
        }
        public void OnDisconnected(DisconnectCause cause)
        {
            if (cause == DisconnectCause.DisconnectByClientLogic)
            {
                if (quittingApp)
                {
                    return;
                }
                if (ServerRegionID == -1 && connectionState != LobbyConnectionState.Authenticating && PhotonNetwork.PhotonServerSettings.AppSettings.UseNameServer)
                {
                }
                else if (connectionState == LobbyConnectionState.ChangingRegion)
                {
                    ConnectToServerRegion(ServerRegionID);
                    visibleRooms.Clear();
                    services.RoomList?.Render(Array.Empty<LobbyRoomRow>());
                    return;
                }
                else if (connectionState == LobbyConnectionState.Authenticating)
                {
                    services.Loading.SetText(GameTexts.FinishingUp);
                    if (PhotonNetwork.PhotonServerSettings.AppSettings.UseNameServer)
                    {
                        PhotonNetwork.AuthValues = new AuthenticationValues(NetworkWrapper.NickName);
                        if (ServerRegionID == -1)
                        {
                            ConnectPhoton();
                        }
                        else
                        {
                            ConnectToServerRegion(ServerRegionID);
                        }
                    }
                    else
                    {
                        ConnectPhoton();
                    }
                    return;
                }
                else
                {
                }
            }
            else
            {
                services.View.blackScreenFader.FadeOut(1);
                services.View.connectionPopupMessage.SetConfirmationText(GameTexts.TryAgain.ToUpper());
                if (cause != DisconnectCause.CustomAuthenticationFailed)
                {
                    services.View.connectionPopupMessage.AskConfirmation(string.Format(GameTexts.DisconnectCause, cause.ToString()), () =>
                    {
                        ConnectPhoton();
                        Debug.LogWarning("连接服务器失败，原因：" + cause);
                    });
                }
            }
            connectionState = LobbyConnectionState.Disconnected;
        }
        public void OnRoomListUpdate(List<RoomInfo> roomList)
        {
            ServerList(roomList);
        }
        public void OnRegionListReceived(RegionHandler regionHandler)
        {
        }
        public void ResetValues()
        {
            var roomView = services.RoomCreatorView;
            if (roomView != null)
            {
                var creator = services.RoomCreator;
                roomView.SetupSelectors(creator.defaultRoomPrefix, creator.BuildRoomInfo, services.Rules.SceneTable, GameModes, MaxPing);
            }
            NetworkWrapper.IsMessageQueueRunning = true;
        }
        public void OnJoinedRoom()
        {
            if (!RuntimeServices.GameData.UsingReadyRoom())
            {
                MoveToGameScene(destroyCancellationToken).Forget();
            }
            else
            {
                SetLobbyMessenger(false);
            }
        }
        public void OnCustomAuthenticationResponse(Dictionary<string, object> data)
        {
            Debug.LogWarning("收到自定义验证响应。");
            foreach (var item in data)
            {
            }
        }
        public void OnCustomAuthenticationFailed(string debugMessage)
        {
            services.View.connectionPopupMessage.AskConfirmation($"Custom Authentication Failed: {debugMessage}", () =>
            {
                ConnectPhoton();
            });
            Debug.LogWarning($"自定义验证失败：{debugMessage}");
        }
        public void OnLobbyStatisticsUpdate(List<TypedLobbyInfo> lobbyStatistics)
        {
        }
        public void OnLeftLobby()
        {
            if (autoRejoinLobby)
            {
                PhotonNetwork.JoinLobby();
            }
        }
        public void OnFriendListUpdate(List<FriendInfo> contactList)
        {
            if (string.IsNullOrEmpty(NetworkWrapper.NickName))
            {
                foreach (var player in contactList)
                {
                    if (player.UserId == CachePlayerName && player.IsOnline)
                    {
                        services.View.connectionPopupMessage.SetConfirmationText(GameTexts.Ok.ToUpper());
                        services.View.connectionPopupMessage.AskConfirmation(GameTexts.AnotherSessionOpen, () =>
                        {
                            connectionState = LobbyConnectionState.Disconnected;
                            Disconnect();
                            services.Loading.HideIn(0.2f, true);
                            services.View.ChangeWindow("player name");
                        });
                        return;
                    }
                }
                connectionState = LobbyConnectionState.Authenticating;
                NetworkWrapper.NickName = CachePlayerName;
                Disconnect();
            }
        }
        public void OnCreatedRoom()
        {
        }
        public void OnCreateRoomFailed(short returnCode, string message)
        {
        }
        public void OnJoinRoomFailed(short returnCode, string message)
        {
        }
        public void OnJoinRandomFailed(short returnCode, string message)
        {
            OnNoRoomsToJoin(returnCode, message);
        }
        public void OnLeftRoom()
        {
        }
    }
}
