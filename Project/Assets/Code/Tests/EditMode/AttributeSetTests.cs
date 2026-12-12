using System;
using NUnit.Framework;
using Resonance.Domain.Actors;

namespace Resonance.Tests.EditMode
{
    public class AttributeSetTests
    {
        [Test]
        public void TimedSpawnShieldExpiresWithoutChangingBaseDamage()
        {
            var attributes = new AttributeSet();
            attributes.SetBase(GameplayAttribute.DamageReceived, 1);
            attributes.Apply(new GameplayEffect(GameplayTag.SpawnProtection, 3, 0,
                GameplayTagGroup.None,
                new AttributeModifier(GameplayAttribute.DamageReceived, ModifierOperation.Multiply, 0)), 10);

            attributes.Advance(12.99);
            Assert.That(attributes.HasTag(GameplayTag.SpawnProtection), Is.True);
            Assert.That(attributes.Get(GameplayAttribute.DamageReceived), Is.Zero);

            attributes.Advance(13);
            Assert.That(attributes.HasTag(GameplayTag.SpawnProtection), Is.False);
            Assert.That(attributes.Get(GameplayAttribute.DamageReceived), Is.EqualTo(1));
        }

        [Test]
        public void GravityEffectsReplaceEachOtherAndCanBeRemoved()
        {
            var attributes = new AttributeSet();
            attributes.SetBase(GameplayAttribute.JumpSpeed, 8);
            attributes.Apply(new GameplayEffect(GameplayTag.LowGravity, double.PositiveInfinity, 0,
                GameplayTagGroup.Gravity,
                new AttributeModifier(GameplayAttribute.JumpSpeed, ModifierOperation.Override, 12)), 0);
            Assert.That(attributes.Get(GameplayAttribute.JumpSpeed), Is.EqualTo(12));

            attributes.Apply(new GameplayEffect(GameplayTag.HighGravity, double.PositiveInfinity, 0,
                GameplayTagGroup.Gravity,
                new AttributeModifier(GameplayAttribute.JumpSpeed, ModifierOperation.Multiply, 0.5f)), 1);
            Assert.That(attributes.Get(GameplayAttribute.JumpSpeed), Is.EqualTo(4));
            Assert.That(attributes.HasTag(GameplayTag.LowGravity), Is.False);

            attributes.Remove(GameplayTag.HighGravity);
            Assert.That(attributes.Get(GameplayAttribute.JumpSpeed), Is.EqualTo(8));
        }

        [Test]
        public void TimedAdditionStacksWithInstantChangesToTheBase()
        {
            var attributes = new AttributeSet();
            attributes.SetBase(GameplayAttribute.JumpSpeed, 8);
            attributes.Apply(new GameplayEffect(GameplayTag.ClassPassive, 5, 0, GameplayTagGroup.None,
                new AttributeModifier(GameplayAttribute.JumpSpeed, ModifierOperation.Add, 2)), 0);
            attributes.Apply(new GameplayEffect(GameplayTag.None, 0, 0, GameplayTagGroup.None,
                new AttributeModifier(GameplayAttribute.JumpSpeed, ModifierOperation.Multiply, 2),
                new AttributeModifier(GameplayAttribute.Shield, ModifierOperation.Override, 9)), 1);

            Assert.That(attributes.Get(GameplayAttribute.JumpSpeed), Is.EqualTo(18));
            Assert.That(attributes.Get(GameplayAttribute.Shield), Is.EqualTo(9));
            attributes.Advance(5);
            Assert.That(attributes.Get(GameplayAttribute.JumpSpeed), Is.EqualTo(16));
        }

        [TestCase(double.NaN, 0, "duration")]
        [TestCase(-1, 0, "duration")]
        [TestCase(3, double.NaN, "period")]
        [TestCase(3, double.PositiveInfinity, "period")]
        [TestCase(3, -1, "period")]
        [TestCase(3, 4, "period")]
        public void InvalidEffectTimingIdentifiesTheRejectedArgument(double duration, double period, string argument)
        {
            Assert.That(Assert.Throws<ArgumentOutOfRangeException>(() =>
                new GameplayEffect(GameplayTag.None, duration, period, GameplayTagGroup.None))
                .ParamName, Is.EqualTo(argument));
        }

        [TestCase(float.NaN)]
        [TestCase(float.PositiveInfinity)]
        public void InvalidModifiersRejectNonFiniteValues(float value)
        {
            Assert.That(Assert.Throws<ArgumentOutOfRangeException>(() =>
                new AttributeModifier(GameplayAttribute.Shield, ModifierOperation.Add, value))
                .ParamName, Is.EqualTo("value"));
        }

        [TestCase(double.NaN)]
        [TestCase(double.PositiveInfinity)]
        public void AdvanceRejectsNonFiniteSimulationTime(double time)
        {
            var attributes = new AttributeSet();
            Assert.That(Assert.Throws<ArgumentOutOfRangeException>(() => attributes.Advance(time))
                .ParamName, Is.EqualTo("time"));
        }

        [Test]
        public void UntaggedEffectsRemainActiveUntilTheyExpire()
        {
            var attributes = new AttributeSet();
            attributes.Apply(new GameplayEffect(GameplayTag.None, 2, 0, GameplayTagGroup.None,
                new AttributeModifier(GameplayAttribute.Shield, ModifierOperation.Add, 5)), 0);

            attributes.Remove(GameplayTag.None);
            Assert.That(attributes.HasTag(GameplayTag.None), Is.False);
            Assert.That(attributes.Get(GameplayAttribute.Shield), Is.EqualTo(5));

            attributes.Advance(2);
            Assert.That(attributes.Get(GameplayAttribute.Shield), Is.Zero);
        }

        [Test]
        public void PeriodicEffectCannotRunRepeatedlyWhenTheClockLosesTickPrecision()
        {
            const double start = 9007199254740992d;
            var attributes = new AttributeSet();
            attributes.Apply(new GameplayEffect(GameplayTag.Burning, 4, 1, GameplayTagGroup.None,
                new AttributeModifier(GameplayAttribute.Shield, ModifierOperation.Add, 1)), start);

            attributes.Advance(start);
            attributes.Advance(start + 4);
            Assert.That(attributes.Get(GameplayAttribute.Shield), Is.EqualTo(1));
            Assert.That(attributes.HasTag(GameplayTag.Burning), Is.False);
        }

        [Test]
        public void InstantAndPeriodicEffectsUpdateTheBaseAtTheirScheduledTimes()
        {
            var attributes = new AttributeSet();
            attributes.Apply(new GameplayEffect(GameplayTag.None, 0, 0, GameplayTagGroup.None,
                new AttributeModifier(GameplayAttribute.Shield, ModifierOperation.Add, 50)), 0);
            attributes.Apply(new GameplayEffect(GameplayTag.Burning, 3, 1, GameplayTagGroup.None,
                new AttributeModifier(GameplayAttribute.Shield, ModifierOperation.Add, -5)), 10);

            attributes.Advance(10.99);
            Assert.That(attributes.Get(GameplayAttribute.Shield), Is.EqualTo(50));
            attributes.Advance(12.25);
            Assert.That(attributes.Get(GameplayAttribute.Shield), Is.EqualTo(40));
            attributes.Advance(20);
            Assert.That(attributes.Get(GameplayAttribute.Shield), Is.EqualTo(35));
            Assert.That(attributes.HasTag(GameplayTag.Burning), Is.False);
        }
    }
}
