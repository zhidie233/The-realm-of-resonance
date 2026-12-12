using System;
using Fusion;
using Resonance.Domain.Match;
using Resonance.Domain.Networking;
using UnityEngine;

namespace Resonance.Multiplayer.Fusion
{
    internal sealed class FusionRunnerMatchRules : MonoBehaviour
    {
        internal MatchSessionRules? Rules { get; set; }
        internal NetworkSessionOptions Options { get; set; }
        internal IFusionMatchRuntime Runtime { get; set; }
        internal FusionReadyRoom ReadyRoom { get; set; }
        internal FusionRoomChat Chat { get; set; }
        internal string ConnectionId { get; set; }
        internal Action<NetworkRunner> ResumeMatch { get; set; }

        internal string PlayerConnectionId(NetworkRunner runner, PlayerRef player) => player == runner.LocalPlayer
            ? ConnectionId : new Guid(runner.GetPlayerConnectionToken(player).AsSpan(0, 16)).ToString("N");
    }
}
