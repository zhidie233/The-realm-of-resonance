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
        private void UpdateTargetList()
        {
            if (!NetworkWrapper.IsMasterClient || GameController.Instance == null) return;
            targetsLists.Clear();
            var all = GameController.Instance.OthersActorsInScene;
            for (int i = 0; i < all.Count; i++)
            {
                if (all[i].Actor == null) continue;
                targetsLists.Add(all[i].Actor.GetComponent<PlayerReferencesCommon>());
            }
            if (RuntimeServices.LocalPlayerReferences != null)
            {
                targetsLists.Add(RuntimeServices.LocalPlayerReferences);
            }
            for (int i = 0; i < AllBots.Count; i++)
            {
                if (AllBots[i] == null) continue;
                AllBots[i].UpdateTargetList();
            }
        }
        public void GetTargetsFor(AIBotCore bot, ref List<Transform> list)
        {
            list.Clear();
            PlayerReferencesCommon t;
            for (int i = 0; i < targetsLists.Count; i++)
            {
                t = targetsLists[i];
                if (t == null || t.name == bot.AIName) continue;
                if (isOneTeamMode)
                {
                    list.Add(t.BotAimTarget);
                }
                else
                {
                    if (t.PlayerTeam != Team.None && t.PlayerTeam == bot.AITeam) continue;
                    list.Add(t.BotAimTarget);
                }
            }
        }
        public void OnBotDeath(AIBotCore agent, AIBotCore killer)
        {
            if (!NetworkWrapper.IsMasterClient)
                return;
            AllBots.Remove(agent);
            AllBotsTransforms.Remove(agent.AimTarget);
            for (int i = 0; i < AllBots.Count; i++)
            {
                AllBots[i].CheckTargets();
            }
            AddBotToRespawn(agent);
            UpdateTargetList();
        }
        public void RespawnAllBots(bool forcedRespawn = false)
        {
            if (!NetworkWrapper.IsMasterClient) return;
            for (int i = AllBots.Count - 1; i >= 0; i--)
            {
                if (forcedRespawn)
                {
                    if (AllBots[i].gameObject != null)
                    {
                        AllBots[i].Respawn();
                    }
                }
                if (AllBots[i].gameObject == null)
                {
                    SpawnBot(AllBots[i]);
                    if (AllBots[i] != null)
                    {
                        AllBots[i].GetComponent<AIBotHealth>().DestroyEntity();
                    }
                }
            }
            for (int i = SpawningBots.Count - 1; i >= 0; i--)
            {
                if (SpawningBots[i] == null || SpawningBots[i].gameObject == null) continue;
                SpawnBot(SpawningBots[i]);
                SpawningBots[i].GetComponent<AIBotHealth>().DestroyEntity();
                SpawningBots.RemoveAt(i);
            }
        }
        public void AddBotToRespawn(AIBotCore bot)
        {
            SpawningBots.Add(bot);
            if (GetGameMode.GetGameModeInfo().onDeath == GameModeSettings.OnDeath.SpawnAfterDelay)
            {
                Invoke(nameof(SpawnPendingBot), ProjectConfigRoot.Instance.respawnDelay);
            }
        }
        void SpawnPendingBot()
        {
            if (SpawningBots == null || SpawningBots.Count <= 0) return;
            if (SpawningBots[0] != null)
            {
                SpawnBot(SpawningBots[0]);
                PhotonNetwork.Destroy(SpawningBots[0].gameObject);
                SpawningBots.RemoveAt(0);
            }
        }
        public void SetBotKill(string botName)
        {
            var stats = GetBotStatistics(botName);
            if (stats == null) return;
            photonView.RPC(nameof(SyncBotStat), RpcTarget.All, stats.Name, 0, (byte)0);
            GameController.Instance.SetPoint(1, GameMode.FreeMatch, Team.All);
            GameController.Instance.SetPoint(1, GameMode.TeamMatch, stats.Team);
        }
        public void SetBotScore(string botName, int score)
        {
            var stat = GetBotStatistics(botName);
            if (stat == null) return;
            stat.Score += score;
        }
        public void SetBotDeath(string killed)
        {
            if (lastLifeBots.Contains(killed))
            {
                int bi = GameController.Instance.OthersActorsInScene.FindIndex(x => x.Name == killed);
                if (bi != -1)
                {
                    GameController.Instance.OthersActorsInScene.RemoveAt(bi);
                    lastLifeBots.Remove(killed);
                    RemoveBotInfo(killed);
                    return;
                }
            }
            int index = BotsStatistics.FindIndex(x => x.Name == killed);
            if (index <= -1) return;
            EventBus.Publish(new BotDiedEvent(killed));
            if (NetworkWrapper.IsMasterClient) photonView.RPC(nameof(SyncBotStat), RpcTarget.All, BotsStatistics[index].Name, 0, (byte)1);
        }
    }
}
