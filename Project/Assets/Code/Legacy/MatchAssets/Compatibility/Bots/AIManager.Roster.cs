using Photon.Pun;
using Photon.Realtime;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Hashtable = ExitGames.Client.Photon.Hashtable;
using Resonance.Foundation;
using Resonance.Core;
using Resonance.Match;
using Resonance.Multiplayer;
using Resonance.World;
using Resonance.Domain.Networking;
namespace Resonance.Bots
{
    public partial class AIManager
    {
        private void OnRemotePlayerChange(RemoteActorStateData changeData)
        {
            UpdateTargetList();
        }
        private void OnLocalDeath()
        {
            UpdateTargetList();
        }
        private void OnLocalPlayerSpawn()
        {
            UpdateTargetList();
        }
        public List<GamePlayer> GetAllBotsInTeam(Team team)
        {
            List<GamePlayer> list = new List<GamePlayer>();
            for (int i = 0; i < GameController.Instance.OthersActorsInScene.Count; i++)
            {
                if (GameController.Instance.OthersActorsInScene[i].isRealPlayer) continue;
                if (GameController.Instance.OthersActorsInScene[i].Team == team)
                {
                    list.Add(GameController.Instance.OthersActorsInScene[i]);
                }
            }
            return list;
        }
        public List<Transform> GetOtherBots(Transform bot, Team _team)
        {
            List<Transform> all = new List<Transform>();
            if (isOneTeamMode)
            {
                all.AddRange(AllBotsTransforms);
                for (int i = 0; i < all.Count; i++)
                {
                    if (all[i] == null) continue;
                    if (all[i].transform.root.name.Contains("(die)") || all[i].transform.root == bot.root)
                    {
                        all.RemoveAt(i);
                    }
                }
            }
            else
            {
                for (int i = 0; i < AllBotsTransforms.Count; i++)
                {
                    if (AllBotsTransforms[i] == null) continue;
                    Transform t = AllBotsTransforms[i].root;
                    AIBotCore asa = t.GetComponent<AIBotCore>();
                    if (t.name.Contains("(die)") || asa.isDead) continue;
                    if (asa.AITeam != _team && asa.AITeam != Team.None && t != bot.root)
                    {
                        all.Add(AllBotsTransforms[i]);
                    }
                }
            }
            if (all.Contains(bot))
            {
                all.Remove(bot);
            }
            return all;
        }
        public GameBotProperties GetBotStatistics(string botName)
        {
            var id = BotsStatistics.FindIndex(x => x.Name == botName);
            if (id < 0) return null;
            return BotsStatistics[id];
        }
        public int EmptySlotsCount(Team team)
        {
            int count = 0;
            var list = team == Team.Team2 ? Team2PlayersSlots : Team1PlayersSlots;
            for (int i = 0; i < list.Count; i++)
            {
                if (string.IsNullOrEmpty(list[i].Player)) count++;
            }
            return count;
        }
        private bool hasSpaceInTeam(Team team)
        {
            if (team == Team.Team2)
            {
                return Team2PlayersSlots.Exists(x => x.Player == string.Empty);
            }
            else
            {
                return Team1PlayersSlots.Exists(x => x.Player == string.Empty);
            }
        }
        private bool hasSpaceInTeamForBot(Team team)
        {
            if (team == Team.Team2)
            {
                return Team2PlayersSlots.Exists(x => x.Player == string.Empty && x.Bot == string.Empty);
            }
            else
            {
                return Team1PlayersSlots.Exists(x => x.Player == string.Empty && x.Bot == string.Empty);
            }
        }
        public AIBotCore GetBot(int viewID)
        {
            foreach (AIBotCore agent in AllBots)
            {
                if (agent.photonView.ViewID == viewID)
                {
                    return agent;
                }
            }
            return null;
        }
        public GameBotProperties GetBotWithMoreKills()
        {
            if (BotsStatistics == null || BotsStatistics.Count <= 0)
            {
                GameBotProperties bs = new GameBotProperties()
                {
                    Name = "None",
                    Kills = 0,
                    Team = Team.None,
                    Score = 0,
                };
                return bs;
            }
            int high = 0;
            int id = 0;
            for (int i = 0; i < BotsStatistics.Count; i++)
            {
                if (BotsStatistics[i].Kills > high)
                {
                    high = BotsStatistics[i].Kills;
                    id = i;
                }
            }
            return BotsStatistics[id];
        }
        [System.Serializable]
        public class PlayersSlots
        {
            public string Player;
            public string Bot;
        }
        private static AIManager _instance;
        public static AIManager Instance
        {
            get
            {
                if (_instance == null) { _instance = FindObjectOfType<AIManager>(); }
                return _instance;
            }
        }

        private void OnEvt_onRemoteActorChange_OnRemotePlayerChange(RemoteActorChangedEvent e) => OnRemotePlayerChange(e.Data);
        private void OnEvt_onLocalPlayerDeath_OnLocalDeath(LocalPlayerDiedEvent e) => OnLocalDeath();
        private void OnEvt_onLocalPlayerSpawn_OnLocalPlayerSpawn(LocalPlayerSpawnedEvent e) => OnLocalPlayerSpawn();
    }
}
