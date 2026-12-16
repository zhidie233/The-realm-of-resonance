using UnityEngine;
using Resonance.Core;

namespace Resonance.Combat
{
    public class FirearmInventory : MonoBehaviour
    {
        [Header("玩家职业")]
        public PlayerClassPreset m_VanguardClass;
        public PlayerClassPreset m_ArtificerClass;
        public PlayerClassPreset m_PathfinderClass;
        public PlayerClassPreset m_GuardianClass;
    }
}
