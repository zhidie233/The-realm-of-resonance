using System.Collections;
using System.Linq;
using NUnit.Framework;
using Resonance.Anomaly;
using Resonance.Core;
using Resonance.Domain.Anomaly;
using Resonance.Domain.Match;
using Resonance.Domain.Networking;
using Resonance.Multiplayer.Fusion;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using BotKillPolicy = Resonance.Foundation.BotKillPolicy;
using MatchMode = Resonance.Foundation.GameMode;

namespace Resonance.Tests.PlayMode
{
    public sealed partial class FusionSessionTests
    {
        [UnityTest]
        public IEnumerator GravityFacilityLoadedDuringAMatchReceivesCurrentResonance()
        {
            int index = SceneUtility.GetBuildIndexByScenePath("Assets/Scenes/Test.unity");
            var session = CreateSession();
            yield return VerifyOpen(session, new NetworkSessionOptions(null, NetworkSessionMode.Offline,
                1, index, localMultiPeer: true));
            var arena = FindArena(session.Runner);
            arena.ApplyResonance(ResonanceTrigger.Enemy, 2_500);

            var instance = new GameObject("Dynamic Gravity Facility");
            try
            {
                instance.SetActive(false);
                SceneManager.MoveGameObjectToScene(instance, arena.gameObject.scene);
                var facility = instance.AddComponent<GravityFacility>();
                facility.StartLimitPosition = Vector3.zero;
                facility.FinalLimitPosition = Vector3.up * 20;

                instance.SetActive(true);
                yield return WaitFor(() => Mathf.Approximately(instance.transform.position.y, 10),
                    "The enabled gravity facility did not receive the current resonance.");

                instance.SetActive(false);
                arena.ApplyResonance(ResonanceTrigger.Enemy, 2_500);
                yield return null;
                Assert.That(instance.transform.position.y, Is.EqualTo(10).Within(0.01f));

                instance.SetActive(true);
                yield return WaitFor(() => Mathf.Approximately(instance.transform.position.y, 20),
                    "The re-enabled gravity facility did not receive the latest resonance.");
            }
            finally
            {
                Object.Destroy(instance);
            }
        }

        [UnityTest]
        public IEnumerator ResonanceContributionsUseTeamRulesAndRetainFractions()
        {
            int index = SceneUtility.GetBuildIndexByScenePath("Assets/Scenes/Test.unity");
            var session = CreateSession();
            var rules = new MatchSessionRules(MatchMode.TeamMatch, 60, 0, 2, true);
            var config = ProjectConfigRoot.Instance;
            var flow = config.rules.flow;
            string previousNameFormat = flow.botTagFormat;
            flow.botTagFormat = "REGRESSION {0}";
            try
            {
                yield return VerifyOpen(session, new NetworkSessionOptions(null, NetworkSessionMode.Offline,
                    2, index, localMultiPeer: true, matchRules: rules));
                yield return WaitFor(() => FindArena(session.Runner)?.Bot != null, "The team bot did not spawn.");
            }
            finally
            {
                flow.botTagFormat = previousNameFormat;
            }

            var runner = session.Runner;
            var arena = FindArena(runner);
            yield return WaitFor(() => arena.CanFight && arena.Bot != null &&
                runner.TryGetPlayerObject(runner.LocalPlayer, out _), "The player and bot did not enter the team round.");
            var player = runner.GetPlayerObject(runner.LocalPlayer).GetComponent<FusionSandboxActor>();
            var bot = arena.Bot.GetComponent<FusionSandboxActor>();
            Assert.That(player.Team, Is.Not.EqualTo(bot.Team));
            Assert.That(bot.DisplayName, Does.StartWith("REGRESSION "));
            Assert.That(arena.FallDamageEnabled, Is.EqualTo(arena.Movement.fallDamage && config.fallDamageEnabled));
            Assert.That(arena.RemoteFootsteps, Is.EqualTo(config.syncRemoteFootsteps));

            int initial = arena.Resonance;
            arena.RecordWeaponDamage(player, bot, 5);
            Assert.That(arena.Resonance, Is.EqualTo(initial + 5));
            arena.RecordWeaponDamage(player, player, 5);
            Assert.That(arena.Resonance, Is.EqualTo(initial));

            arena.ApplyResonance(ResonanceTrigger.Enemy, 0.3f);
            Assert.That(arena.Resonance, Is.EqualTo(initial));
            arena.ApplyResonance(ResonanceTrigger.Enemy, 0.3f);
            Assert.That(arena.Resonance, Is.EqualTo(initial + 1));

            var surface = arena.gameObject.scene.GetRootGameObjects()
                .SelectMany(root => root.GetComponentsInChildren<FusionAnomalySurface>())
                .First(item => item.Trigger == ResonanceTrigger.Amplifier);
            surface.enabled = false;
            arena.HitAnomalySurface(surface, player, 5);
            Assert.That(arena.Resonance, Is.EqualTo(initial + 1));
            surface.enabled = true;
            arena.HitAnomalySurface(surface, player, 5);
            Assert.That(arena.Resonance, Is.EqualTo(initial + 11));

            var mode = config.gameModeTable.Single(item => item.gameMode == MatchMode.TeamMatch);
            var previousRespawn = mode.onDeath;
            var previousCredit = config.rules.flow.botKillCredit;
            mode.onDeath = GameModeSettings.OnDeath.SpawnAfterRoundFinish;
            config.rules.flow.botKillCredit = BotKillPolicy.OnlyAffectMatchScoreboard;
            try
            {
                int kills = player.Kills;
                int summaryKills = player.SummaryKills;
                int scoringKills = player.ScoringKills;
                int headshots = player.Headshots;
                int deaths = bot.Deaths;
                bot.TakeWeaponDamage(10000, player, player.transform.position, -1, headshot: true);
                Assert.That(bot.Health, Is.Zero);
                Assert.That(bot.RespawnSecondsRemaining, Is.EqualTo(-1));
                Assert.That(player.Kills, Is.EqualTo(kills + 1));
                Assert.That(player.SummaryKills, Is.EqualTo(summaryKills));
                Assert.That(player.ScoringKills, Is.EqualTo(scoringKills));
                Assert.That(player.Headshots, Is.EqualTo(headshots));
                bot.TakeWeaponDamage(10000, player, player.transform.position, -1);
                Assert.That(bot.Deaths, Is.EqualTo(deaths + 1));
                double afterDelay = runner.SimulationTime + config.respawnDelay + 0.25f;
                yield return WaitFor(() => runner.SimulationTime >= afterDelay, "The usual respawn delay did not elapse.");
                Assert.That(bot.Health, Is.Zero, "The bot should wait for the next round.");
            }
            finally
            {
                mode.onDeath = previousRespawn;
                config.rules.flow.botKillCredit = previousCredit;
            }
        }

        [UnityTest]
        public IEnumerator FusionMatchHonorsTheResonanceSwitch()
        {
            var config = ProjectConfigRoot.Instance.resonance;
            bool enabled = config.resonanceEnabled;
            config.resonanceEnabled = false;
            try
            {
                var session = CreateSession();
                yield return VerifyOpen(session, new NetworkSessionOptions(null, NetworkSessionMode.Offline,
                    1, sandboxSceneIndex, localMultiPeer: true));
                var arena = FindArena(session.Runner);
                arena.ApplyResonance(ResonanceTrigger.Enemy, 2_500);
                Assert.That(arena.Resonance, Is.Zero);
                Assert.That(arena.GravityScale, Is.EqualTo(1f));
                yield return Await(session.CloseAsync());
            }
            finally
            {
                config.resonanceEnabled = enabled;
            }
        }
    }
}
