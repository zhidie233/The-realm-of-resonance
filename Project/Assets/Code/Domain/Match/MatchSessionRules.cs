using System;
using Resonance.Foundation;

namespace Resonance.Domain.Match
{
    public readonly struct MatchSessionRules
    {
        public GameMode Mode { get; }
        public int DurationSeconds { get; }
        public int Goal { get; }
        public int MinimumPlayers { get; }
        public bool WithBots { get; }
        public RoundStyle RoundStyle { get; }

        public MatchSessionRules(GameMode mode, int durationSeconds, int goal, int minimumPlayers, bool withBots,
            RoundStyle roundStyle = RoundStyle.Rounds)
        {
            if (!Enum.IsDefined(typeof(GameMode), mode)) throw new ArgumentOutOfRangeException(nameof(mode));
            if (durationSeconds < 1) throw new ArgumentOutOfRangeException(nameof(durationSeconds));
            if (goal < 0) throw new ArgumentOutOfRangeException(nameof(goal));
            if (minimumPlayers < 1) throw new ArgumentOutOfRangeException(nameof(minimumPlayers));
            Mode = mode;
            DurationSeconds = durationSeconds;
            Goal = goal;
            MinimumPlayers = minimumPlayers;
            WithBots = withBots;
            RoundStyle = roundStyle;
        }

        public bool UsesTeams => Mode != GameMode.FreeMatch;

        public bool AllowsDamage(int attackerTeam, int targetTeam) =>
            !UsesTeams || attackerTeam == 0 || attackerTeam != targetTeam;

        public bool ReachedGoal(int score) => Goal > 0 && score >= Goal;
    }
}
