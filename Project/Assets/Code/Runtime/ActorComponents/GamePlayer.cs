using System;
using Resonance.Domain.Networking;
using Resonance.Foundation;
using UnityEngine;

namespace Resonance.Core
{
    [Serializable]
    public class GamePlayer
    {
        public string Name;
        public Transform Actor;
        public bool isRealPlayer = true;
        public bool isAlive = true;
        public Team Team = Team.None;
        public Transform AimPosition;
        public NetworkEntityId EntityId;
    }
}
