using UnityEngine;
using Resonance.Foundation;
namespace Resonance.Core
{

    public class DamageInfo
    {
        public int Damage = 10;

        public string From;

        public DamageCause Cause = DamageCause.Player;

        public Vector3 Direction { get; set; } = Vector3.zero;

        public bool isHeadShot { get; set; } = false;

        public int WeaponID { get; set; } = 0;

        public GamePlayer GameActor { get; set; }

        public int ActorViewID { get; set; }
    }
}
