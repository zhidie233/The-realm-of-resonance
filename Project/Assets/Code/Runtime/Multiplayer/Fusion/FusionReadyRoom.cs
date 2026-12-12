using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Fusion;
using Fusion.Sockets;
using Resonance.Domain.Networking;
using Resonance.Foundation;
using UnityEngine;
using UnityEngine.SceneManagement;
using MatchMode = Resonance.Foundation.GameMode;

namespace Resonance.Multiplayer.Fusion
{
    internal sealed class FusionReadyRoom
    {
        private static readonly ReliableKey PlayerKey = ReliableKey.FromInts(1, 0, 0, 0);
        private static readonly ReliableKey RosterKey = ReliableKey.FromInts(2, 0, 0, 0);
        private readonly NetworkRunner runner;
        private readonly NetworkSessionOptions options;
        private readonly SortedDictionary<int, ReadyRoomPlayer> roster = new SortedDictionary<int, ReadyRoomPlayer>();
        private ReadyRoomPlayer? localSelection;

        [Serializable]
        private sealed class Roster
        {
            public ReadyRoomPlayer[] Players;
            public bool Starting;
        }

        internal ReadyRoomPlayer[] Players { get; private set; } = Array.Empty<ReadyRoomPlayer>();
        internal bool Starting { get; private set; }
        internal int LocalPlayerId => runner.LocalPlayer.PlayerId;
        internal bool IsHost => runner.IsServer;
        internal int SceneBuildIndex => Read(FusionRoomDirectory.SceneKey);
        internal MatchMode Mode => (MatchMode)Read(FusionRoomDirectory.ModeKey);
        internal int Duration => Read(FusionRoomDirectory.TimeKey);
        internal int Goal => Read(FusionRoomDirectory.GoalKey);
        internal bool WithBots => Read(FusionRoomDirectory.BotsKey) != 0;
        internal bool IsWaiting => Read(FusionRoomDirectory.WaitingKey) == 1;
        internal string RoomName => runner.SessionInfo.Name;
        internal int Capacity => runner.SessionInfo.MaxPlayers;
        internal bool LocalSpectator => LocalSelection is { Team: Team.None };
        internal bool LocalJoined => runner.CommittedPlayers.Contains(runner.LocalPlayer);
        internal ReadyRoomPlayer? LocalSelection
        {
            get
            {
                if (!localSelection.HasValue) return null;
                var selection = localSelection.Value;
                var entry = Players.FirstOrDefault(player => player.PlayerId == LocalPlayerId);
                if (selection.Team != Team.None && entry.Nickname != null) selection.Team = entry.Team;
                return selection;
            }
        }

        internal FusionReadyRoom(NetworkRunner runner, NetworkEvents events, NetworkSessionOptions options)
        {
            this.runner = runner;
            this.options = options;
            events.OnReliableData ??= new NetworkEvents.ReliableDataEvent();
            events.OnReliableData.AddListener((_, player, key, data) => Receive(player, key, data));
            events.PlayerLeft.AddListener((_, player) =>
            {
                if (IsHost && roster.Remove(player.PlayerId) && !Starting) Publish();
            });
        }

        internal void Join(string nickname)
        {
            if (localSelection.HasValue) return;
            Send(new ReadyRoomPlayer { Nickname = nickname, Team = Team.All });
        }

        internal void Rejoin(ReadyRoomPlayer selection) => Send(selection);

        internal void ToggleReady()
        {
            var local = Players.FirstOrDefault(player => player.PlayerId == LocalPlayerId);
            if (string.IsNullOrEmpty(local.Nickname) || Starting) return;
            local.IsReady = !local.IsReady;
            Send(local);
        }

        internal void JoinAsSpectator()
        {
            var local = Players.FirstOrDefault(player => player.PlayerId == LocalPlayerId);
            if (string.IsNullOrEmpty(local.Nickname) || Starting) return;
            local.Team = Team.None;
            Send(local);
        }

        internal bool Begin()
        {
            if (!IsHost || Starting || !options.MatchRules.HasValue ||
                runner.CommittedPlayers.Count() < options.MatchRules.Value.MinimumPlayers) return false;
            Starting = true;
            Publish();
            return true;
        }

        internal void LoadMap()
        {
            if (!IsHost || !Starting || !IsWaiting) return;
            runner.SessionInfo.UpdateCustomProperties(new Dictionary<string, SessionProperty>
            {
                [FusionRoomDirectory.WaitingKey] = 0
            });
            runner.LoadScene(SceneRef.FromIndex(options.SceneBuildIndex), LoadSceneMode.Additive);
        }

        internal Team? GetTeam(PlayerRef player) =>
            roster.TryGetValue(player.PlayerId, out var entry) ? entry.Team : (Team?)null;

        internal (string Name, int Team) GetChatIdentity(PlayerRef player) =>
            roster.TryGetValue(player.PlayerId, out var entry) ? (entry.Nickname, (int)entry.Team) : (null, 0);

        private int Read(string key) =>
            runner.SessionInfo.Properties != null && runner.SessionInfo.Properties.TryGetValue(key, out var value) &&
            value.IsInt ? (int)value : 0;

        private void Send(ReadyRoomPlayer entry)
        {
            localSelection = entry;
            if (IsHost)
                Apply(runner.LocalPlayer, entry);
            else
                runner.SendReliableDataToServer(PlayerKey, Encoding.UTF8.GetBytes(JsonUtility.ToJson(entry)));
        }

        private void Receive(PlayerRef player, ReliableKey key, byte[] data)
        {
            if (IsHost && key == PlayerKey && data.Length > 0 && data.Length <= 512)
                Apply(player, JsonUtility.FromJson<ReadyRoomPlayer>(Encoding.UTF8.GetString(data)));
            if (!IsHost && key == RosterKey)
            {
                var snapshot = JsonUtility.FromJson<Roster>(Encoding.UTF8.GetString(data));
                Players = snapshot.Players ?? Array.Empty<ReadyRoomPlayer>();
                Starting = snapshot.Starting;
            }
        }

        private void Apply(PlayerRef player, ReadyRoomPlayer request)
        {
            if (Starting || !runner.CommittedPlayers.Contains(player)) return;
            int id = player.PlayerId;
            if (!roster.TryGetValue(id, out var entry))
            {
                if (string.IsNullOrWhiteSpace(request.Nickname) || request.Nickname.Length > 32) return;
                entry = new ReadyRoomPlayer
                {
                    PlayerId = id, Nickname = request.Nickname, IsHost = player == runner.LocalPlayer,
                    IsReady = request.IsReady,
                    Team = request.Team == Team.None ? Team.None : ChooseTeam()
                };
            }
            else
            {
                entry.IsReady = request.IsReady;
                if (request.Team == Team.None) entry.Team = Team.None;
            }

            roster[id] = entry;
            Publish();
        }

        private Team ChooseTeam()
        {
            if (!options.MatchRules.GetValueOrDefault().UsesTeams) return Team.All;
            int first = roster.Values.Count(player => player.Team == Team.Team1);
            int second = roster.Values.Count(player => player.Team == Team.Team2);
            return first <= second ? Team.Team1 : Team.Team2;
        }

        private void Publish()
        {
            Players = roster.Values.ToArray();
            var data = Encoding.UTF8.GetBytes(JsonUtility.ToJson(new Roster { Players = Players, Starting = Starting }));
            foreach (var player in runner.CommittedPlayers)
                if (player != runner.LocalPlayer) runner.SendReliableDataToPlayer(player, RosterKey, data);
        }
    }
}
