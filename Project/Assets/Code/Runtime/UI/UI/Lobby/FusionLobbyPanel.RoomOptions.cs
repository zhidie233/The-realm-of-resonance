using System.Linq;
using Resonance.Core;
using UnityEngine;

namespace Resonance.UI
{
    public sealed partial class FusionLobbyPanel
    {
        [SerializeField] private string roomNamePrefix = "Room";
        [SerializeField] private int[] roomPingLimits = { 500, 200, 100, 1000 };

        private void BindRoomOptions(ProjectConfigRoot settings)
        {
            var maps = settings.SceneTable.Where(map => map != null).ToArray();
            var modes = settings.gameModeTable.Where(mode => mode.isEnabled).ToArray();
            creator.SetupSelectors(roomNamePrefix, BuildAuthoredRoomInfo, maps, modes, roomPingLimits);
            creator.MapSettingsSelector.onChange.AddListener(creator.OnChangeMap);
            creator.GameModeSelector.onChange.AddListener(creator.OnChangeGameMode);
            creator.roomPreview.Show(creator.BuildRoomInfo());
        }

        private static GameRoomInfo BuildAuthoredRoomInfo(LobbyRoomCreatorUI form, MapInfo map, int maxPing)
        {
            var mode = form.CurrentGameMode;
            return new GameRoomInfo
            {
                roomName = form.RoomName,
                mapName = map.ShowName,
                sceneName = map.RealSceneName,
                maxPlayers = mode.maxPlayers[form.MaxPlayer],
                maxPing = maxPing,
                goal = mode.GetGoalValue(form.Goal),
                gameMode = mode.gameMode,
                time = mode.roundTimes[form.TimeLimit],
                password = form.RoomPassword,
                autoAssignTeams = mode.AutoAssignTeams || form.AutoAssignTeams,
                withBots = mode.botsEnabled && form.BotsActive,
                roundStyle = mode.HasForcedRoundMode() ? mode.GetAllowedRoundMode() : form.GamePerRound
            };
        }

        private GameRoomInfo BuildRandomRoomInfo()
        {
            var map = config.SceneTable[Random.Range(0, config.SceneTable.Count)];
            var modes = map.GetAllowedGameModes(config.gameModeTable.Where(mode => mode.isEnabled).ToArray());
            var mode = modes[Random.Range(0, modes.Length)];
            string nickname = view.PlayerNameField.text;
            return new GameRoomInfo
            {
                roomName = $"[PUBLIC] {nickname.Substring(0, Mathf.Min(2, nickname.Length))}{Random.Range(0, 9999)}",
                sceneName = map.RealSceneName,
                mapName = map.ShowName,
                gameMode = mode.gameMode,
                maxPlayers = mode.maxPlayers[Random.Range(0, mode.maxPlayers.Length)],
                maxPing = roomPingLimits[creator.MaxPing],
                time = mode.roundTimes[Random.Range(0, mode.roundTimes.Length)],
                goal = mode.GetGoalValue(Random.Range(0, mode.GoalValueOptions.Length)),
                withBots = mode.botsEnabled,
                roundStyle = mode.GetAllowedRoundMode(),
                autoAssignTeams = mode.AutoAssignTeams,
            };
        }
    }
}
