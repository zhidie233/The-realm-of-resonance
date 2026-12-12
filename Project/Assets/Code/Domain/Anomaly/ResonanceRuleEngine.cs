using System.Collections.Generic;

namespace Resonance.Domain.Anomaly
{
    public readonly struct ResonanceRule
    {
        public ResonanceTrigger Trigger { get; }
        public float Magnification { get; }
        public bool AuthorityOnly { get; }

        public ResonanceRule(ResonanceTrigger trigger, float magnification, bool authorityOnly)
        {
            Trigger = trigger;
            Magnification = magnification;
            AuthorityOnly = authorityOnly;
        }
    }

    public sealed class ResonanceRuleEngine
    {
        private readonly Dictionary<ResonanceTrigger, ResonanceRule> rules =
            new Dictionary<ResonanceTrigger, ResonanceRule>();

        public float CurrentValue { get; private set; }
        public bool IsEnabled { get; set; } = true;

        public void LoadRules(IEnumerable<ResonanceRule> entries)
        {
            rules.Clear();
            if (entries == null) return;

            foreach (var entry in entries)
            {
                if (entry.Trigger != ResonanceTrigger.None && !rules.ContainsKey(entry.Trigger))
                    rules.Add(entry.Trigger, entry);
            }
        }

        public bool TryGetRule(ResonanceTrigger trigger, out ResonanceRule rule) =>
            rules.TryGetValue(trigger, out rule);

        public bool TryApplyChange(ResonanceTrigger trigger, float multiplier, out float newValue)
        {
            if (IsEnabled && TryGetRule(trigger, out var rule))
            {
                CurrentValue += rule.Magnification * multiplier;
                newValue = CurrentValue;
                return true;
            }

            newValue = CurrentValue;
            return false;
        }

        public void SetValue(float value) => CurrentValue = value;
        public void Reset(float baseline = 0f) => CurrentValue = baseline;
    }
}
