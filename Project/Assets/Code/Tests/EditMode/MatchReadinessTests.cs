using NUnit.Framework;
using Resonance.Domain.Match;

namespace Resonance.Tests.EditMode
{
    public class MatchReadinessTests
    {
        [TestCase(1, 2, false, 0, 0, MatchReadiness.WaitingForPlayers)]
        [TestCase(2, 2, false, 0, 0, MatchReadiness.Ready)]
        [TestCase(4, 4, true, 4, 0, MatchReadiness.WaitingForTeams)]
        [TestCase(4, 4, true, 0, 4, MatchReadiness.WaitingForTeams)]
        [TestCase(4, 4, true, 2, 2, MatchReadiness.Ready)]
        [TestCase(1, 1, true, 1, 0, MatchReadiness.Ready)]
        public void FindsReadinessFromPlayerAndTeamCounts(int players, int requiredPlayers,
            bool needsTeams, int team1, int team2, MatchReadiness expected)
        {
            Assert.That(MatchStartRules.Evaluate(players, requiredPlayers, needsTeams, team1, team2),
                Is.EqualTo(expected));
        }
    }
}
