using System;
using Fusion;
using Resonance.Domain.Match;
using Resonance.Domain.Networking;
using UnityEngine;

namespace Resonance.Multiplayer.Fusion
{
    internal sealed class RunnerMatchRules : MonoBehaviour
    {
        internal MatchSessionRules? Rules { get; set; }
        internal NetworkSessionOptions Options { get; set; }
        internal IMatchRuntime Runtime { get; set; }
        internal ReadyRoom ReadyRoom { get; set; }
        internal RoomChat Chat { get; set; }
        internal string ConnectionId { get; set; }
        internal Action<NetworkRunner> ResumeMatch { get; set; }

        internal string PlayerConnectionId(NetworkRunner runner, PlayerRef player) => player == runner.LocalPlayer
            ? ConnectionId : new Guid(runner.GetPlayerConnectionToken(player).AsSpan(0, 16)).ToString("N");
    }
}
