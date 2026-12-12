using System;
using System.Collections.Generic;

namespace Resonance.Domain.Actors
{
    public sealed class AttributeSet
    {
        private readonly Dictionary<GameplayAttribute, float> baseValues =
            new Dictionary<GameplayAttribute, float>();
        private readonly List<ActiveEffect> activeEffects = new List<ActiveEffect>();

        public void SetBase(GameplayAttribute attribute, float value) => baseValues[attribute] = value;

        public float Get(GameplayAttribute attribute) =>
            Evaluate(attribute, baseValues.TryGetValue(attribute, out var value) ? value : 0);

        public float Evaluate(GameplayAttribute attribute, float baseValue)
        {
            float addition = 0;
            float multiplier = 1;
            float? overrideValue = null;
            foreach (var entry in activeEffects)
            {
                if (entry.Effect.Period > 0) continue;
                foreach (var modifier in entry.Effect.Modifiers)
                {
                    if (modifier.Attribute != attribute) continue;
                    switch (modifier.Operation)
                    {
                        case ModifierOperation.Add: addition += modifier.Value; break;
                        case ModifierOperation.Multiply: multiplier *= modifier.Value; break;
                        case ModifierOperation.Override: overrideValue = modifier.Value; break;
                    }
                }
            }
            return overrideValue ?? (baseValue + addition) * multiplier;
        }

        public bool HasTag(GameplayTag tag) =>
            tag != GameplayTag.None && activeEffects.Exists(entry => entry.Effect.Tag == tag);

        public void Remove(GameplayTag tag)
        {
            if (tag != GameplayTag.None)
                activeEffects.RemoveAll(entry => entry.Effect.Tag == tag);
        }

        public void Apply(GameplayEffect effect, double time)
        {
            Advance(time);
            if (effect.Duration == 0)
            {
                ApplyToBase(effect);
                return;
            }

            Remove(effect.Tag);
            if (effect.ExclusiveGroup != GameplayTagGroup.None)
                activeEffects.RemoveAll(entry => entry.Effect.ExclusiveGroup == effect.ExclusiveGroup);

            activeEffects.Add(new ActiveEffect(effect, time));
        }

        public void Advance(double time)
        {
            if (double.IsNaN(time) || double.IsInfinity(time))
                throw new ArgumentOutOfRangeException(nameof(time));
            for (int index = 0; index < activeEffects.Count;)
            {
                var entry = activeEffects[index];
                while (entry.NextTick <= time && entry.NextTick <= entry.EndTime)
                {
                    ApplyToBase(entry.Effect);
                    var next = entry.NextTick + entry.Effect.Period;
                    entry.NextTick = next > entry.NextTick ? next : double.PositiveInfinity;
                }

                if (time >= entry.EndTime)
                    activeEffects.RemoveAt(index);
                else
                    index++;
            }
        }

        private void ApplyToBase(GameplayEffect effect)
        {
            foreach (var modifier in effect.Modifiers)
            {
                baseValues.TryGetValue(modifier.Attribute, out var value);
                switch (modifier.Operation)
                {
                    case ModifierOperation.Add: value += modifier.Value; break;
                    case ModifierOperation.Multiply: value *= modifier.Value; break;
                    case ModifierOperation.Override: value = modifier.Value; break;
                }
                baseValues[modifier.Attribute] = value;
            }
        }

        private sealed class ActiveEffect
        {
            internal GameplayEffect Effect { get; }
            internal double EndTime { get; }
            internal double NextTick { get; set; }

            internal ActiveEffect(GameplayEffect effect, double time)
            {
                Effect = effect;
                EndTime = time + effect.Duration;
                NextTick = effect.Period > 0 ? time + effect.Period : double.PositiveInfinity;
            }
        }
    }
}
