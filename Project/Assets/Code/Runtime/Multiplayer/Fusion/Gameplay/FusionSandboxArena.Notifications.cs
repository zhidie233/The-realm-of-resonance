using System;
using System.Text;
using Fusion;
using Fusion.Sockets;
using UnityEngine;

namespace Resonance.Multiplayer.Fusion
{
    public enum MatchNotice
    {
        Kill,
        Join,
        FlagPickup,
        FlagCapture,
        Fall,
        Suicide
    }

    public sealed partial class FusionSandboxArena
    {
        private static readonly ReliableKey NoticeKey = ReliableKey.FromInts(6, 0, 0, 0);

        [Serializable]
        private sealed class Notice
        {
            public MatchNotice Kind;
            public string Player;
            public string Victim;
            public int Team;
            public int Detail;
            public bool Headshot;
        }

        public event Action<MatchNotice, string, string, int, int, bool> NoticeReceived;

        internal void PublishKill(FusionSandboxActor attacker, FusionSandboxActor victim)
        {
            Broadcast(new Notice
            {
                Kind = MatchNotice.Kill, Player = attacker.DisplayName, Victim = victim.DisplayName,
                Team = attacker.Team, Detail = victim.DeathWeaponId, Headshot = victim.DeathWasHeadshot
            });
        }

        internal void PublishNotice(MatchNotice notice, FusionSandboxActor actor, int detail = 0)
        {
            Broadcast(new Notice { Kind = notice, Player = actor.DisplayName, Team = actor.Team, Detail = detail });
        }

        private void Broadcast(Notice notice)
        {
            var bytes = Encoding.UTF8.GetBytes(JsonUtility.ToJson(notice));
            foreach (var player in Runner.CommittedPlayers)
            {
                if (player == Runner.LocalPlayer) Deliver(notice);
                else Runner.SendReliableDataToPlayer(player, NoticeKey, bytes);
            }
        }

        private void ReceiveMatchData(NetworkRunner runner, PlayerRef player, ReliableKey key, byte[] bytes)
        {
            if (HasStateAuthority && key == TeamRequest && bytes.Length == 1)
                JoinTeam(player, bytes[0]);
            else if (!HasStateAuthority && key == NoticeKey)
                Deliver(JsonUtility.FromJson<Notice>(Encoding.UTF8.GetString(bytes)));
        }

        private void Deliver(Notice notice) =>
            NoticeReceived?.Invoke(notice.Kind, notice.Player, notice.Victim, notice.Team, notice.Detail, notice.Headshot);
    }
}
