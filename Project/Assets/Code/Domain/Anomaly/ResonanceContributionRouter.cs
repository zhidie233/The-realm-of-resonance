namespace Resonance.Domain.Anomaly
{
    public enum ResonanceTrigger
    {
        None = 0,
        Teammate = 1,
        Enemy = 2,
        Amplifier = 3,
        Suppressor = 4,
        Meteorite = 5,
        FlagPickUp = 6,
        FlagCapture = 7,
        FlagRecover = 8,
    }

    public readonly struct ResonanceContribution
    {
        public ResonanceTrigger Trigger { get; }
        public float Multiplier { get; }
        public bool IsValid => Trigger != ResonanceTrigger.None;

        public ResonanceContribution(ResonanceTrigger trigger, float multiplier)
        {
            Trigger = trigger;
            Multiplier = multiplier;
        }
    }

    public static class ResonanceContributionRouter
    {
        public static ResonanceContribution RouteCombatDamage(
            int attackerTeamId, int victimTeamId, float damage, bool isFreeForAll)
        {
            if (damage <= 0f) return default;
            bool isHostile = isFreeForAll || attackerTeamId != victimTeamId;
            return new ResonanceContribution(
                isHostile ? ResonanceTrigger.Enemy : ResonanceTrigger.Teammate, damage);
        }
    }
}
