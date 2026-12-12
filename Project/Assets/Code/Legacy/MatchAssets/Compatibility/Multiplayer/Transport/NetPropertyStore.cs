using System;
using ExitGames.Client.Photon;
using Photon.Pun;
using Photon.Realtime;
using Resonance.Core;
using Resonance.Foundation;
namespace Resonance.Multiplayer
{

    public static class NetPropertyStore
    {
        public static Hashtable CreateBag() => new Hashtable();

        internal static GameRoomInfo ReadCurrentRoom() => PhotonNetwork.CurrentRoom.GetRoomInfo();

        internal static bool? AllowsBots(this RoomInfo room) =>
            room.CustomProperties.TryGetValue(NetProtocol.WithBotsKey, out var value) && value is bool enabled
                ? enabled
                : (bool?)null;

        internal static GameMode GetGameMode(this RoomInfo room) =>
            Enum.Parse<GameMode>((string)room.CustomProperties[NetProtocol.GameModeKey]);

        private static GameRoomInfo GetRoomInfo(this Room room)
        {
            var properties = room.CustomProperties;
            return new GameRoomInfo
            {
                roomName = room.Name,
                mapName = (string)properties[NetProtocol.CustomSceneName],
                sceneName = (string)properties[NetProtocol.SceneNameKey],
                password = (string)properties[NetProtocol.RoomPassword],
                gameMode = room.GetGameMode(),
                time = (int)properties[NetProtocol.TimeRoomKey],
                goal = (int)properties[NetProtocol.RoomGoal],
                maxPing = (int)properties[NetProtocol.MaxPing],
                maxPlayers = room.MaxPlayers,
                withBots = (bool)properties[NetProtocol.WithBotsKey],
                autoAssignTeams = (bool)properties[NetProtocol.TeamSelectionKey],
                roundStyle = (RoundStyle)properties[NetProtocol.RoomRoundKey]
            };
        }

        public static void SetRoomProperty<T>(string key, T value)
        {
            if (!PhotonNetwork.InRoom || PhotonNetwork.CurrentRoom == null) return;
            var props = new Hashtable { { key, value } };
            PhotonNetwork.CurrentRoom.SetCustomProperties(props);
        }

        public static bool TryGetRoomProperty<T>(string key, out T value)
        {
            if (PhotonNetwork.InRoom && PhotonNetwork.CurrentRoom != null &&
                PhotonNetwork.CurrentRoom.CustomProperties.TryGetValue(key, out object raw) &&
                raw is T typed)
            {
                value = typed;
                return true;
            }
            value = default;
            return false;
        }

        public static void SetPlayerProperty<T>(Player player, string key, T value)
        {
            if (player == null) return;
            var props = new Hashtable { { key, value } };
            player.SetCustomProperties(props);
        }

        public static bool TryGetPlayerProperty<T>(Player player, string key, out T value)
        {
            if (player != null &&
                player.CustomProperties.TryGetValue(key, out object raw) &&
                raw is T typed)
            {
                value = typed;
                return true;
            }
            value = default;
            return false;
        }
    }
}
