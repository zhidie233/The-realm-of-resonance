using UnityEngine;
using System.Linq;
using System.Collections.Generic;
using TMPro;
using Resonance.Foundation;
using Resonance.Core;
using Resonance.Multiplayer;
namespace Resonance.UI
{

    public class LobbyRoomCreatorUI : MonoBehaviour
    {
        [Header("References")]
        public SingleSettingsBinding MapSettingsSelector;
        public SingleSettingsBinding MaxPlayersSelector;
        public SingleSettingsBinding GameGoalSelector;
        public SingleSettingsBinding TimeLimitSelector;
        public SingleSettingsBinding GameModeSelector;
        public SingleSettingsBinding MaxPingSelector;
        public SingleSettingsBinding BotsActiveSelector;
        public SingleSettingsBinding PerRoundSelector;
        public SingleSettingsBinding TeamSelectionSelector;
        public TMP_InputField roomInputField;
        public TMP_InputField roomPasswordInputField;
        public GameRoomPreview roomPreview;

        private GameModeSettings[] allModes;
        private System.Func<LobbyRoomCreatorUI, MapInfo, int, GameRoomInfo> buildLegacyRoom;
        private IReadOnlyList<MapInfo> legacyMaps;
        private GameModeSettings[] legacyModes;
        private int[] legacyPingLimits;
        private string defaultRoomName = "Server";
        private string[] endPoints = new string[]
        {
            "人","分钟"
        };

        internal void SetupSelectors(string roomPrefix,
            System.Func<LobbyRoomCreatorUI, MapInfo, int, GameRoomInfo> buildRoom,
            IReadOnlyList<MapInfo> maps, GameModeSettings[] modes, int[] pingLimits)
        {
            buildLegacyRoom = buildRoom;
            legacyMaps = maps;
            legacyModes = modes;
            legacyPingLimits = pingLimits;
            defaultRoomName = $"{roomPrefix} {Random.Range(10, 9999)}";
            roomInputField.text = defaultRoomName;

            MapSettingsSelector.SetOptions(legacyMaps.Select(x => x.ShowName).ToArray());
            var allModes = GetModesForCurrentMap();
            GameModeSelector.SetOptions(allModes.Select(x => x.ModeName).ToArray());
            MaxPingSelector.SetOptions(legacyPingLimits.AsStringArray(" ms"));

            SetupGameModeDependentsSelectors();
        }

        internal GameRoomInfo BuildRoomInfo() => buildLegacyRoom(this, legacyMaps[Map], legacyPingLimits[MaxPing]);

        void SetupGameModeDependentsSelectors()
        {
            allModes = GetModesForCurrentMap();
            var gameMode = allModes[GameMode];

            MaxPlayersSelector.SetOptions(gameMode.maxPlayers.AsStringArray($" {endPoints[0]}"));
            TimeLimitSelector.SetOptions(gameMode.roundTimes.Select(x => $"{(x / 60)} {endPoints[1]}").ToArray());

            if (gameMode.GoalValueOptions.Length > 0)
                GameGoalSelector.SetOptions(gameMode.GoalValueOptions.AsStringArray($" {gameMode.GoalName}"));
            else GameGoalSelector.SetOptions(new string[1] { gameMode.GoalName });

            BotsActiveSelector.gameObject.SetActive(gameMode.botsEnabled);
            TeamSelectionSelector.SetActive(!gameMode.AutoAssignTeams);
            PerRoundSelector.SetActive(gameMode.RoundFormat == GameModeSettings.RoundFormatOptions.AllowBoth);
        }

        public void OnChangeGameMode(int id)
        {
            GameGoalSelector.currentOption = 0;
            MaxPlayersSelector.currentOption = 0;
            TimeLimitSelector.currentOption = 0;
            SetupGameModeDependentsSelectors();
        }

        public void OnChangeMap(int id)
        {
            roomPreview?.Show(BuildRoomInfo());
            var allModes = GetModesForCurrentMap();
            GameModeSelector.SetOptions(allModes.Select(x => x.ModeName).ToArray());
            SetupGameModeDependentsSelectors();
        }

        private GameModeSettings[] GetModesForCurrentMap()
        {
            return legacyMaps[Map].GetAllowedGameModes(legacyModes);
        }

        public void OnChangeRoomPrivate(bool toPrivate) { if (!toPrivate) roomPasswordInputField.text = ""; }
        public int Map => MapSettingsSelector.currentOption;
        public int GameMode => GameModeSelector.currentOption;
        public GameModeSettings CurrentGameMode
        {
            get
            {
                if(allModes == null)
                {
                    allModes = GetModesForCurrentMap();
                }
                return allModes[GameModeSelector.currentOption];
            }
        }
        public int MaxPlayer => MaxPlayersSelector.currentOption;
        public int Goal => GameGoalSelector.currentOption;
        public int TimeLimit => TimeLimitSelector.currentOption;
        public int MaxPing => MaxPingSelector.currentOption;
        public string RoomName => roomInputField.text;
        public string RoomPassword => roomPasswordInputField.text;
        public bool IsPrivate => !string.IsNullOrEmpty(roomPasswordInputField.text);
        public bool BotsActive => BotsActiveSelector.CurrentSelectionAsBool();
        public bool AutoAssignTeams => TeamSelectionSelector.CurrentSelectionAsBool();
        public RoundStyle GamePerRound => PerRoundSelector.CurrentSelectionAsBool() == true ? RoundStyle.Rounds : RoundStyle.OneMatch;

    }
}
