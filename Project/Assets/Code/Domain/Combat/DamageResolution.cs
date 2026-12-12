using System;

namespace Resonance.Domain.Combat
{
    public readonly struct DamageResolution
    {
        public int HealthDamage { get; }
        public int ShieldDamage { get; }

        private DamageResolution(int healthDamage, int shieldDamage)
        {
            HealthDamage = healthDamage;
            ShieldDamage = shieldDamage;
        }

        public static DamageResolution Apply(int damage, int currentHealth, float damageMultiplier, int availableShield)
        {
            if (currentHealth <= 0 || damage <= 0 || !(damageMultiplier > 0)) return default;

            double adjusted = Math.Min(int.MaxValue, (double)damage * damageMultiplier);
            int impact = (int)Math.Round(adjusted, MidpointRounding.ToEven);
            int absorbed = Math.Min(Math.Max(0, availableShield), impact);
            return new DamageResolution(Math.Min(currentHealth, impact - absorbed), absorbed);
        }
    }
}
