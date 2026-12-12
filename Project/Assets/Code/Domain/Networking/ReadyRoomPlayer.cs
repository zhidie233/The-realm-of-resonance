using System;
using Resonance.Foundation;

namespace Resonance.Domain.Networking
{
    [Serializable]
    public struct ReadyRoomPlayer
    {
        public int PlayerId;
        public string Nickname;
        public Team Team;
        public bool IsHost;
        public bool IsReady;
    }
}
