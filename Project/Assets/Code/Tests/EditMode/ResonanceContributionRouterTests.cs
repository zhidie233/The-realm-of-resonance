using NUnit.Framework;
using Resonance.Domain.Anomaly;

namespace Resonance.Tests.EditMode
{
    public sealed class ResonanceContributionRouterTests
    {
        [TestCase(1, 2, false, ResonanceTrigger.Enemy)]
        [TestCase(1, 1, false, ResonanceTrigger.Teammate)]
        [TestCase(1, 1, true, ResonanceTrigger.Enemy)]
        public void CombatDamageSelectsTheRelationshipTrigger(
            int attacker, int victim, bool freeForAll, ResonanceTrigger trigger)
        {
            var result = ResonanceContributionRouter.RouteCombatDamage(attacker, victim, 25f, freeForAll);
            Assert.That(result.Trigger, Is.EqualTo(trigger));
            Assert.That(result.Multiplier, Is.EqualTo(25f));
        }

        [Test]
        public void ZeroDamageDoesNotContribute()
        {
            Assert.That(ResonanceContributionRouter.RouteCombatDamage(1, 2, 0, false).IsValid, Is.False);
        }
    }
}
