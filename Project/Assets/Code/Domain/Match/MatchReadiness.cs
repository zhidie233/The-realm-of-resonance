namespace Resonance.Domain.Match
{
    public enum MatchReadiness
    {
        WaitingForPlayers,
        WaitingForTeams,
        Ready,
    }

    public static class MatchStartRules
    {
        public static MatchReadiness Evaluate(int players, int requiredPlayers, bool needsTeams,
            int firstTeam, int secondTeam)
        {
            if (players < requiredPlayers) return MatchReadiness.WaitingForPlayers;
            if (needsTeams && requiredPlayers > 1 && (firstTeam == 0 || secondTeam == 0))
                return MatchReadiness.WaitingForTeams;
            return MatchReadiness.Ready;
        }
    }
}
