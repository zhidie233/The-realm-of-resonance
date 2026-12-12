using UnityEngine;
namespace Resonance.Core
{

    public static class NetProtocol
    {
        public const string TimeRoomKey = "rr.time";
        public const string GameModeKey = "rr.mode";
        public const string SceneNameKey = "rr.scene";
        public const string CustomSceneName = "rr.customScene";
        public const string RoomRoundKey = "rr.round";
        public const string RoomGoal = "rr.goal";
        public const string TeamSelectionKey = "rr.teamSelection";
        public const string Team1Score = "rr.team1Score";
        public const string Team2Score = "rr.team2Score";
        public const string MaxPing = "rr.maxPing";
        public const string RoomPassword = "rr.password";
        public const string WithBotsKey = "rr.withBots";
        public const string TimeState = "rr.timeState";
        public const string ResonanceValueKey = "rr.resonance";
        public const string TeamKey = "rr.team";
        public const string KillsKey = "rr.kills";
        public const string DeathsKey = "rr.deaths";
        public const string ScoreKey = "rr.score";
        public const string UserRole = "rr.userRole";
        public const string PlayerTotalScore = "rr.totalScore";
        public const string PlayerID = "rr.playerId";
        public const string WaitingState = "rr.waitingState";
        public const byte ReadyPlayerReadyEvent = 10;
        public const byte WaitingInitialSyncEvent = 11;
        public const byte WaitingStartGame = 12;
        public const byte ChatEvent = 13;
        public const byte KillFeedEvent = 14;
        public const byte NetworkItemInstance = 15;
        public const byte NetworkItemChange = 16;
        public const byte WeaponPickUpEvent = 17;
        public const byte VoteEvent = 18;
        public const byte FlagCaptureEvent = 19;
        public const byte DropManager = 20;
        public const byte DoorSystem = 21;
        public const byte CountdownEvent = 22;
        public const byte ResonanceChangeEvent = 23;
        public const byte MeteoriteTriggerEvent = 24;
        public static string GetUniqueKey(string key)
        {
            return string.Format("{0}.{1}.{2}", Application.companyName, Application.productName, key);
        }
        public static string GetUniqueKeyForPlayer(string key, string player)
        {
            return string.Format("{0}.{1}.{2}.{3}", Application.companyName, Application.productName, player, key);
        }

        public static bool GetBoolPrefs(this string key, bool defaultValue)
        {
            return PlayerPrefs.GetInt(key, defaultValue ? 1 : 0) == 1 ? true : false;
        }

        public static void SetBoolPrefs(this string key, bool value)
        {
            PlayerPrefs.SetInt(key, value ? 1 : 0);
        }
    }
}
