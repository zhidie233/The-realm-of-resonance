using NUnit.Framework;
using Resonance.Domain.Combat;

namespace Resonance.Tests.EditMode
{
    public class DamageResolutionTests
    {
        [TestCase(20, 100, 1.5f, 10, 20, 10)]
        [TestCase(20, 100, 0.5f, 15, 0, 10)]
        [TestCase(250, 75, 1f, 10, 75, 10)]
        [TestCase(-20, 100, 1f, 10, 0, 0)]
        [TestCase(20, 100, 0f, 10, 0, 0)]
        public void ShieldAbsorbsModifiedDamageBeforeHealth(int damage, int health, float multiplier, int shield,
            int healthDamage, int shieldDamage)
        {
            var result = DamageResolution.Apply(damage, health, multiplier, shield);

            Assert.That(result.HealthDamage, Is.EqualTo(healthDamage));
            Assert.That(result.ShieldDamage, Is.EqualTo(shieldDamage));
        }
    }
}
