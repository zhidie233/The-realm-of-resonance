using NUnit.Framework;
using Resonance.Domain.Anomaly;

namespace Resonance.Tests.EditMode
{
    public sealed class ResonanceRuleEngineTests
    {
        private ResonanceRuleEngine engine;

        [SetUp]
        public void SetUp()
        {
            engine = new ResonanceRuleEngine();
            engine.LoadRules(new[]
            {
                new ResonanceRule(ResonanceTrigger.Enemy, 0.5f, false),
                new ResonanceRule(ResonanceTrigger.Teammate, -1, false),
                new ResonanceRule(ResonanceTrigger.FlagCapture, 20, true),
                new ResonanceRule(ResonanceTrigger.Enemy, 99, false),
                default(ResonanceRule),
            });
        }

        [Test]
        public void FirstRuleWinsAndAuthorityIsAuthoredPerRule()
        {
            Assert.That(engine.TryGetRule(ResonanceTrigger.Enemy, out var enemy), Is.True);
            Assert.That(enemy.Magnification, Is.EqualTo(0.5f));
            Assert.That(enemy.AuthorityOnly, Is.False);
            Assert.That(engine.TryGetRule(ResonanceTrigger.FlagCapture, out var capture), Is.True);
            Assert.That(capture.AuthorityOnly, Is.True);
            Assert.That(engine.TryGetRule(ResonanceTrigger.None, out _), Is.False);
        }

        [Test]
        public void ContributionsUseTheirAuthoredMagnification()
        {
            Assert.That(engine.TryApplyChange(ResonanceTrigger.Enemy, 40, out float enemyValue), Is.True);
            Assert.That(enemyValue, Is.EqualTo(20f));
            Assert.That(engine.TryApplyChange(ResonanceTrigger.Teammate, 5, out float teammateValue), Is.True);
            Assert.That(teammateValue, Is.EqualTo(15f));
            Assert.That(engine.TryApplyChange(ResonanceTrigger.Meteorite, 100, out float unchanged), Is.False);
            Assert.That(unchanged, Is.EqualTo(15f));
        }

        [Test]
        public void ResetUsesTheNewRoundBaselineAndPreservesRuleWeights()
        {
            engine.SetValue(100);
            engine.Reset(10);
            Assert.That(engine.CurrentValue, Is.EqualTo(10));
            Assert.That(engine.TryApplyChange(ResonanceTrigger.Enemy, 20, out var value), Is.True);
            Assert.That(value, Is.EqualTo(20));
            engine.Reset();
            Assert.That(engine.CurrentValue, Is.Zero);
        }

        [Test]
        public void DisabledRulesKeepTheCurrentValue()
        {
            engine.SetValue(12);
            engine.IsEnabled = false;
            Assert.That(engine.TryApplyChange(ResonanceTrigger.Enemy, 20, out float value), Is.False);
            Assert.That(value, Is.EqualTo(12f));
        }
    }
}
