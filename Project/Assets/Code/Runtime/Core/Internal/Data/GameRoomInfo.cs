using Resonance.Foundation;
namespace Resonance.Core
{
    public struct GameRoomInfo
    {
        public string roomName { get; set; }
        public string mapName { get; set; }
        public string sceneName { get; set; }
        public string password { get; set; }
        public GameMode gameMode { get; set; }
        public int goal { get; set; }
        public int time { get; set; }
        public int maxPing { get; set; }
        public int maxPlayers { get; set; }
        public bool withBots { get; set; }
        public bool autoAssignTeams { get; set; }
        public RoundStyle roundStyle { get; set; }

        public bool isPrivate { get { return !string.IsNullOrEmpty(password); } }

        public MapInfo GetMapInfo()
        {
            var mapName = sceneName;
            var map = ProjectConfigRoot.Instance.SceneTable.Find(x => x.RealSceneName == mapName);
            return map;
        }
    }
}
