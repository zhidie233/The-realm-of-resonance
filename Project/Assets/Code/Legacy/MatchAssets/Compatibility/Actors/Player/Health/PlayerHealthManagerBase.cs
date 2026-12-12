using UnityEngine;
using Resonance.Core;
namespace Resonance.Actors
{
    public abstract class PlayerHealthManagerBase : NetworkActorBehaviour
    {

        private bool damageEnable = true;
        public bool DamageEnabled
        {
            get => damageEnable;
            set => damageEnable = value;
        }
        public abstract void DoDamage(DamageInfo damageData);

        public abstract void DoFallDamage(int damage);
        public abstract bool Suicide();
        public abstract int GetHealth();

        public abstract int GetMaxHealth();
        public abstract void SetHealth(int amount, bool replace = false);

        public abstract void DoRepeatHitDamage(RepeatHitDamage info);

        public abstract void CancelRepeatHit();

        public abstract void DestroyEntity();

        public abstract bool IsDead();

        public class RepeatHitDamage
        {
            public int Damage;
            public float Rate;
            public DamageInfo DamageInfo;
        }
    }
}
