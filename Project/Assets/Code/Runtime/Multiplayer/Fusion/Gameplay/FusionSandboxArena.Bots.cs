using System;
using System.Collections.Generic;
using System.Linq;
using Fusion;
using Resonance.Anomaly;
using Resonance.Combat;
using UnityEngine;
using UnityEngine.AddressableAssets;

namespace Resonance.Multiplayer.Fusion
{
    public sealed partial class FusionSandboxArena
    {
        private const int BotCapacity = 32;
        [SerializeField] private string[] botNames = Array.Empty<string>();
        [Networked, Capacity(BotCapacity)] private NetworkArray<NetworkObject> RoomBots => default;
        [Networked] private uint RetiringBots { get; set; }
        [Networked] private NetworkObject SandboxBot { get; set; }
        private RobotConfig.CoverMap coverMap;
        private float[] coverUsedAt;
        internal float BotSearchRange => robotRules.botSearchRange;
        internal RobotConfig BotRules => robotRules;
        internal RobotConfig.Weapon[] GetBotWeapons(int team) => team == 3 ? robotRules.neutralWeapons : robotRules.roomWeapons;
        internal WeaponDefinition GetBotWeapon(AssetReference reference) =>
            matchRuntime.FindConfiguration<WeaponDefinition>(reference.AssetGUID);

        private void BindBotCovers()
        {
            int buildIndex = Runner.GetSceneRef(gameObject).AsIndex;
            string scene = System.IO.Path.GetFileNameWithoutExtension(UnityEngine.SceneManagement.SceneUtility.GetScenePathByBuildIndex(buildIndex));
            coverMap = robotRules.coverMaps.Single(map => map.scene == scene);
            coverUsedAt = new float[coverMap.spots.Length];
        }

        internal RobotConfig.CoverSpot GetCover(int index) => coverMap.spots[index];

        internal int SelectBotCover(Vector3 position, int previous, bool force)
        {
            int index = -1;
            float nearest = force ? float.PositiveInfinity : coverMap.maxDistance * coverMap.maxDistance;
            for (int i = 0; i < coverMap.spots.Length; i++)
            {
                if (i == previous) continue;
                float distance = (coverMap.spots[i].position - position).sqrMagnitude;
                if (distance >= nearest) continue;
                index = i;
                nearest = distance;
            }
            if (index < 0) return index;

            float now = Time.time;
            if (now - coverUsedAt[index] <= coverMap.usageTime)
            {
                var neighbors = coverMap.spots[index].neighbors;
                if (neighbors.Length == 0 && coverMap.singleUser) return -1;
                if (neighbors.Length > 0)
                {
                    int available = Array.FindIndex(neighbors, candidate => now - coverUsedAt[candidate] > coverMap.usageTime);
                    index = available >= 0 ? neighbors[available] : neighbors[UnityEngine.Random.Range(0, neighbors.Length)];
                }
            }
            return index;
        }

        internal void ClaimBotCover(int index) => coverUsedAt[index] = Time.time;

        public NetworkObject Bot
        {
            get
            {
                if (!UsesMap) return SandboxBot;
                for (int i = 0; i < BotCapacity; i++)
                    if (RoomBots[i] != null && !IsRetiring(i)) return RoomBots[i];
                return null;
            }
        }

        private bool IsRetiring(int index) => (RetiringBots & (1u << index)) != 0;

        internal bool CanRespawnBot(NetworkObject bot)
        {
            for (int i = 0; i < BotCapacity; i++)
                if (RoomBots[i] == bot && IsRetiring(i)) return false;
            return true;
        }

        private bool IsRoomBot(FusionSandboxActor actor)
        {
            for (int i = 0; i < BotCapacity; i++)
                if (RoomBots[i] == actor.Object) return true;
            return false;
        }

        private int CountTeamBots(int team)
        {
            int count = 0;
            for (int i = 0; i < BotCapacity; i++)
                if (RoomBots[i] != null && !IsRetiring(i) && RoomBots[i].GetComponent<FusionSandboxActor>().Team == team) count++;
            return count;
        }

        private void UpdateBots()
        {
            if (!rules.WithBots) return;
            if (!UsesMap)
            {
                if (SandboxBot == null) SandboxBot = SpawnActor(PlayerRef.None, GetSpawnPose(PlayerRef.None, true), true, 0);
                return;
            }

            for (int i = 0; i < BotCapacity; i++)
            {
                var bot = RoomBots[i];
                if (bot == null || !IsRetiring(i) || bot.GetComponent<FusionSandboxActor>().Health > 0) continue;
                Runner.Despawn(bot);
                RoomBots.Set(i, null);
                RetiringBots &= ~(1u << i);
            }

            int teamCapacity = Mathf.Min(RoomCapacity, BotCapacity);
            if (rules.UsesTeams)
            {
                FillTeamWithBots(1, teamCapacity / 2);
                FillTeamWithBots(2, teamCapacity / 2);
            }
            else
            {
                FillTeamWithBots(0, teamCapacity);
            }
        }

        private void FillTeamWithBots(int team, int capacity)
        {
            int humans = 0;
            foreach (var player in Runner.CommittedPlayers)
                if (TryGetActor(player, out var actor) && actor.Team == team) humans++;

            int needed = Mathf.Max(0, capacity - humans);
            int existing = CountTeamBots(team);
            for (int i = 0; i < BotCapacity && existing > needed; i++)
            {
                var bot = RoomBots[i];
                if (bot == null || IsRetiring(i) || bot.GetComponent<FusionSandboxActor>().Team != team) continue;
                RetiringBots |= 1u << i;
                existing--;
            }

            for (int i = 0; i < BotCapacity && existing < needed; i++)
            {
                if (RoomBots[i] != null) continue;
                var pose = GetSpawnPose(PlayerRef.None, true, team);
                RoomBots.Set(i, SpawnActor(PlayerRef.None, pose, true, team, ChooseBotName()));
                existing++;
            }
        }

        private string ChooseBotName()
        {
            if (botNames.Length == 0) return null;
            int start = UnityEngine.Random.Range(0, botNames.Length);
            for (int offset = 0; offset < botNames.Length; offset++)
            {
                string name = string.Format(matchRuntime.BotNameFormat, botNames[(start + offset) % botNames.Length]);
                bool taken = false;
                for (int i = 0; i < BotCapacity; i++)
                    if (RoomBots[i] != null && RoomBots[i].GetComponent<FusionSandboxActor>().DisplayName == name)
                    {
                        taken = true;
                        break;
                    }
                if (!taken) return name;
            }
            return null;
        }

        private IEnumerable<FusionSandboxActor> GetRoomBots(bool includeRetiring = false)
        {
            if (!UsesMap)
            {
                if (SandboxBot != null) yield return SandboxBot.GetComponent<FusionSandboxActor>();
                yield break;
            }
            for (int i = 0; i < BotCapacity; i++)
                if ((includeRetiring || !IsRetiring(i)) && RoomBots[i] != null)
                    yield return RoomBots[i].GetComponent<FusionSandboxActor>();
        }

        internal IEnumerable<FusionSandboxActor> GetCombatants()
        {
            foreach (var player in Runner.CommittedPlayers)
                if (TryGetActor(player, out var actor)) yield return actor;
            foreach (var bot in GetRoomBots(true)) yield return bot;
            foreach (var robot in neutralRobots)
                if (robot != null) yield return robot.GetComponent<FusionSandboxActor>();
        }
    }
}
