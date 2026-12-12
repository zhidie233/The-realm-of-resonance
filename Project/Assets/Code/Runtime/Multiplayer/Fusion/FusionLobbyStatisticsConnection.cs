using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Resonance.Domain.Networking;
using MatchMode = Resonance.Foundation.GameMode;
using Fusion.Matchmaking;
using Photon.Client;
using Photon.Realtime;
using UnityEngine;

namespace Resonance.Multiplayer.Fusion
{
    internal sealed class FusionLobbyStatisticsConnection : IDisposable, ILobbyCallbacks
    {
        private static readonly TypedLobby MatchLobby = new TypedLobby("ClientServer", LobbyType.Default);
        private const float RetryDelay = 5f;
        private const float ConnectTimeout = 20f;
        private readonly RealtimeClient client;
        private readonly global::Fusion.Photon.Realtime.FusionAppSettings settings;
        private readonly Dictionary<string, NetworkRoomSummary> rooms = new Dictionary<string, NetworkRoomSummary>(StringComparer.Ordinal);
        internal IReadOnlyList<NetworkRoomSummary> Rooms { get; private set; }
        private bool hasStatistics;
        private bool attempted;
        private float nextAttempt;
        private float deadline;

        internal FusionLobbyStatisticsConnection(string nickname)
        {
            settings = FusionPhotonSettings.Create(null);
            settings.AppIdRealtime = null;
            settings.AppIdQuantum = null;
            settings.EnableLobbyStatistics = true;
            client = new RealtimeClient(settings.Protocol);
            if (nickname != null) client.AuthValues = new AuthenticationValues(nickname);
            client.SetupForFusion(settings);
            client.EventReceived += OnEvent;
            client.AddCallbackTarget(this);
        }

        internal string Region => client.Server == ServerConnection.MasterServer && client.IsConnectedAndReady
            ? client.CurrentRegion
            : null;

        internal static async Task<bool> IsNicknameOnlineAsync(string nickname, CancellationToken cancellationToken)
        {
            var settings = FusionPhotonSettings.Create(null);
            settings.AppIdRealtime = null;
            settings.AppIdQuantum = null;
            var lookup = new RealtimeClient(settings.Protocol);
            lookup.SetupForFusion(settings);
            var config = AsyncConfig.CreateUnityAsyncConfig();
            config.CancellationToken = cancellationToken;
            var reply = new TaskCompletionSource<bool>();
            using var cancellation = cancellationToken.Register(() => reply.TrySetCanceled());
            using var callback = lookup.CallbackMessage.ListenManual<OnFriendListUpdateMsg>(
                message => reply.TrySetResult(message.friendList.Any(friend => friend.UserId == nickname && friend.IsOnline)));
            try
            {
                await lookup.ConnectUsingSettingsAsync(settings, config);
                if (!lookup.OpFindFriends(new[] { nickname }))
                    throw new InvalidOperationException("无法查询昵称的在线状态。");
                while (!reply.Task.IsCompleted && lookup.IsConnected)
                {
                    lookup.Service();
                    await Task.Yield();
                }
                if (!reply.Task.IsCompleted)
                    throw new InvalidOperationException("查询昵称时已断开连接。");
                return await reply.Task;
            }
            finally
            {
                lookup.Disconnect();
                lookup.Handler?.RemoveInstance();
            }
        }

        internal (int? Rooms, int? InRooms, int? OnMaster, int? Ping, bool Retrying) Read(float now)
        {
            client.Service();
            if (client.State == ClientState.PeerCreated || client.State == ClientState.Disconnected)
            {
                hasStatistics = false;
                ClearRooms();
                if (!attempted || now >= nextAttempt)
                {
                    if (attempted && client.DisconnectedCause != DisconnectCause.None)
                        Debug.LogWarning($"大厅统计连接已断开，正在重连（{client.DisconnectedCause}）。");

                    attempted = true;
                    nextAttempt = now + RetryDelay;
                    deadline = now + ConnectTimeout;
                    if (!client.ConnectUsingSettings(settings))
                        Debug.LogWarning("大厅统计未能发起 Photon 连接。");
                }
                return (null, null, null, null, client.State == ClientState.Disconnected ||
                    client.State == ClientState.PeerCreated);
            }

            if (client.State == ClientState.ConnectedToMasterServer)
            {
                if (!client.OpJoinLobby(MatchLobby)) client.Disconnect();
            }

            if (client.State != ClientState.JoinedLobby)
            {
                if (now >= deadline && client.State != ClientState.Disconnecting)
                {
                    nextAttempt = now + RetryDelay;
                    Debug.LogWarning("大厅统计连接超时。");
                    client.Disconnect();
                }
                return default;
            }

            return (hasStatistics ? client.RoomsCount : (int?)null,
                hasStatistics ? client.PlayersInRoomsCount : (int?)null,
                hasStatistics ? client.PlayersOnMasterCount : (int?)null,
                client.RealtimePeer.RoundTripTime, false);
        }

        private void OnEvent(EventData data)
        {
            if (data.Code == EventCode.AppStats) hasStatistics = true;
        }


        public void OnRoomListUpdate(List<RoomInfo> changes)
        {
            foreach (var room in changes)
            {
                if (room.RemovedFromList || !room.IsVisible)
                {
                    rooms.Remove(room.Name);
                    continue;
                }

                int? Read(string key) => room.CustomProperties.ContainsKey(key) &&
                    room.CustomProperties[key] is int value ? value : null;
                var modeId = Read(FusionRoomDirectory.ModeKey);
                MatchMode? mode = modeId.HasValue && Enum.IsDefined(typeof(MatchMode), modeId.Value)
                    ? (MatchMode)modeId.Value : null;
                rooms[room.Name] = new NetworkRoomSummary(room.Name, room.PlayerCount, room.MaxPlayers,
                    client.CurrentRegion, Read(FusionRoomDirectory.SceneKey) ?? -1, mode,
                    Read(FusionRoomDirectory.GoalKey), room.IsOpen, Read(FusionRoomDirectory.PasswordKey) == 1,
                    Read(FusionRoomDirectory.MaximumPingKey));
            }

            Rooms = rooms.Values.OrderByDescending(room => room.CanJoin)
                .ThenByDescending(room => room.Players).ThenBy(room => room.Name, StringComparer.Ordinal).ToArray();
        }

        public void OnJoinedLobby() => ClearRooms();
        public void OnLeftLobby() => ClearRooms();
        public void OnLobbyStatisticsUpdate(List<TypedLobbyInfo> lobbyStatistics) { }

        private void ClearRooms()
        {
            rooms.Clear();
            Rooms = null;
        }

        public void Dispose()
        {
            client.EventReceived -= OnEvent;
            client.RemoveCallbackTarget(this);
            client.Disconnect();
            client.Handler?.RemoveInstance();
        }
    }
}
