using Photon.Pun;
using Photon.Realtime;
using Resonance.Bots;
using Resonance.Foundation;
using Resonance.Multiplayer;
using UnityEngine;

namespace Resonance.Core
{
    public static class LegacyGamePlayer
    {
        public static PhotonView GetPunView(this GamePlayer player)
        {
            var actor = player?.Actor;
            if (actor != null && actor.TryGetComponent<PhotonView>(out var view)) return view;
            return player == null || player.ActorViewID == 0 ? null : PhotonView.Find(player.ActorViewID);
        }

        public static void BindPunView(this GamePlayer player, PhotonView view)
        {
            if (view != null) player.ActorViewID = view.ViewID;
        }

        public static GamePlayer FromPunView(PhotonView view, bool realPlayer = true, bool alive = true) =>
            new GamePlayer().BuildFromView(view, realPlayer, alive);

        public static GamePlayer BuildFromView(this GamePlayer player, PhotonView view,
            bool realPlayer = true, bool alive = true)
        {
            player.isRealPlayer = realPlayer;
            player.isAlive = alive;
            if (view == null) return player;

            player.Actor = view.transform;
            player.BindPunView(view);
            player.AimPosition = player.Actor;
            if (view.InstantiationData == null) return player;

            if (realPlayer)
            {
                player.Name = view.Owner?.NickName;
                player.Team = (Team)view.InstantiationData[0];
            }
            else
            {
                player.Name = (string)view.InstantiationData[0];
                player.Team = (Team)view.InstantiationData[1];
            }
            return player;
        }

        public static GameBotProperties GetBotStats(this GamePlayer player)
        {
            var stats = AIManager.Instance.GetBotStatistics(player.Name);
            if (stats != null) return stats;
            Debug.LogWarning($"AI 管理器中没有找到机器人 {player.Name}，可能是状态不同步。");
            return new GameBotProperties { Name = player.Name };
        }

        public static Player GetNetworkPlayer(this GamePlayer player)
        {
            var view = player.GetPunView();
            if (view != null) return view.Owner;
            foreach (var candidate in NetworkWrapper.PlayerList)
            {
                if (candidate.NickName == player.Name) return candidate;
            }
            return null;
        }

        public static object GetPlayerProperty(this GamePlayer player, string key, object defaultValue = null)
        {
            var real = player.isRealPlayer ? player.GetNetworkPlayer() : null;
            switch (key)
            {
                case NetProtocol.KillsKey:
                    return player.isRealPlayer ? real?.GetKills() ?? 0 : player.GetBotStats().Kills;
                case NetProtocol.DeathsKey:
                    return player.isRealPlayer ? real?.GetDeaths() ?? 0 : player.GetBotStats().Deaths;
                case NetProtocol.ScoreKey:
                    return player.isRealPlayer ? real?.GetPlayerScore() ?? 0 : player.GetBotStats().Score;
                default:
                    Debug.LogWarning($"属性 {key} 尚未配置。");
                    return defaultValue;
            }
        }
    }
}
