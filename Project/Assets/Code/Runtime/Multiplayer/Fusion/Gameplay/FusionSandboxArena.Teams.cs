using System.Collections.Generic;
using System.Linq;
using Fusion;
using Fusion.Sockets;
using Resonance.Domain.Match;
using Resonance.Foundation;
using MatchMode = Resonance.Foundation.GameMode;

namespace Resonance.Multiplayer.Fusion
{
    public sealed partial class FusionSandboxArena
    {
        [Networked] private NetworkBool AutoAssignTeams { get; set; }
        [Networked] private NetworkBool ManualEntry { get; set; }
        private readonly Dictionary<PlayerRef, int> queuedTeams = new Dictionary<PlayerRef, int>();
        private bool? localSpectator;

        public bool LocalIsSpectator => !TryGetLocalCombatState(out _) &&
            (localSpectator ?? readyRoom?.LocalSpectator == true);
        public bool LocalNeedsTeam => !TryGetLocalCombatState(out _) &&
            !LocalIsSpectator && (ManualEntry || localSpectator == false);
        public bool LocalCanSwitchTeam => TryGetLocalCombatState(out var actor) && CanSwitchTeam(actor);

        public void SetLocalSpectator(bool active) => localSpectator = active;

        private static readonly ReliableKey TeamRequest = ReliableKey.FromInts(5, 0, 0, 0);

        public void RequestTeam(int team)
        {
            if (HasStateAuthority) JoinTeam(Runner.LocalPlayer, team);
            else Runner.SendReliableDataToServer(TeamRequest, new[] { (byte)team });
        }

        private bool CanSwitchTeam(FusionSandboxActor actor) =>
            CanFight && !AutoAssignTeams && Mode != MatchMode.FreeMatch &&
            matchRuntime.AllowTeamSwitch && actor.TeamChanges <= matchRuntime.TeamSwitchLimit;

        private void JoinTeam(PlayerRef player, int team)
        {
            if (!UsesMap || IsMatchFinished || !Runner.CommittedPlayers.Contains(player) ||
                queuedTeams.ContainsKey(player)) return;
            if (rules.UsesTeams ? team != (int)Team.Team1 && team != (int)Team.Team2 : team != (int)Team.All)
                return;
            if (!rules.UsesTeams) team = 0;

            if (TryGetActor(player, out var actor))
            {
                if (team == actor.Team || !CanSwitchTeam(actor)) return;
            }
            else if (readyRoom?.GetTeam(player) == Team.None)
            {
                if (matchRuntime.OnLeaveSpectatorMode != LeaveSpectatorModeAction.AllowSelectTeam) return;
            }
            else if (!ManualEntry)
            {
                return;
            }

            if (CanFight && matchRuntime.WaitForNextRound(Mode))
                queuedTeams.Add(player, team);
            else
                ApplyTeam(player, team);
        }

        private void ApplyTeam(PlayerRef player, int team)
        {
            if (TryGetActor(player, out var actor))
            {
                DropCarriedFlag(player);
                actor.SwitchTeam(team);
                PublishNotice(MatchNotice.Join, actor);
            }
            else
            {
                var pose = GetSpawnPose(player, false, team);
                var nickname = readyRoom?.GetChatIdentity(player).Name;
                var instance = SpawnActor(player, pose, false, team, nickname);
                Runner.SetPlayerObject(player, instance);
                PublishNotice(MatchNotice.Join, instance.GetComponent<FusionSandboxActor>());
            }
        }
    }
}
