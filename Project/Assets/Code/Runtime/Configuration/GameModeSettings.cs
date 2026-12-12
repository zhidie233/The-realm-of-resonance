using System;
using UnityEngine;
using Resonance.Foundation;
namespace Resonance.Core
{

    [Serializable]
    public class GameModeSettings
    {

        [Serializable]
        public enum OnRoundBegin
        {
            SpawnAfterSelectTeam,
            WaitUntilRoundFinish,
        }

        public enum OnDeath
        {
            SpawnAfterDelay,
            SpawnAfterRoundFinish,
        }

        public enum RoundFormatOptions
        {
            AllowBoth,
            RoundModeOnly,
            SingleRoundOnly,
            OneRoundOfMultipleRoundsOnly,
        }
        public string ModeName;
        public GameMode gameMode;
        [GameToggle] public bool isEnabled = true;
        [Header("Settings")]
        [GameToggle] public bool botsEnabled = false;
        [GameToggle] public bool AutoAssignTeams = false;
        [GameToggle] public bool HideRoomAfterStart = false;
        [Range(1, 32)] public int MinPlayersToStart = 1;
        public OnRoundBegin spawnOnRoundBegin = OnRoundBegin.SpawnAfterSelectTeam;
        public OnDeath onDeath = OnDeath.SpawnAfterDelay;
        public RoundFormatOptions RoundFormat = RoundFormatOptions.AllowBoth;
        public string GoalName = "Kills";
        [GameToggle] public bool allowWeaponPickup = true;
        [Header("Options")]
        public int[] maxPlayers = new int[] { 6, 2, 4, 8 };
        public int[] GoalValueOptions = new int[] { 50, 100, 150, 200 };
        public int[] roundTimes = new int[] { 900, 600, 1200, 300 };

        public string GetGoalFullName(int goalID) { return string.Format("{0} {1}", GoalValueOptions[goalID], GoalName); }
        public string GetGoalName(int goalID)
        {
            if (GoalValueOptions.Length <= 0) return GoalName;
            return $"{GoalValueOptions[goalID]} {GoalName}";
        }
        public int GetGoalValue(int goalID)
        {
            if (GoalValueOptions.Length <= 0) return 0;
            if (goalID >= GoalValueOptions.Length) return GoalValueOptions[GoalValueOptions.Length - 1];

            return GoalValueOptions[goalID];
        }

        public bool HasForcedRoundMode() => RoundFormat != RoundFormatOptions.AllowBoth;

        public RoundStyle GetAllowedRoundMode()
        {
            if (RoundFormat == RoundFormatOptions.RoundModeOnly) return RoundStyle.Rounds;
            return RoundStyle.OneMatch;
        }
    }
}
