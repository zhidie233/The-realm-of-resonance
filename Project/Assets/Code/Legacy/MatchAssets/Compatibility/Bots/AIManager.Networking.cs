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
        public static void UpdateBotView(AIBotCore bot, int viewID)
        {
            var stat = Instance.GetBotStatistics(bot.AIName);
            if (stat == null) return;
            stat.ViewID = viewID;
        }
        public static void SetBotGameState(AIBotCore bot, BotMatchState gameState)
        {
            var stat = Instance.GetBotStatistics(bot.AIName);
            if (stat == null) return;
            stat.GameState = gameState;
        }
        void OnPlayerEnter(Player player)
        {
            if (player.ActorNumber == NetworkWrapper.LocalPlayer.ActorNumber) return;
            if (NetworkWrapper.IsMasterClient)
            {
                string line = GetCompiledBotsData();
                photonView.RPC(nameof(SyncAllBotsStats), player, line, 0);
                line = GetCompiledSlotsData();
                photonView.RPC(nameof(SyncAllBotsStats), player, line, 1);
            }
        }
        public void OnPhotonPlayerPropertiesChanged(Player player, Hashtable changedProps)
        {
            if (!BotsActive)
                return;
            if (!changedProps.ContainsKey(NetProtocol.TeamKey)) return;
            string teamName = (string)changedProps[NetProtocol.TeamKey];
            var team = teamName == Team.Team2.ToString() ? Team.Team2 : Team.Team1;
            if (teamName == Team.None.ToString()) return;
            ReplaceBotWithPlayer(player, team);
        }
        public void ReplaceBotWithPlayer(Player newPlayer, Team playerTeam)
        {
            if (!BotsActive) return;
            string replaceBot = string.Empty;
            var slotList = playerTeam == Team.Team2 ? Team2PlayersSlots : Team1PlayersSlots;
            if (slotList.Exists(x => x.Player == newPlayer.NickName)) return;
            int index = slotList.FindIndex(x => x.Player == string.Empty);
            if (index != -1)
            {
                replaceBot = slotList[index].Bot;
                DeleteBot(replaceBot);
                slotList[index].Player = newPlayer.NickName;
                slotList[index].Bot = string.Empty;
                if (NetworkWrapper.IsMasterClient)
                {
                    int teamCmdID = playerTeam == Team.Team2 ? 2 : 1;
                    photonView.RPC(nameof(SyncBotStat), RpcTarget.Others, $"{teamCmdID}|{newPlayer.NickName}", index, (byte)4);
                }
            }
            if (newPlayer.IsMasterClient && NetworkWrapper.IsMasterClient && !isMasterAlreadyInTeam && !string.IsNullOrEmpty(replaceBot))
            {
                AIBotCore bot = AllBots.Find(x => x.AIName == replaceBot);
                if (bot != null)
                {
                    PhotonView bv = bot.GetComponent<PhotonView>();
                    bot.References.shooterHealth.DestroyEntity();
                    AllBots.Remove(bot);
                    AllBotsTransforms.Remove(bot.AimTarget);
                    PhotonNetwork.Destroy(bv.gameObject);
                }
                isMasterAlreadyInTeam = true;
            }
        }
        public void OnMasterClientSwitched(Player newMasterClient)
        {
            if (newMasterClient.ActorNumber == NetworkWrapper.LocalPlayer.ActorNumber)
            {
                if (Team1PlayersSlots == null || Team1PlayersSlots.Count <= 0)
                    SetUpSlots(false);
                AIBotCore[] allBots = FindObjectsOfType<AIBotCore>();
                foreach (var bot in allBots)
                {
                    if (bot.isDead)
                    {
                        AddBotToRespawn(bot);
                        continue;
                    }
                    AllBots.Add(bot);
                    AllBotsTransforms.Add(bot.transform);
                    bot.Init();
                }
            }
        }
        public void OnPlayerLeft(Player player)
        {
            if (!BotsActive || GameController.Instance.GameFinish) return;
            Team team = player.GetPlayerTeam();
            var slotList = team == Team.Team2 ? Team2PlayersSlots : Team1PlayersSlots;
            int index = slotList.FindIndex(x => x.Player == player.NickName);
            if (index != -1) { slotList[index].Player = ""; }
            if (NetworkWrapper.IsMasterClient)
            {
                var newAgent = SpawnBot(null, team);
                if (newAgent == null) return;
                int botIndex = slotList.FindIndex(x => x.Bot == newAgent.AIName);
                photonView.RPC(nameof(SyncBotStat), RpcTarget.Others, $"{(int)team}|{newAgent.AIName}|{newAgent.photonView.ViewID}", botIndex, (byte)5);
                KillReportEntry.Instance.SendMessageEvent($"{newAgent.AIName} has joined to {team.GetTeamName()}");
            }
        }
        [PunRPC]
        public void SyncBotStat(string data, int value, byte cmd)
        {
            GameBotProperties bs = BotsStatistics.Find(x => x.Name == data);
            if (bs == null && cmd != 5) return;
            if (cmd == 0)
            {
                bs.Kills++;
                bs.Score += ProjectConfigRoot.Instance.matchScore.KillReward;
            }
            else if (cmd == 1)
            {
                bs.Deaths++;
                bs.GameState = BotMatchState.Death;
            }
            else if (cmd == 2)
            {
                RemoveBotInfo(data);
            }
            else if (cmd == 3)
            {
                bs.ViewID = value;
                OnBotStatUpdate?.Invoke(bs);
            }
            else if (cmd == 4)
            {
                string[] dataSplit = data.Split('|');
                var list = int.Parse(dataSplit[0]) == 1 ? Team1PlayersSlots : Team2PlayersSlots;
                if (list.Count <= 0) { Debug.LogWarning("队伍槽位尚未配置。"); return; }
                list[value].Player = dataSplit[1];
                list[value].Bot = "";
            }
            else if (cmd == 5)
            {
                string[] dataSplit = data.Split('|');
                Team team = (Team)int.Parse(dataSplit[0]);
                var list = team == Team.Team2 ? Team2PlayersSlots : Team1PlayersSlots;
                if (list.Count <= 0) { Debug.LogWarning("队伍槽位尚未配置。"); return; }
                list[value].Player = "";
                list[value].Bot = dataSplit[1];
                bs = new GameBotProperties();
                bs.Name = dataSplit[1];
                bs.Team = team;
                bs.ViewID = int.Parse(dataSplit[2]);
                BotsStatistics.Add(bs);
            }
        }
        [PunRPC]
        void SyncAllBotsStats(string data, int cmd)
        {
            if (cmd == 0)
            {
                BotsStatistics.Clear();
                string[] split = data.Split("|"[0]);
                for (int i = 0; i < split.Length; i++)
                {
                    if (string.IsNullOrEmpty(split[i])) continue;
                    string[] info = split[i].Split(","[0]);
                    GameBotProperties bs = new GameBotProperties();
                    bs.Name = info[0];
                    bs.Kills = int.Parse(info[1]);
                    bs.Deaths = int.Parse(info[2]);
                    bs.Score = int.Parse(info[3]);
                    bs.Team = (Team)int.Parse(info[4]);
                    bs.ViewID = int.Parse(info[5]);
                    BotsStatistics.Add(bs);
                    if (!GameController.Instance.OthersActorsInScene.Exists(x => x.Name == bs.Name))
                    {
                        GameController.Instance.OthersActorsInScene.Add(new GamePlayer()
                        {
                            Name = bs.Name,
                            isRealPlayer = false,
                            Team = bs.Team,
                        });
                    }
                }
                OnMaterStatsReceived?.Invoke(BotsStatistics);
                HasMasterInfo = true;
            }
            else if (cmd == 1)
            {
                SetUpSlots(false);
                string[] teams = data.Split('&');
                string[] teamInfo = teams[0].Split('|');
                for (int i = 0; i < teamInfo.Length; i++)
                {
                    if (string.IsNullOrEmpty(teamInfo[i])) continue;
                    string[] slot = teamInfo[i].Split(',');
                    Team1PlayersSlots[i].Player = slot[0];
                    Team1PlayersSlots[i].Bot = slot[1];
                }
                if (!isOneTeamMode)
                {
                    teamInfo = teams[1].Split('|');
                    for (int i = 0; i < teamInfo.Length; i++)
                    {
                        if (string.IsNullOrEmpty(teamInfo[i])) continue;
                        string[] slot = teamInfo[i].Split(',');
                        Team2PlayersSlots[i].Player = slot[0];
                        Team2PlayersSlots[i].Bot = slot[1];
                    }
                }
                EventBus.Publish(new BotsInitializedEvent());
            }
        }
        void RemoveBotInfo(string botName)
        {
            int bi = BotsStatistics.FindIndex(x => x.Name == botName);
            if (bi != -1) BotsStatistics.RemoveAt(bi);
            bi = GameController.Instance.OthersActorsInScene.FindIndex(x => x.Name == botName);
            if (bi != -1)
            {
                GameController.Instance.OthersActorsInScene.RemoveAt(bi);
            }
            lastLifeBots.Add(botName);
        }
        void DeleteBot(string Name)
        {
            if (BotsStatistics.Exists(x => x.Name == Name))
            {
                photonView.RPC(nameof(SyncBotStat), RpcTarget.All, Name, 0, (byte)2);
            }
        }
    }
}
