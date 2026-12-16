using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using Fusion;
using Resonance.Core;
using Resonance.Anomaly;
using Resonance.Domain.Networking;
using Resonance.Domain.Actors;
using Resonance.Domain.Anomaly;
using Resonance.Multiplayer;
using VContainer;
using VContainer.Unity;
using Resonance.Domain.Match;
using MatchMode = Resonance.Foundation.GameMode;
using Resonance.Multiplayer.Fusion;
using Resonance.UI;
using TMPro;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Resonance.Tests.PlayMode
{
    public sealed partial class FusionSessionTests
    {
        private readonly List<INetworkSession> sessions = new List<INetworkSession>();
        private CancellationTokenSource timeout;
        private int sandboxSceneIndex;

        [SetUp]
        public void SetUp()
        {
            timeout = new CancellationTokenSource(TimeSpan.FromSeconds(80));
            sandboxSceneIndex = SceneUtility.GetBuildIndexByScenePath("Assets/Scenes/FusionSandbox.unity");
            Assert.That(sandboxSceneIndex, Is.GreaterThanOrEqualTo(0));
        }

        [UnityTest]
        public IEnumerator OfflineSessionCanBeOpenedAndReopened()
        {
            var session = CreateSession();
            var options = new NetworkSessionOptions(null, NetworkSessionMode.Offline, 1, sandboxSceneIndex, localMultiPeer: true);
            yield return VerifyOpen(session, options);
            Assert.That(session.IsAuthority, Is.True);
            var duplicate = session.OpenAsync(options, timeout.Token);
            yield return WaitFor(() => duplicate.IsCompleted, "An attempted duplicate open did not finish.");
            Assert.That(duplicate.Exception?.InnerException, Is.TypeOf<InvalidOperationException>());
            Assert.That(session.IsOpen, Is.True);
            yield return Await(session.CloseAsync());
            Assert.That(session.IsOpen, Is.False);
            yield return VerifyOpen(session, options);
        }

        [UnityTest]
        public IEnumerator MatchScopeOwnsMapContentActorAndHud()
        {
            var root = RuntimeScope.Root;
            var session = root.Container.Resolve<INetworkSession>();
            var scoped = session as ScopedFusionNetworkSession;
            Assert.That(scoped, Is.Not.Null);
            sessions.Add(session);

            int index = SceneUtility.GetBuildIndexByScenePath("Assets/Scenes/Test.unity");
            yield return VerifyOpen(session, new NetworkSessionOptions(null, NetworkSessionMode.Offline,
                1, index, localMultiPeer: true));
            var guid = ProjectConfigRoot.Instance.groundFireConfig.fireVisualReference.AssetGUID;
            var match = UnityEngine.Object.FindObjectsOfType<LifetimeScope>()
                .Single(scope => scope.name == "Fusion MatchScope");
            var assets = match.Container.Resolve<AssetPreloader>();
            Assert.That(assets.FindPrefab(guid), Is.Not.Null);
            var hudGuid = ProjectConfigRoot.Instance.matchContent.HudPrefab.AssetGUID;
            Assert.That(scoped.HudPrefab, Is.SameAs(assets.FindPrefab(hudGuid)));
            Assert.That(scoped.HudPrefab, Is.Not.Null);
            var batches = ProjectConfigRoot.Instance.matchContent.Configurations;
            var resonanceGuid = batches.Select(reference => reference.AssetGUID)
                .Single(assetGuid => assets.FindAsset<ResonanceConfig>(assetGuid) != null);
            Assert.That(scoped.Hud != null, Is.True);
            yield return WaitFor(() => UnityEngine.Object.FindObjectsOfType<LifetimeScope>()
                .Any(scope => scope.name == "ActorScope"), "A Fusion actor had no child scope.");
            yield return WaitFor(() => UnityEngine.Object.FindObjectsOfType<FusionSandboxActor>()
                .Any(actor => actor.GetComponentInChildren<Animator>(true)?.runtimeAnimatorController != null),
                "A Fusion actor did not instantiate its authored model and animator.");

            var arena = FindArena(scoped.Runner);
            var lateFacility = new GameObject("Late Gravity Facility");
            lateFacility.SetActive(false);
            SceneManager.MoveGameObjectToScene(lateFacility, arena.gameObject.scene);
            var facility = lateFacility.AddComponent<GravityFacility>();
            var expected = new Vector3(10, 50, 10);
            facility.StartLimitPosition = expected;
            facility.FinalLimitPosition = expected;
            lateFacility.SetActive(true);
            yield return WaitFor(() => facility.transform.position == expected,
                "An enabled gravity facility did not receive the current resonance.");
            facility.enabled = false;
            facility.transform.position = Vector3.zero;
            yield return null;
            Assert.That(facility.transform.position, Is.EqualTo(Vector3.zero));
            facility.enabled = true;
            yield return WaitFor(() => facility.transform.position == expected,
                "A reenabled facility did not register again.");

            yield return Await(session.CloseAsync());
            Assert.That(scoped.Hud == null, Is.True);
            Assert.That(session.IsOpen, Is.False);
            Assert.That(assets.FindPrefab(guid), Is.Null);
            Assert.That(assets.FindPrefab(hudGuid), Is.Null);
            Assert.That(assets.FindAsset<ResonanceConfig>(resonanceGuid), Is.Null);
        }

        [UnityTest]
        public IEnumerator OfflineSessionAdoptsAMapAlreadyOpenInTheEditor()
        {
            int index = SceneUtility.GetBuildIndexByScenePath("Assets/Scenes/Test.unity");
            yield return SceneManager.LoadSceneAsync(index, LoadSceneMode.Additive);
            var openMap = SceneManager.GetSceneByBuildIndex(index);
            var session = CreateSession();
            yield return VerifyOpen(session, new NetworkSessionOptions(null, NetworkSessionMode.Offline, 1, index));
            var runner = session.Runner;
            yield return WaitFor(() => runner.TryGetPlayerObject(runner.LocalPlayer, out _),
                "Opening the map directly did not spawn a Fusion actor.");
            Assert.That(FindArena(runner).gameObject.scene, Is.EqualTo(openMap));
            Assert.That(openMap.GetRootGameObjects().SelectMany(root =>
                root.GetComponentsInChildren<FusionSandboxArena>(true)), Is.EqualTo(new[] { FindArena(runner) }));

            var hud = FusionMatchHudSource.Attach(openMap, session);
            FusionSandboxReturn.Watch(session, hud);
            var config = ProjectConfigRoot.Instance;
            var teamBackgrounds = hud.GetComponentsInChildren<Image>(true)
                .Where(image => image.transform.parent.parent?.name == "RoomScoreTDM").ToArray();
            var teamOneBackground = teamBackgrounds.Single(image => image.name == "Team1");
            var teamTwoBackground = teamBackgrounds.Single(image => image.name == "Team2");
            Assert.That(teamOneBackground.color, Is.EqualTo(config.Team1Color), "Team 1 is missing its scoreboard color.");
            Assert.That(teamTwoBackground.color, Is.EqualTo(config.Team2Color), "Team 2 is missing its scoreboard color.");
            var flagGraphics = hud.GetComponentsInChildren<Graphic>(true)
                .Where(graphic => graphic.transform.parent?.parent?.parent?.name == "RoomScoreCTF").ToArray();
            Assert.That(flagGraphics.Select(graphic => graphic.color),
                Is.EquivalentTo(new[] { config.Team1Color, config.Team1Color, config.Team2Color, config.Team2Color }));

            hud.PauseMenu.SetOpen(true);
            var buttons = hud.GetComponentsInChildren<Button>(true);
            buttons.Single(button => button.name == "Settings" && button.gameObject.activeInHierarchy).onClick.Invoke();
            var settings = hud.GetComponentInChildren<SettingsManager>();
            Assert.That(settings, Is.Not.Null, "The pause menu settings page has no active settings controller.");
            Assert.That(settings.windows[settings.defaultWindow].Window.activeInHierarchy, Is.True);
            foreach (string name in new[] { "基本", "画面", "音频", "控制" })
            {
                var tab = settings.windows.Single(window => window.Window.name == name);
                if (tab.button.interactable) tab.button.onClick.Invoke();
                yield return null;
                Assert.That(tab.Window.activeInHierarchy, Is.True, $"The {name} tab did not open.");
                Assert.That(settings.titleText.text, Is.EqualTo(name));
                if (name == "音频") VerifyVolumeSetting(settings);
            }
            Assert.That(settings.GetComponentInChildren<InputUI>().GetComponentsInChildren<InputBindingUI>().Length,
                Is.GreaterThan(0), "The controls page did not populate its key bindings.");

            var leave = buttons.Single(button => button.name == "Leave Room Button");
            var confirmation = hud.GetComponentsInChildren<ConfirmationWindow>(true)
                .Single(window => window.name == "Leave Confirmation");
            leave.onClick.Invoke();
            Assert.That(confirmation.content.activeInHierarchy, Is.True, "The leave confirmation is hidden.");
            Assert.That(confirmation.content.GetComponentsInChildren<TMP_Text>().Any(label =>
                label.text == GameTexts.LeaveMatchWarning), Is.True);
            confirmation.content.GetComponentsInChildren<Button>().Single(button => button.name == "Cancel").onClick.Invoke();
            Assert.That(confirmation.content.activeInHierarchy, Is.False);
            Assert.That(session.IsOpen, Is.True);
            leave.onClick.Invoke();
            confirmation.content.GetComponentsInChildren<Button>().Single(button => button.name == "Confirm").onClick.Invoke();
            yield return WaitFor(() => !session.IsOpen && SceneManager.GetActiveScene().name == "MainMenu",
                "Confirming leave did not return to the main menu.");
            Assert.That(openMap.isLoaded, Is.False);
        }

        private static void VerifyVolumeSetting(SettingsManager settings)
        {
            var slider = settings.GetComponentsInChildren<SingleSettingsSlider>()
                .Single(control => control.SettingKeyName == "音量").slider;
            var volume = settings.Profile.settingValues.Single(setting => setting.Name == "音量");
            string previousValue = volume.Value;
            bool hadSavedValue = PlayerPrefs.HasKey(volume.SettingKey);
            string previousSaved = PlayerPrefs.GetString(volume.SettingKey);
            float previousVolume = AudioListener.volume;
            try
            {
                float selected = Mathf.Approximately(slider.value, slider.minValue) ? slider.maxValue : slider.minValue;
                slider.value = selected;
                settings.GetComponentsInChildren<Button>().Single(button => button.name == "APPLY").onClick.Invoke();
                Assert.That(AudioListener.volume, Is.EqualTo(selected).Within(0.001f));
            }
            finally
            {
                volume.Value = previousValue;
                if (hadSavedValue) PlayerPrefs.SetString(volume.SettingKey, previousSaved);
                else PlayerPrefs.DeleteKey(volume.SettingKey);
                AudioListener.volume = previousVolume;
            }
        }

        [UnityTest]
        public IEnumerator TestMapSpawnsFusionActors() => VerifyAuthoredMap("Test");

        [UnityTest]
        public IEnumerator OldQuarterSpawnsFusionActors() => VerifyAuthoredMap("OldQuarter");

        [UnityTest]
        public IEnumerator PlayerStaysSupportedAtANarrowFloorSeam() => VerifyFloorLanding(fastFall: false);

        [UnityTest]
        public IEnumerator PlayerCannotTunnelThroughTheFloorDuringAFastFall() => VerifyFloorLanding(fastFall: true);

        private IEnumerator VerifyFloorLanding(bool fastFall)
        {
            int index = SceneUtility.GetBuildIndexByScenePath("Assets/Scenes/OldQuarter.unity");
            var session = CreateSession();
            var rules = new MatchSessionRules(MatchMode.FreeMatch, 60, 0, 1, false);
            yield return VerifyOpen(session, new NetworkSessionOptions(null, NetworkSessionMode.Offline,
                1, index, localMultiPeer: true, matchRules: rules));
            var runner = session.Runner;
            yield return WaitFor(() => runner.TryGetPlayerObject(runner.LocalPlayer, out _),
                "The road seam trial did not spawn its player.");
            var arena = FindArena(runner);
            arena.InputSource = () => default;
            var player = runner.GetPlayerObject(runner.LocalPlayer).GetComponent<FusionSandboxActor>();
            var platform = new GameObject("Floor seam trial");
            SceneManager.MoveGameObjectToScene(platform, arena.gameObject.scene);
            platform.transform.position = new Vector3(-34f, 30f, -15f);
            try
            {
                const float slabWidth = 3f;
                const float gap = 0.12f;
                foreach (float side in new[] { -1f, 1f })
                {
                    var slab = platform.AddComponent<BoxCollider>();
                    slab.size = new Vector3(slabWidth, 0.5f, 4f);
                    slab.center = new Vector3(side * (slabWidth + gap) * 0.5f, -slab.size.y * 0.5f, 0);
                }
                Physics.SyncTransforms();
                var landing = platform.transform.position + Vector3.up * player.BodyHalfHeight;
                float drop = 0.2f;
                double duration = 0.65f;
                if (fastFall)
                {
                    landing += Vector3.right;
                    float distancePerTickSquared = 18f * runner.DeltaTime * runner.DeltaTime;
                    int fallTicks = Mathf.CeilToInt(2f / distancePerTickSquared);
                    drop += distancePerTickSquared * fallTicks * (fallTicks + 1) * 0.5f;
                    duration += fallTicks * runner.DeltaTime;
                }
                player.GetComponent<NetworkTransform>().Teleport(landing + Vector3.up * drop);
                double end = runner.SimulationTime + duration;
                while (runner.SimulationTime < end)
                {
                    Assert.That(player.transform.position.y, Is.GreaterThanOrEqualTo(landing.y - 0.05f),
                        "The player fell below the adjacent road surfaces.");
                    yield return null;
                }
                Assert.That(player.MovementMode, Is.EqualTo(LocomotionMode.Grounded));
                Assert.That(player.transform.position.y, Is.EqualTo(landing.y).Within(0.05f));
            }
            finally
            {
                UnityEngine.Object.Destroy(platform);
            }
        }

        [UnityTest]
        public IEnumerator BotAimsAtVisibleTargetInsteadOfItsBodyHeading()
        {
            int index = SceneUtility.GetBuildIndexByScenePath("Assets/Scenes/OldQuarter.unity");
            var config = ProjectConfigRoot.Instance;
            var robots = config.robotConfig;
            float walkSpeed = robots.botWalkSpeed;
            var accuracy = robots.weaponAccuracy;
            int spawnProtection = config.rules.flow.spawnShieldTime;
            var session = CreateSession();
            GameObject barrier = null;
            try
            {
                robots.botWalkSpeed = 0f;
                robots.weaponAccuracy = Resonance.Foundation.AIBotWeaponSpread.Pro;
                config.rules.flow.spawnShieldTime = 0;
                var rules = new MatchSessionRules(MatchMode.FreeMatch, 60, 0, 1, true);
                yield return VerifyOpen(session, new NetworkSessionOptions(null, NetworkSessionMode.Offline,
                    2, index, localMultiPeer: true, matchRules: rules));

                var runner = session.Runner;
                FusionSandboxArena arena = null;
                yield return WaitFor(() =>
                {
                    arena = FindArena(runner);
                    return arena != null && arena.CanFight && arena.Bot != null &&
                        runner.TryGetPlayerObject(runner.LocalPlayer, out _);
                }, "The bot trial did not start.");
                arena.InputSource = () => default;
                var player = runner.GetPlayerObject(runner.LocalPlayer).GetComponent<FusionSandboxActor>();
                var bot = arena.Bot.GetComponent<FusionSandboxActor>();
                Assert.That(FindClearMapLane(arena, runner, out var start, out var direction), Is.True);
                var reverse = Quaternion.LookRotation(-direction);
                barrier = new GameObject("Bot sight barrier");
                SceneManager.MoveGameObjectToScene(barrier, arena.gameObject.scene);
                barrier.transform.SetPositionAndRotation(start + direction * 2.5f + Vector3.up, Quaternion.LookRotation(direction));
                var wall = barrier.AddComponent<BoxCollider>();
                wall.size = new Vector3(6f, 4f, 0.2f);

                bot.ResetForRound();
                player.ResetForRound();
                bot.GetComponent<NetworkTransform>().Teleport(start, reverse);
                player.GetComponent<NetworkTransform>().Teleport(start + direction * 5f);
                Physics.SyncTransforms();
                int shots = bot.WeaponShots;
                int hits = player.HealthHits;
                double hiddenUntil = runner.SimulationTime + 0.3f;
                yield return WaitFor(() => runner.SimulationTime >= hiddenUntil, "The occlusion trial did not advance.");
                Assert.That(bot.WeaponShots, Is.EqualTo(shots), "The bot fired through the wall.");

                barrier.transform.position = start + direction * 0.45f + Vector3.up;
                bot.GetComponent<NetworkTransform>().Teleport(start,
                    Quaternion.LookRotation(Vector3.Cross(Vector3.up, direction)));
                Physics.SyncTransforms();
                Assert.That(Vector3.Dot(bot.BotMuzzlePosition - start, direction), Is.GreaterThan(0.55f));
                double wallCheckEnds = runner.SimulationTime + 0.15f;
                yield return WaitFor(() => runner.SimulationTime >= wallCheckEnds, "The close wall trial did not advance.");
                Assert.That(bot.WeaponShots, Is.EqualTo(shots), "The bot fired when its muzzle clipped through the wall.");

                wall.enabled = false;
                bot.GetComponent<NetworkTransform>().Teleport(start, reverse);
                Physics.SyncTransforms();
                yield return WaitFor(() => bot.WeaponShots > shots, "The bot did not fire at the exposed close target.");
                double flightEnds = runner.SimulationTime + 0.07f;
                yield return WaitFor(() => runner.SimulationTime >= flightEnds, "The first bot shot did not travel.");
                Assert.That(player.HealthHits, Is.GreaterThan(hits), "The close shot followed the bot's body heading instead of its target.");
            }
            finally
            {
                UnityEngine.Object.Destroy(barrier);
                robots.botWalkSpeed = walkSpeed;
                robots.weaponAccuracy = accuracy;
                config.rules.flow.spawnShieldTime = spawnProtection;
            }
        }

        [UnityTest]
        public IEnumerator BotKeepsMovingWhenItsAssignedCoverIsUnreachable()
        {
            const string scene = "OldQuarter";
            int index = SceneUtility.GetBuildIndexByScenePath($"Assets/Scenes/{scene}.unity");
            var config = ProjectConfigRoot.Instance;
            var robots = config.robotConfig;
            var originalMaps = robots.coverMaps;
            float originalClose = robots.botCloseRange;
            float originalCooldown = robots.coverCooldown;
            int originalProtection = config.rules.flow.spawnShieldTime;
            var maps = originalMaps.ToArray();
            int mapIndex = Array.FindIndex(maps, cover => cover.scene == scene);
            maps[mapIndex].spots = new[]
            {
                new RobotConfig.CoverSpot { position = Vector3.up * 3000f, neighbors = Array.Empty<int>() }
            };
            maps[mapIndex].maxDistance = 5000f;
            maps[mapIndex].usageTime = 0f;
            robots.coverMaps = maps;
            robots.botCloseRange = 1f;
            robots.coverCooldown = 0f;
            config.rules.flow.spawnShieldTime = 10;
            try
            {
                var session = CreateSession();
                var rules = new MatchSessionRules(MatchMode.FreeMatch, 60, 0, 1, true);
                yield return VerifyOpen(session, new NetworkSessionOptions(null, NetworkSessionMode.Offline,
                    2, index, localMultiPeer: true, matchRules: rules));
                var runner = session.Runner;
                FusionSandboxArena arena = null;
                yield return WaitFor(() =>
                {
                    arena = FindArena(runner);
                    return arena != null && arena.CanFight && arena.Bot != null &&
                        runner.TryGetPlayerObject(runner.LocalPlayer, out _);
                }, "The bot trial did not start.");
                arena.InputSource = () => default;
                var player = runner.GetPlayerObject(runner.LocalPlayer).GetComponent<FusionSandboxActor>();
                var bot = arena.Bot.GetComponent<FusionSandboxActor>();
                Assert.That(FindClearMapLane(arena, runner, out var start, out var direction), Is.True);

                bot.ResetForRound();
                player.ResetForRound();
                bot.GetComponent<NetworkTransform>().Teleport(start, Quaternion.LookRotation(direction));
                player.GetComponent<NetworkTransform>().Teleport(start + direction * 5f);
                double movementDeadline = runner.SimulationTime + 2f;
                yield return WaitFor(() => Vector3.Dot(bot.transform.position - start, direction) > 1f ||
                    runner.SimulationTime >= movementDeadline, "The navigation trial did not advance.");
                Assert.That(Vector3.Dot(bot.transform.position - start, direction), Is.GreaterThan(1f),
                    "The bot stopped moving when it chose an unreachable cover point.");
            }
            finally
            {
                robots.coverMaps = originalMaps;
                robots.botCloseRange = originalClose;
                robots.coverCooldown = originalCooldown;
                config.rules.flow.spawnShieldTime = originalProtection;
            }
        }

        [Test]
        public void PelletSpreadIsReproducibleForTheSameShot()
        {
            const float limit = 18f;
            var first = new NetworkRNG(73);
            var replay = new NetworkRNG(73);
            for (int index = 0; index < 8; index++)
            {
                var spread = FusionWeaponBallistics.NextSpread(ref first, limit);
                Assert.That(spread, Is.EqualTo(FusionWeaponBallistics.NextSpread(ref replay, limit)));
                Assert.That(Mathf.Abs(spread.x), Is.LessThanOrEqualTo(limit));
                Assert.That(Mathf.Abs(spread.y), Is.LessThanOrEqualTo(limit));
            }
        }

        [UnityTest]
        public IEnumerator AuthoredLoadoutPreservesAmmunitionAcrossWeaponSwitch()
        {
            int index = SceneUtility.GetBuildIndexByScenePath("Assets/Scenes/Test.unity");
            var session = CreateSession();
            var rules = new MatchSessionRules(MatchMode.FreeMatch, 60, 0, 1, false);
            yield return VerifyOpen(session, new NetworkSessionOptions(null, NetworkSessionMode.Offline, 1,
                index, localMultiPeer: true, matchRules: rules));

            var runner = session.Runner;
            FusionSandboxArena arena = null;
            yield return WaitFor(() =>
            {
                arena = FindArena(runner);
                return arena != null && arena.CanFight && runner.TryGetPlayerObject(runner.LocalPlayer, out _);
            }, "The map did not spawn the local actor.");
            var actor = runner.GetPlayerObject(runner.LocalPlayer).GetComponent<FusionSandboxActor>();
            var rifle = actor.CurrentWeapon;
            int rifleAmmo = actor.Magazine;

            arena.InputSource = () => new FusionSandboxInput { WeaponSlot = 2 };
            yield return WaitFor(() => actor.WeaponSlot == 1, "The configured sidearm was not equipped.");
            var sidearm = actor.CurrentWeapon;
            Assert.That(sidearm, Is.Not.SameAs(rifle));
            int rounds = actor.Magazine;
            int shots = actor.WeaponShots;

            arena.InputSource = () => default;
            yield return new WaitForSeconds(0.35f);
            arena.InputSource = () => new FusionSandboxInput { Fire = true, Aim = Vector2.up };
            yield return WaitFor(() => actor.Magazine == rounds - 1 && actor.WeaponShots == shots + 1,
                "Firing did not consume a round and replicate a shot.");

            arena.InputSource = () => new FusionSandboxInput { WeaponSlot = 1 };
            yield return WaitFor(() => actor.WeaponSlot == 0 && actor.Magazine == rifleAmmo,
                "Returning to the rifle did not restore its magazine.");
            arena.InputSource = () => new FusionSandboxInput { WeaponSlot = 2 };
            yield return WaitFor(() => actor.WeaponSlot == 1 && actor.Magazine == rounds - 1,
                "Changing weapons reset the sidearm ammunition.");

            int reserve = actor.Reserve;
            arena.InputSource = () => new FusionSandboxInput { Reload = true };
            yield return WaitFor(() => actor.IsReloading, "Reloading did not start on the simulation tick.");
            arena.InputSource = () => default;
            yield return WaitFor(() => !actor.IsReloading && actor.Magazine == rounds && actor.Reserve == reserve - 1,
                "Reloading did not transfer one reserve round into the sidearm.");
        }

        [UnityTest]
        public IEnumerator AuthoredMapAppliesAllSixMovementModesToThePlayer()
        {
            int buildIndex = SceneUtility.GetBuildIndexByScenePath("Assets/Scenes/Test.unity");
            var session = CreateSession();
            var rules = new MatchSessionRules(MatchMode.FreeMatch, 60, 0, 1, false);
            yield return VerifyOpen(session, new NetworkSessionOptions(null, NetworkSessionMode.Offline, 1,
                buildIndex, localMultiPeer: true, matchRules: rules));

            var runner = session.Runner;
            FusionSandboxArena arena = null;
            yield return WaitFor(() =>
            {
                arena = FindArena(runner);
                return arena != null && runner.TryGetPlayerObject(runner.LocalPlayer, out _);
            }, "The map did not spawn the local actor.");

            Assert.That(FindClearMapLane(arena, runner, out var start, out var direction), Is.True);
            var actor = runner.GetPlayerObject(runner.LocalPlayer).GetComponent<FusionSandboxActor>();
            actor.GetComponent<NetworkTransform>().Teleport(start);
            arena.InputSource = () => default;
            yield return WaitFor(() => actor.MovementMode == LocomotionMode.Grounded &&
                Vector3.Distance(actor.transform.position, start) < 0.04f, "The actor did not settle at the test position.");

            var forward = new Vector2(direction.x, direction.z);
            var physics = runner.GetPhysicsScene();
            Assert.That(physics.Raycast(start, Vector3.down, out var floor, 2f, arena.WorldCollision), Is.True);
            float stepHeight = arena.Movement.stepOffset * 0.75f;
            var step = GameObject.CreatePrimitive(PrimitiveType.Cube);
            try
            {
                SceneManager.MoveGameObjectToScene(step, arena.gameObject.scene);
                step.layer = floor.collider.gameObject.layer;
                step.transform.localScale = new Vector3(1.4f, stepHeight, 1.1f);
                step.transform.SetPositionAndRotation(floor.point + direction * 1.15f + Vector3.up * (stepHeight * 0.5f),
                    Quaternion.LookRotation(direction));
                Physics.SyncTransforms();
                arena.InputSource = () => new FusionSandboxInput { Move = forward * 0.5f, Aim = forward };
                yield return WaitFor(() => Vector3.Dot(actor.transform.position - start, direction) > 0.7f &&
                    actor.transform.position.y > start.y + stepHeight * 0.8f, "The actor did not climb the step.");
            }
            finally
            {
                UnityEngine.Object.Destroy(step);
            }
            actor.GetComponent<NetworkTransform>().Teleport(start);
            arena.InputSource = () => default;
            yield return WaitFor(() => actor.MovementMode == LocomotionMode.Grounded &&
                Vector3.Distance(actor.transform.position, start) < 0.04f, "The actor did not return to the test position.");

            arena.InputSource = () => new FusionSandboxInput { Crouch = true };
            float crouchedY = start.y - arena.Movement.standingHeight + arena.Movement.crouchHeight;
            yield return WaitFor(() => actor.MovementMode == LocomotionMode.Crouch &&
                Mathf.Abs(actor.transform.position.y - crouchedY) < 0.04f, "Crouch did not lower the actor.");

            arena.InputSource = () => default;
            yield return WaitFor(() => actor.MovementMode == LocomotionMode.Grounded &&
                Mathf.Abs(actor.transform.position.y - start.y) < 0.04f, "The actor did not stand again.");
            arena.InputSource = () => new FusionSandboxInput { Move = forward, Aim = forward, Sprint = true, Crouch = true };
            yield return WaitFor(() => actor.MovementMode == LocomotionMode.Slide, "Sprint and crouch did not trigger a slide.");
            var slideStart = actor.transform.position;
            yield return WaitFor(() => Vector3.Dot(actor.transform.position - slideStart, direction) > 1,
                "The slide did not advance the actor.");

            arena.InputSource = () => default;
            yield return WaitFor(() => actor.MovementMode == LocomotionMode.Grounded, "The slide did not end.");
            var networkTransform = actor.GetComponent<NetworkTransform>();
            networkTransform.Teleport(start);
            arena.InputSource = () => new FusionSandboxInput { Jump = true };
            yield return WaitFor(() => actor.MovementMode == LocomotionMode.Airborne &&
                actor.transform.position.y > start.y + 0.1f, "Jumping did not lift the actor off the ground.");

            arena.InputSource = () => default;
            yield return WaitFor(() => actor.MovementMode == LocomotionMode.Grounded, "The actor did not land.");
            arena.ApplyResonance(ResonanceTrigger.Enemy, 100);
            Assert.That(arena.GravityScale, Is.LessThan(1f), "Positive resonance did not reduce gravity.");
            arena.InputSource = () => new FusionSandboxInput { Jump = true };
            yield return WaitFor(() => actor.MovementMode == LocomotionMode.LowGravity &&
                actor.transform.position.y > start.y + 0.1f, "Jumping under reduced gravity did not enter LowGravity.");

            var ladder = arena.GetLadder(0);
            networkTransform.Teleport(ladder.bottom.bounds.center);
            arena.InputSource = () => new FusionSandboxInput { Climb = 1 };
            yield return WaitFor(() => actor.MovementMode == LocomotionMode.Ladder,
                "Climb input at the authored ladder did not attach the actor.");
            float attachedY = actor.transform.position.y;
            yield return WaitFor(() => actor.transform.position.y > attachedY + 0.75f,
                "Climb input did not move the actor along the ladder.");
            yield return WaitFor(() => arena.CanFight, "The match did not start before checking ladder weapon input.");
            int shots = actor.WeaponShots;
            arena.InputSource = () => new FusionSandboxInput { Fire = true };
            yield return new WaitForSeconds(0.45f);
            Assert.That(actor.WeaponShots, Is.EqualTo(shots), "The authored ladder should block weapon fire.");
            float jumpStart = actor.transform.position.y;
            arena.InputSource = () => new FusionSandboxInput { Jump = true };
            yield return WaitFor(() => actor.MovementMode != LocomotionMode.Ladder,
                "Jumping did not detach the actor from the ladder.");
            Assert.That(actor.transform.position.y, Is.GreaterThan(jumpStart), "Jumping should lift the actor from the current rung.");
        }

        [UnityTest]
        public IEnumerator CaptureMatchAwardsPointAndResonance()
        {
            int index = SceneUtility.GetBuildIndexByScenePath("Assets/Scenes/Test.unity");
            var session = CreateSession();
            var rules = new MatchSessionRules(MatchMode.CaptureMatch, 60, 1, 1, false);
            var options = new NetworkSessionOptions(null, NetworkSessionMode.Offline, 1, index,
                localMultiPeer: true, matchRules: rules);
            yield return VerifyOpen(session, options);

            var runner = session.Runner;
            FusionSandboxArena arena = null;
            yield return WaitFor(() =>
            {
                arena = FindArena(runner);
                return arena != null && arena.CanFight && runner.TryGetPlayerObject(runner.LocalPlayer, out _);
            }, "The capture round did not start.");

            var actor = runner.GetPlayerObject(runner.LocalPlayer).GetComponent<NetworkTransform>();
            actor.Teleport(arena.FlagBase(2) + Vector3.up * 0.85f);
            yield return WaitFor(() => arena.TeamTwoFlag.Carrier == runner.LocalPlayer,
                "The player did not take the opposing flag.");
            actor.Teleport(arena.FlagBase(1) + Vector3.up * 0.85f);
            yield return WaitFor(() => arena.IsRoundFinished && arena.TeamOneScore == 1,
                "Capturing the flag did not finish the round at the configured goal.");

            Assert.That(arena.WinningTeam, Is.EqualTo(1));
            Assert.That(arena.Resonance, Is.GreaterThan(0));
        }

        private IEnumerator VerifyAuthoredMap(string sceneName)
        {
            int buildIndex = SceneUtility.GetBuildIndexByScenePath($"Assets/Scenes/{sceneName}.unity");
            Assert.That(buildIndex, Is.GreaterThanOrEqualTo(0));
            var session = CreateSession();
            var options = new NetworkSessionOptions(null, NetworkSessionMode.Offline, 2, buildIndex,
                localMultiPeer: true);
            yield return VerifyOpen(session, options);
            var runner = session.Runner;
            FusionSandboxArena arena = null;
            yield return WaitFor(() =>
            {
                arena = FindArena(runner);
                return arena != null && arena.Bot != null && runner.TryGetPlayerObject(runner.LocalPlayer, out _);
            }, $"Fusion could not spawn a player and bot in {sceneName}.");

            Assert.That(arena.UsesMap, Is.True);
            var player = runner.GetPlayerObject(runner.LocalPlayer);
            Assert.That(Vector3.Distance(player.transform.position, arena.Bot.transform.position), Is.GreaterThan(0.5f));
            Assert.That(UnityEngine.Object.FindObjectsOfType<FusionSandboxArena>()
                .Single(candidate => candidate.gameObject.scene == arena.gameObject.scene), Is.SameAs(arena));
        }

        private static FusionSandboxArena FindArena(NetworkRunner runner) =>
            UnityEngine.Object.FindObjectsOfType<FusionSandboxArena>().FirstOrDefault(arena => arena.Runner == runner);

        private static IEnumerator WaitFor(Func<bool> condition, string failure)
        {
            var deadline = Time.realtimeSinceStartup + 10;
            while (!condition() && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.That(condition(), Is.True, failure);
        }

        [UnityTearDown]
        public IEnumerator CloseSessions()
        {
            timeout.Cancel();
            yield return Await(Task.WhenAll(sessions.AsEnumerable().Reverse().Select(session => session.CloseAsync())));
            sessions.Clear();
            timeout.Dispose();
        }

        private ScopedFusionNetworkSession CreateSession()
        {
            var session = new ScopedFusionNetworkSession(RuntimeScope.Root);
            sessions.Add(session);
            return session;
        }

        private IEnumerator VerifyOpen(INetworkSession session, NetworkSessionOptions options)
        {
            var open = session.OpenAsync(options, timeout.Token);
            yield return Await(open);
            Assert.That(open.Result.Succeeded, Is.True, open.Result.Failure);
            Assert.That(session.IsOpen, Is.True);
        }

        private static IEnumerator Await(Task operation)
        {
            var deadline = Time.realtimeSinceStartup + 85;
            while (!operation.IsCompleted && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.That(operation.IsCompleted, Is.True, "Fusion operation did not finish.");
            operation.GetAwaiter().GetResult();
        }
    }
}
