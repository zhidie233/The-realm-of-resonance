using System;
using NUnit.Framework;
using Resonance.Domain.Match;
using Resonance.Foundation;

namespace Resonance.Tests.EditMode
{
    public class MatchSessionRulesTests
    {
        [TestCase(FlagLocation.Home, true, FlagInteraction.None)]
        [TestCase(FlagLocation.Home, false, FlagInteraction.PickUp)]
        [TestCase(FlagLocation.Dropped, true, FlagInteraction.Return)]
        [TestCase(FlagLocation.Carried, false, FlagInteraction.None)]
        public void ResolvesFlagTouch(FlagLocation flag, bool ownTeam, FlagInteraction expected)
        {
            Assert.That(CaptureFlagRules.Touch(flag, ownTeam, false), Is.EqualTo(expected));
        }

        [Test]
        public void RequiresOwnFlagAtHomeToCapture()
        {
            Assert.That(CaptureFlagRules.CanCapture(FlagLocation.Home, true), Is.True);
            Assert.That(CaptureFlagRules.CanCapture(FlagLocation.Dropped, true), Is.False);
            Assert.That(CaptureFlagRules.CanCapture(FlagLocation.Home, false), Is.False);
        }

        [Test]
        public void CarrierCannotPickUpAnotherFlag()
        {
            Assert.That(CaptureFlagRules.Touch(FlagLocation.Dropped, false, true), Is.EqualTo(FlagInteraction.None));
        }

        [TestCase((GameMode)99, 180, 3, 2, "mode")]
        [TestCase(GameMode.FreeMatch, 0, 3, 2, "durationSeconds")]
        [TestCase(GameMode.FreeMatch, 180, -1, 2, "goal")]
        [TestCase(GameMode.FreeMatch, 180, 3, 0, "minimumPlayers")]
        public void InvalidMatchSettingsIdentifyTheField(
            GameMode mode, int time, int goal, int players, string field)
        {
            var error = Assert.Throws<ArgumentOutOfRangeException>(() =>
                new MatchSessionRules(mode, time, goal, players, false));
            Assert.That(error.ParamName, Is.EqualTo(field));
        }

        [Test]
        public void ZeroScoreGoalLeavesTheRoundTimerInControl()
        {
            var rules = new MatchSessionRules(GameMode.TeamMatch, 180, 0, 2, true);
            Assert.That(rules.ReachedGoal(100), Is.False);
            Assert.That(rules.AllowsDamage(0, 1), Is.True);
        }

        [TestCase(GameMode.TeamMatch, 1, 1, false)]
        [TestCase(GameMode.TeamMatch, 1, 2, true)]
        [TestCase(GameMode.FreeMatch, 0, 0, true)]
        [TestCase(GameMode.CaptureMatch, 2, 2, false)]
        public void TeamDamageIsRejectedInTeamModes(GameMode mode, int attacker, int target, bool allowed)
        {
            var rules = new MatchSessionRules(mode, 300, 3, 1, false);

            Assert.That(rules.AllowsDamage(attacker, target), Is.EqualTo(allowed));
            Assert.That(rules.ReachedGoal(2), Is.False);
            Assert.That(rules.ReachedGoal(3), Is.True);
        }
    }
}
