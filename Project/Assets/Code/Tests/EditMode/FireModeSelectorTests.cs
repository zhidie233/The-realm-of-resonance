using NUnit.Framework;
using Resonance.Domain.Combat;

namespace Resonance.Tests.EditMode
{
    [TestFixture]
    public sealed class FireModeSelectorTests
    {
        [Test]
        public void ResolveInitialMode_FallsBackWhenPreferredDisabled()
        {
            Assert.AreEqual(FireModeOption.Burst, FireModeSelector.ResolveInitialMode(FireModeOption.Auto, false, true, true));
            Assert.AreEqual(FireModeOption.Single, FireModeSelector.ResolveInitialMode(FireModeOption.Auto, false, false, true));
            Assert.AreEqual(FireModeOption.Burst, FireModeSelector.ResolveInitialMode(FireModeOption.Burst, false, false, false));
            Assert.AreEqual(FireModeOption.Burst, FireModeSelector.ResolveInitialMode(FireModeOption.Single, true, true, false));
        }

        [TestCase(FireModeOption.Auto, true, true, true, FireModeOption.Auto)]
        [TestCase(FireModeOption.Auto, false, false, false, FireModeOption.Auto)]
        [TestCase(FireModeOption.Single, true, true, true, FireModeOption.Single)]
        [TestCase(FireModeOption.Single, true, false, false, FireModeOption.Auto)]
        [TestCase(FireModeOption.Single, false, false, false, FireModeOption.Single)]
        [TestCase(FireModeOption.Burst, true, true, true, FireModeOption.Burst)]
        [TestCase(FireModeOption.Burst, true, false, true, FireModeOption.Auto)]
        [TestCase(FireModeOption.Burst, false, false, true, FireModeOption.Single)]
        [TestCase((FireModeOption)99, true, true, true, (FireModeOption)99)]
        public void InitialModeHonorsAvailabilityBeforeFallingBack(
            FireModeOption preferred, bool auto, bool burst, bool single, FireModeOption expected)
        {
            Assert.That(FireModeSelector.ResolveInitialMode(preferred, auto, burst, single), Is.EqualTo(expected));
        }

        [TestCase(FireModeOption.Burst, true, true, false, FireModeOption.Auto)]
        [TestCase(FireModeOption.Burst, false, true, false, FireModeOption.Burst)]
        [TestCase(FireModeOption.Single, false, true, true, FireModeOption.Burst)]
        [TestCase(FireModeOption.Single, false, false, true, FireModeOption.Single)]
        [TestCase((FireModeOption)99, true, true, true, (FireModeOption)99)]
        public void CyclingSkipsUnavailableAlternatives(
            FireModeOption current, bool auto, bool burst, bool single, FireModeOption expected)
        {
            Assert.That(FireModeSelector.CycleNextMode(current, auto, burst, single), Is.EqualTo(expected));
        }

        [Test]
        public void CycleNextMode_SkipsDisabledModesAndKeepsCurrentIfAlone()
        {
            Assert.AreEqual(FireModeOption.Burst, FireModeSelector.CycleNextMode(FireModeOption.Auto, true, true, true));
            Assert.AreEqual(FireModeOption.Single, FireModeSelector.CycleNextMode(FireModeOption.Burst, true, true, true));
            Assert.AreEqual(FireModeOption.Auto, FireModeSelector.CycleNextMode(FireModeOption.Single, true, true, true));

            Assert.AreEqual(FireModeOption.Single, FireModeSelector.CycleNextMode(FireModeOption.Auto, true, false, true));
            Assert.AreEqual(FireModeOption.Auto, FireModeSelector.CycleNextMode(FireModeOption.Auto, true, false, false));
        }
    }
}
