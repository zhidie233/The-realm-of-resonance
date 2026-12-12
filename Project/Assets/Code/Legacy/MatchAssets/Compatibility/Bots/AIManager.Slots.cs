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
        void SetUpSlots(bool addExistingPlayers)
        {
            Team1PlayersSlots.Clear();
            Team2PlayersSlots.Clear();
            var team1Players = NetworkWrapper.PlayerList.GetPlayersInTeam(isOneTeamMode ? Team.All : Team.Team1).ToList();

            if (!isOneTeamMode)
            {
                var team2Players = NetworkWrapper.PlayerList.GetPlayersInTeam(Team.Team2).ToList();

                int ptp = NumberOfBots / 2;
                for (int i = 0; i < ptp; i++)
                {
                    PlayersSlots s = new PlayersSlots();
                    s.Bot = string.Empty;
                    if (addExistingPlayers && team1Players.Count > 0)
                    {
                        s.Player = team1Players[0].NickName;
                        team1Players.RemoveAt(0);
                    }
                    else
                    {
                        s.Player = string.Empty;
                    }
                    Team1PlayersSlots.Add(s);
                }
                for (int i = 0; i < ptp; i++)
                {
                    PlayersSlots s = new PlayersSlots();
                    s.Bot = string.Empty;
                    if (addExistingPlayers && team2Players.Count > 0)
                    {
                        s.Player = team2Players[0].NickName;
                        team2Players.RemoveAt(0);
                    }
                    else
                    {
                        s.Player = string.Empty;
                    }
                    Team2PlayersSlots.Add(s);
                }
            }
            else
            {
                for (int i = 0; i < NumberOfBots; i++)
                {
                    PlayersSlots s = new PlayersSlots();
                    s.Bot = string.Empty;
                    if (addExistingPlayers && team1Players.Count > 0)
                    {
                        s.Player = team1Players[0].NickName;
                        team1Players.RemoveAt(0);
                    }
                    else
                    {
                        s.Player = string.Empty;
                    }
                    Team1PlayersSlots.Add(s);
                }
            }
        }
        public AIBotCore SpawnBot(AIBotCore agent = null, Team _team = Team.None)
        {
            var spawnPoint = SpawnPointManager.Instance.GetSingleRandom();
            string AiName = ProjectConfigRoot.Instance.BotTeam1.name;
            if (agent != null)
            {
                AiName = (agent.AITeam == Team.Team2) ? ProjectConfigRoot.Instance.BotTeam2.name : ProjectConfigRoot.Instance.BotTeam1.name;
                if (agent.AITeam == Team.None) { Debug.LogError($"机器人 {agent.AIName} 未分配阵营"); }
                if (VerifyTeamAffiliation(agent, agent.AITeam))
                {
                    spawnPoint = SpawnPointManager.Instance.GetSpawnPointForTeam(agent.AITeam, SpawnPointManager.SpawnMode.Sequential);
                }
                else
                {
                    int ind = BotsStatistics.FindIndex(x => x.Name == agent.AIName);
                    if (ind != -1 && ind <= BotsStatistics.Count - 1)
                    {
                        BotsStatistics.RemoveAt(ind);
                    }
                    return null;
                }
            }
            else
            {
                switch (_team)
                {
                    case Team.Team2:
                        AiName = ProjectConfigRoot.Instance.BotTeam2.name;
                        break;
                    case Team.Team1:
                        AiName = ProjectConfigRoot.Instance.BotTeam1.name;
                        break;
                    case Team.Team3:
                        AiName = ProjectConfigRoot.Instance.BotTeam3.name;
                        break;
                }
                if (!isOneTeamMode)
                {
                    spawnPoint = SpawnPointManager.Instance.GetSpawnPointForTeam(_team, SpawnPointManager.SpawnMode.Sequential);
                }
            }
            int rbn = Random.Range(0, BotsNames.Count);
            string AIName = agent == null ? string.Format(ProjectConfigRoot.Instance.botTagFormat, BotsNames[rbn]) : agent.AIName;
            Team AITeam = agent == null ? _team : agent.AITeam;
            spawnPoint.GetSpawnPosition(out Vector3 spawnPosition, out Quaternion spawnRot);
            object[] botEssentialData = new object[] { AIName, AITeam };
            GameObject bot = PhotonNetwork.InstantiateRoomObject(AiName, spawnPosition, spawnRot, 0, botEssentialData);
            AIBotCore newAgent = bot.GetComponent<AIBotCore>();
            if (agent != null)
            {
                newAgent.AIName = agent.AIName;
                newAgent.AITeam = agent.AITeam;
                photonView.RPC(nameof(SyncBotStat), RpcTarget.Others, agent.AIName, bot.GetComponent<PhotonView>().ViewID, (byte)3);
            }
            else
            {
                newAgent.AIName = AIName;
                newAgent.AITeam = _team;
                BotsNames.RemoveAt(rbn);
                var bs = new GameBotProperties();
                bs.Name = newAgent.AIName;
                bs.Team = _team;
                bs.ViewID = bot.GetComponent<PhotonView>().ViewID;
                BotsStatistics.Add(bs);
                VerifyTeamAffiliation(newAgent, _team);
            }
            newAgent.Init();
            GamePlayer playerData = new GamePlayer()
            {
                Name = newAgent.AIName,
                Team = newAgent.AITeam,
                Actor = newAgent.transform,
                AimPosition = newAgent.AimTarget,
                isRealPlayer = false,
                isAlive = true,
            };
            EventBus.Publish(new RemoteActorChangedEvent(new RemoteActorStateData()
        {
                PlayerName = newAgent.AIName,
                GameActor = playerData,
                IsAlive = true,
                NetworkEntityId = new NetworkEntityId((uint)newAgent.GetComponent<PhotonView>().ViewID)
            }));
            AllBots.Add(newAgent);
            AllBotsTransforms.Add(newAgent.AimTarget);
            return newAgent;
        }
        private bool VerifyTeamAffiliation(AIBotCore agent, Team team)
        {
            var playerSlots = team == Team.Team2 ? Team2PlayersSlots : Team1PlayersSlots;
            if (playerSlots.Exists(x => x.Bot == agent.AIName)) return true;
            else
            {
                if (hasSpaceInTeamForBot(team))
                {
                    int index = playerSlots.FindIndex(x => x.Player == string.Empty && x.Bot == string.Empty);
                    playerSlots[index].Bot = agent.AIName;
                    return true;
                }
                else { return false; }
            }
        }
    }
}
