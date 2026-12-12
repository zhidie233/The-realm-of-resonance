using UnityEngine;
using Resonance.Core;
using Resonance.UI;
namespace Resonance.Multiplayer
{

    [UnityEngine.Scripting.APIUpdating.MovedFrom(true, sourceAssembly: "Resonance.Runtime")]
    public class LobbyRoomCreator : MonoBehaviour
    {
        public string defaultRoomPrefix = "Room";

        internal GameRoomInfo BuildRoomInfo(LobbyRoomCreatorUI form, MapInfo map, int maxPing)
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
    }
}
