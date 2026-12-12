using System;

namespace Resonance.Domain.Actors
{
    public enum GameplayAttribute
    {
        MovementSpeed,
        Gravity,
        JumpSpeed,
        DamageReceived,
        Shield,
        FireRate,
        PeriodicDamageTicks,
    }

    public enum GameplayTag
    {
        None,
        SpawnProtection,
        LowGravity,
        HighGravity,
        Burning,
        ClassPassive,
    }

    public enum GameplayTagGroup
    {
        None,
        Gravity,
        PlayerClass,
    }

    public enum ModifierOperation
    {
        Add,
        Multiply,
        Override,
    }

    public readonly struct AttributeModifier
    {
        public GameplayAttribute Attribute { get; }
        public ModifierOperation Operation { get; }
        public float Value { get; }

        public AttributeModifier(GameplayAttribute attribute, ModifierOperation operation, float value)
        {
            if (float.IsNaN(value) || float.IsInfinity(value))
                throw new ArgumentOutOfRangeException(nameof(value));
            Attribute = attribute;
            Operation = operation;
            Value = value;
        }
    }

    public sealed class GameplayEffect
    {
        public GameplayTag Tag { get; }
        public GameplayTagGroup ExclusiveGroup { get; }
        public double Duration { get; }
        public double Period { get; }
        internal AttributeModifier[] Modifiers { get; }

        public GameplayEffect(GameplayTag tag, double duration, double period,
            GameplayTagGroup exclusiveGroup, params AttributeModifier[] modifiers)
        {
            if (double.IsNaN(duration) || duration < 0)
                throw new ArgumentOutOfRangeException(nameof(duration));
            if (double.IsNaN(period) || double.IsInfinity(period) || period < 0 || period > duration)
                throw new ArgumentOutOfRangeException(nameof(period));

            Tag = tag;
            ExclusiveGroup = exclusiveGroup;
            Duration = duration;
            Period = period;
            Modifiers = (AttributeModifier[])modifiers.Clone();
        }
    }
}
