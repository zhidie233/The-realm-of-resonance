using System;
using System.Collections;
using System.Linq;
using System.Threading.Tasks;
using Fusion;
using NUnit.Framework;
using Resonance.Domain.Networking;
using Resonance.Domain.Anomaly;
using Resonance.Domain.Match;
using Resonance.Multiplayer;
using Resonance.Multiplayer.Fusion;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Resonance.Tests.PlayMode
{
    public sealed partial class FusionSessionTests
    {
        [UnityTest, Explicit("Uses the configured Photon Cloud application.")]
        public IEnumerator PublicMatchAppearsInTheFusionRoomDirectory()
        {
            var name = "resonance-directory-check-" + Guid.NewGuid().ToString("N");
            var creator = CreateSession();
            var rules = new MatchSessionRules(Resonance.Foundation.GameMode.FreeMatch, 60, 0, 1, false);
            var options = new NetworkSessionOptions(name, NetworkSessionMode.Host, 4, sandboxSceneIndex,
                region: "us", matchRules: rules, isPublic: true, waitInReadyRoom: true);
            yield return VerifyOpen(creator, options);

            var directory = new FusionRoomDirectory();
            var list = directory.ListAsync("us", timeout.Token);
            yield return Await(list);
            Assert.That(list.Result.Any(entry => entry.Name == name && entry.Capacity == 4), Is.True);

            var client = CreateSession();
            yield return VerifyOpen(client, new NetworkSessionOptions(name, NetworkSessionMode.Client, 4,
                region: creator.Region, waitInReadyRoom: true));
            var room = client.ReadyRoom;
            yield return WaitFor(() => room.LocalJoined && creator.ReadyRoom.LocalJoined,
                "Both players must enter the ready room before transferring the host.");
            creator.ReadyRoom.Join("Host");
            room.Join("Observer");
            yield return WaitFor(() => room.Players.Any(player => player.Nickname == "Observer"),
                "The client's ready-room entry did not replicate.");
            room.ToggleReady();
            yield return WaitFor(() => room.LocalSelection is { IsReady: true } &&
                room.Players.Any(player => player.Nickname == "Observer" && player.IsReady),
                "The client's ready state did not replicate.");
            room.JoinAsSpectator();
            yield return WaitFor(() => room.Players.Any(player =>
                player.Nickname == "Observer" && player.Team == Resonance.Foundation.Team.None),
                "The client's spectator selection did not replicate.");

            yield return Await(creator.CloseAsync());
            yield return WaitFor(() => client.IsOpen && client.IsAuthority && client.ReadyRoom != room &&
                client.ReadyRoom.IsWaiting && client.ReadyRoom.Players.Any(player => player.IsHost && player.IsReady &&
                    player.Nickname == "Observer" && player.Team == Resonance.Foundation.Team.None),
                "The ready room did not retain the new host's ready and spectator selections.");
        }

        [UnityTest, Explicit("Uses the configured Photon Cloud application.")]
        public IEnumerator ThreeClientsJoinHostWithSimulated150MillisecondDelay() =>
            VerifyCloudMatch(sandboxSceneIndex, checkCombat: true);

        [UnityTest, Explicit("Uses the configured Photon Cloud application.")]
        public IEnumerator ThreeClientsJoinTestMapWithSimulated150MillisecondDelay()
        {
            int buildIndex = SceneUtility.GetBuildIndexByScenePath("Assets/Scenes/Test.unity");
            Assert.That(buildIndex, Is.GreaterThanOrEqualTo(0));
            return VerifyCloudMatch(buildIndex, checkCombat: false);
        }

        private IEnumerator VerifyCloudMatch(int buildIndex, bool checkCombat)
        {
            const int players = 4;
            const int simulatedDelay = 150;
            var name = "resonance-regression-" + Guid.NewGuid().ToString("N");
            MatchSessionRules? rules = checkCombat ? null :
                new MatchSessionRules(Resonance.Foundation.GameMode.FreeMatch, 300, 0, players, withBots: false);
            var host = CreateSession();
            yield return VerifyOpen(host, new NetworkSessionOptions(name, NetworkSessionMode.Host,
                players, buildIndex, localMultiPeer: true, simulatedDelayMilliseconds: simulatedDelay, region: "us",
                matchRules: rules));
            Assert.That(host.IsAuthority, Is.True);

            var clients = new[] { CreateSession(), CreateSession(), CreateSession() };
            var options = new NetworkSessionOptions(name, NetworkSessionMode.Client,
                players, buildIndex, localMultiPeer: true, simulatedDelayMilliseconds: simulatedDelay, region: host.Region);
            var open = Task.WhenAll(clients.Select(client => client.OpenAsync(options, timeout.Token)));
            yield return Await(open);
            foreach (var result in open.Result)
                Assert.That(result.Succeeded, Is.True, result.Failure);
            Assert.That(clients.All(client => client.IsOpen && !client.IsAuthority), Is.True);

            var deadline = Time.realtimeSinceStartup + 12;
            while (Time.realtimeSinceStartup < deadline && sessions.Any(session => session.ParticipantCount != players))
                yield return null;
            Assert.That(sessions.Select(session => session.ParticipantCount), Is.All.EqualTo(players));
            if (checkCombat)
            {
                yield return VerifyGameplay(host, clients[0]);
            }
            else
            {
                yield return WaitFor(() => new[] { host }.Concat(clients).All(peer =>
                {
                    var arena = FindArena(peer.Runner);
                    return arena != null && arena.UsesMap
                        && peer.Runner.TryGetPlayerObject(peer.Runner.LocalPlayer, out _);
                }), "All four peers must load the selected map and receive their local actor.");
                yield return VerifyMapGameplay(host, clients);
                FindArena(clients[0].Runner).InputSource = () => default;
                var previousRunners = clients.Select(client => client.Runner).ToArray();
                var oldArena = FindArena(host.Runner);
                var resonance = oldArena.Resonance;
                var shooter = host.Runner.GetPlayerObject(previousRunners[0].LocalPlayer).GetComponent<FusionSandboxActor>();
                var origin = shooter.transform.position + Vector3.up * 100;
                oldArena.LaunchProjectile(shooter, oldArena.MatchRuntime.Weapon(7), origin, Vector3.up);
                var serial = oldArena.Projectiles.Single(shot => shot.Active).Serial;
                var bulletOrigin = origin + Vector3.right * 5f;
                var bullet = new BallisticShot(shooter, oldArena, shooter.CurrentWeapon, bulletOrigin, Vector3.up,
                    shooter.CurrentWeapon.Range, shooter.CurrentWeapon.Damage, oldArena.WorldCollision,
                    HitOptions.IncludePhysX | HitOptions.IgnoreInputAuthority);
                oldArena.LaunchRound(bullet, Vector3.up * 10f);
                yield return Await(host.CloseAsync());
                var migrationDeadline = Time.realtimeSinceStartup + 35;
                bool Resumed() => clients.Select((client, index) => (client, index)).All(entry =>
                    entry.client.IsOpen && entry.client.Runner != previousRunners[entry.index] &&
                    entry.client.ParticipantCount == clients.Length &&
                    entry.client.Runner.TryGetPlayerObject(entry.client.Runner.LocalPlayer, out _));
                while (!Resumed() && Time.realtimeSinceStartup < migrationDeadline) yield return null;
                Assert.That(Resumed(), Is.True, "The remaining players did not resume their actors after the host left.");
                var newHost = clients.Single(client => client.IsAuthority);
                Assert.That(FindArena(newHost.Runner).Resonance, Is.GreaterThanOrEqualTo(resonance));
                var resumedShooter = clients[0].Runner.GetPlayerObject(clients[0].Runner.LocalPlayer)
                    .GetComponent<FusionSandboxActor>();
                Assert.That(resumedShooter.WeaponShots, Is.GreaterThan(0), "The shooter's state was reset during migration.");
                var newArena = FindArena(newHost.Runner);
                var mappedShooter = newHost.Runner.GetPlayerObject(clients[0].Runner.LocalPlayer);
                var restoredRounds = mappedShooter.GetComponent<FusionSandboxActor>().RoundSnapshots;
                Assert.That(restoredRounds.Any(shot => shot.Lifetime.IsRunning && shot.Origin == bulletOrigin),
                    "The in-flight round was not restored for its original shooter.");
                yield return WaitFor(() => newArena.Projectiles.Any(shot => shot.Active && shot.Serial == serial &&
                    shot.Shooter == mappedShooter.Id && shot.Position.y > origin.y + 1),
                    "The in-flight projectile did not resume with its own velocity and shooter.");
                yield return WaitFor(() => !restoredRounds.Any(shot => shot.Lifetime.IsRunning &&
                    shot.Origin == bulletOrigin), "The restored bullet did not expire on the new host.");
            }
        }

        private static IEnumerator VerifyMapGameplay(ScopedFusionNetworkSession host, ScopedFusionNetworkSession[] clients)
        {
            var hostRunner = host.Runner;
            var clientRunner = clients[0].Runner;
            var hostArena = FindArena(hostRunner);
            var clientArena = FindArena(clientRunner);
            hostArena.InputSource = () => default;
            foreach (var peer in clients)
                FindArena(peer.Runner).InputSource = () => default;

            var shooter = clientRunner.LocalPlayer;
            var target = hostRunner.LocalPlayer;
            yield return WaitFor(() => clientRunner.TryGetPlayerObject(target, out _) &&
                hostRunner.TryGetPlayerObject(shooter, out _), "The host and client did not receive each other's actors.");

            var hostShooter = hostRunner.GetPlayerObject(shooter).GetComponent<FusionSandboxActor>();
            var hostTarget = hostRunner.GetPlayerObject(target).GetComponent<FusionSandboxActor>();
            var localShooter = clientRunner.GetPlayerObject(shooter).GetComponent<FusionSandboxActor>();
            var remoteTarget = clientRunner.GetPlayerObject(target).GetComponent<FusionSandboxActor>();
            yield return WaitFor(() => hostShooter.Health > 0 && hostTarget.Health > 0,
                "Both players must be alive before starting the movement trial.");

            Assert.That(FindClearMapLane(hostArena, hostRunner, out var start, out var direction), Is.True,
                "The authored map has no clear lane near its spawn points.");
            var end = start + direction * 5;
            hostShooter.GetComponent<NetworkTransform>().Teleport(start);
            hostTarget.GetComponent<NetworkTransform>().Teleport(end);

            yield return WaitFor(() => Vector3.Distance(localShooter.transform.position, start) < 0.25f &&
                Vector3.Distance(remoteTarget.transform.position, end) < 0.25f, "The test positions did not replicate.");

            var aim = new Vector2(direction.x, direction.z);
            clientArena.InputSource = () => new FusionSandboxInput { Move = aim * 0.35f, Aim = aim };
            yield return WaitFor(() => Vector3.Dot(localShooter.transform.position - start, direction) > 1.5f &&
                Vector3.Dot(hostShooter.transform.position - start, direction) > 1.5f,
                "The predicting client and authority did not both move along the map's clear lane.");
            clientArena.InputSource = () => new FusionSandboxInput { Aim = aim };
            float stationaryAt = Time.realtimeSinceStartup + 0.45f;
            yield return WaitFor(() => Time.realtimeSinceStartup >= stationaryAt &&
                Vector3.Distance(localShooter.transform.position, hostShooter.transform.position) <= 0.2f,
                "Movement on the real map did not converge within 20 centimetres.");

            yield return WaitFor(() => hostArena.CanFight && hostTarget.Health > 0 && !hostTarget.IsSpawnProtected &&
                Vector3.Distance(localShooter.transform.position, hostShooter.transform.position) < 0.2f &&
                Vector3.Distance(remoteTarget.transform.position, hostTarget.transform.position) < 0.2f,
                "Both peers must agree on the firing positions once the living target's protection expires.");
            Assert.That(hostArena.CanDamage(hostShooter, hostTarget), Is.True);
            Assert.That(Vector3.Dot(hostTarget.transform.position - hostShooter.transform.position, direction),
                Is.GreaterThan(1.5f), "The target must remain outside the shooter's immediate hitbox range.");

            var line = remoteTarget.transform.position - localShooter.EyePosition;
            bool blocked = hostRunner.GetPhysicsScene().Raycast(hostShooter.EyePosition, line.normalized,
                out var surfaceHit, line.magnitude, hostArena.WorldCollision, QueryTriggerInteraction.Ignore);
            Assert.That(blocked, Is.False, $"The authored firing lane was blocked by {surfaceHit.collider}.");
            var hitbox = hostTarget.GetComponent<Hitbox>();
            Assert.That(hitbox.HitboxActive, Is.True, "The target must have an active Fusion hitbox.");
            var hitOptions = HitOptions.IgnoreInputAuthority | HitOptions.SubtickAccuracy | HitOptions.IncludePhysX;
            var hitMask = hostArena.WorldCollision | (1 << hostShooter.gameObject.layer);
            bool queried = hostRunner.LagCompensation.Raycast(hostShooter.EyePosition, line.normalized,
                hostShooter.CurrentWeapon.Range, shooter, out var lagHit, hitMask, hitOptions);
            Assert.That(queried, Is.True, "Lag compensation did not return a hit in the clear firing lane.");
            Assert.That(lagHit.Hitbox, Is.SameAs(hitbox), $"Lag compensation returned {lagHit.GameObject}.");
            int health = hostTarget.Health;
            Assert.That(health, Is.GreaterThan(0), "The target died before the client fired.");
            int ammo = hostShooter.Magazine;
            int shots = hostShooter.WeaponShots;
            int resonance = hostArena.Resonance;
            clientArena.InputSource = () =>
            {
                var offset = remoteTarget.transform.position - localShooter.EyePosition;
                var flat = new Vector2(offset.x, offset.z);
                return new FusionSandboxInput
                {
                    Aim = flat.normalized, Fire = true,
                    LookPitch = -Mathf.Atan2(offset.y, flat.magnitude) * Mathf.Rad2Deg,
                };
            };
            yield return WaitFor(() => hostShooter.Magazine < ammo && hostShooter.WeaponShots > shots,
                "The authoritative actor did not fire and consume ammunition in the authored map.");
            float damageDeadline = Time.realtimeSinceStartup + 10;
            while (hostTarget.Health >= health && Time.realtimeSinceStartup < damageDeadline) yield return null;
            Assert.That(hostTarget.Health, Is.LessThan(health),
                $"The authoritative {hostShooter.CurrentWeapon.name} fired {hostShooter.WeaponShots - shots} shots " +
                $"without damaging player {target}.");
            Assert.That(hostArena.Resonance, Is.GreaterThan(resonance),
                "Damage from the authoritative shot did not raise resonance.");
            clientArena.InputSource = null;
            yield return WaitFor(() => localShooter.WeaponShots > shots && remoteTarget.Health < health &&
                clientArena.Resonance > resonance, "The shot, health and resonance changes did not replicate.");

            var remoteArenas = clients.Select(client => FindArena(client.Runner)).ToArray();
            var jumpBeforeAnomaly = remoteArenas.Select(arena => arena.JumpSpeed).ToArray();
            hostArena.ApplyResonance(ResonanceTrigger.Enemy, 1_000);
            yield return WaitFor(() => hostArena.RobotCount > 0 &&
                Enumerable.Range(0, clients.Length).All(index =>
                    remoteArenas[index].RobotCount == hostArena.RobotCount &&
                    remoteArenas[index].JumpSpeed != jumpBeforeAnomaly[index]) &&
                clients.All(client => UnityEngine.Object.FindObjectsOfType<FusionSandboxActor>()
                    .Any(actor => actor.Runner == client.Runner && actor.Object != null && actor.Object.IsValid &&
                        actor.IsBot && actor.Team == 3)),
                "The resonance threshold did not replicate the gravity change and neutral robot.");

            yield return WaitFor(() => Enumerable.Range(0, clientArena.SupplyDrops.Length)
                .Any(index => clientArena.SupplyDrops[index].Landing.IsRunning),
                "The resonance supply drop did not replicate.");

            var groundFire = hostArena.gameObject.scene.GetRootGameObjects()
                .SelectMany(root => root.GetComponentsInChildren<Transform>(true))
                .First(zone => zone.CompareTag("GroundFire"));
            Assert.That(hostArena.GroundFireDamage(groundFire.GetChild(0).position), Is.GreaterThan(0));

            var surface = hostArena.gameObject.scene.GetRootGameObjects()
                .SelectMany(root => root.GetComponentsInChildren<FusionAnomalySurface>(true))
                .First(item => item.Trigger == ResonanceTrigger.Meteorite);
            hostArena.HitAnomalySurface(surface, hostShooter, 1);
            Assert.That(hostArena.IsMeteoriteIncoming, Is.False, "Free Match has no opposing team for a meteorite target.");
            Assert.That(clientArena.IsMeteoriteIncoming, Is.False);
        }

        private static bool FindClearMapLane(FusionSandboxArena arena, NetworkRunner runner,
            out Vector3 start, out Vector3 direction)
        {
            var physics = runner.GetPhysicsScene();
            for (int candidate = 0; candidate < 24; candidate++)
            {
                var spawn = arena.GetSpawnPose(runner.LocalPlayer, false).position;
                if (!physics.Raycast(spawn + Vector3.up * 1.5f, Vector3.down, out var ground,
                    4, arena.WorldCollision, QueryTriggerInteraction.Ignore)) continue;
                var point = ground.point + Vector3.up * arena.Movement.standingHeight;
                for (int angle = 0; angle < 360; angle += 45)
                {
                    var forward = Quaternion.Euler(0, angle, 0) * Vector3.forward;
                    if (physics.CapsuleCast(point - Vector3.up * 0.44f, point + Vector3.up * 0.44f,
                        0.35f, forward, out _, 5, arena.WorldCollision, QueryTriggerInteraction.Ignore)) continue;

                    bool flat = true;
                    for (int step = 1; step <= 5; step++)
                    {
                        if (!physics.Raycast(point + forward * step + Vector3.up, Vector3.down, out var floor,
                            3, arena.WorldCollision, QueryTriggerInteraction.Ignore) ||
                            Mathf.Abs(floor.point.y - ground.point.y) > 0.12f)
                        {
                            flat = false;
                            break;
                        }
                    }
                    if (!flat) continue;
                    var end = point + forward * 5;
                    if (arena.GroundFireDamage(point) > 0 || arena.GroundFireDamage(end) > 0) continue;
                    start = point;
                    direction = forward;
                    return true;
                }
            }
            start = default;
            direction = default;
            return false;
        }

        private static IEnumerator VerifyGameplay(ScopedFusionNetworkSession host, ScopedFusionNetworkSession client)
        {
            var hostRunner = host.Runner;
            var clientRunner = client.Runner;
            FusionSandboxArena hostArena = null;
            FusionSandboxArena clientArena = null;
            yield return WaitFor(() =>
            {
                hostArena = FindArena(hostRunner);
                clientArena = FindArena(clientRunner);
                return hostArena != null && clientArena != null;
            }, "The Fusion scene did not attach its arena on both peers.");

            var shooter = clientRunner.LocalPlayer;
            var target = hostRunner.LocalPlayer;
            yield return WaitFor(() => hostArena.Bot != null && clientArena.Bot != null
                && clientRunner.TryGetPlayerObject(shooter, out _) && clientRunner.TryGetPlayerObject(target, out _)
                && hostRunner.TryGetPlayerObject(shooter, out _) && hostRunner.TryGetPlayerObject(target, out _),
                "The host and client did not receive the player and bot entities.");

            var clientShooter = clientRunner.GetPlayerObject(shooter).transform;
            var hostShooter = hostRunner.GetPlayerObject(shooter).transform;
            var clientTarget = clientRunner.GetPlayerObject(target);
            var hostTarget = hostRunner.GetPlayerObject(target).GetComponent<FusionSandboxActor>();
            float initialZ = clientShooter.position.z;
            clientArena.InputSource = () => new FusionSandboxInput { Move = Vector2.up, Aim = Vector2.up };
            yield return WaitFor(() => clientShooter.position.z >= initialZ + 2,
                "The predicting client did not travel two metres.");
            yield return WaitFor(() => hostShooter.position.z >= initialZ + 1.8f,
                "The host did not receive and apply the client's continuous movement.");
            clientArena.InputSource = () => default;
            var convergenceDeadline = Time.realtimeSinceStartup + 10;
            while (Vector3.Distance(clientShooter.position, hostShooter.position) >= 0.15f &&
                Time.realtimeSinceStartup < convergenceDeadline) yield return null;
            Assert.That(Vector3.Distance(clientShooter.position, hostShooter.position), Is.LessThan(0.15f),
                $"Movement did not converge. Client {clientShooter.position}, host {hostShooter.position}.");

            int initialHealth = hostTarget.Health;
            int initialResonance = hostArena.Resonance;
            clientArena.InputSource = () =>
            {
                var direction = clientTarget.transform.position - clientShooter.position;
                return new FusionSandboxInput { Aim = new Vector2(direction.x, direction.z).normalized, Fire = true };
            };
            yield return WaitFor(() => hostTarget.Health < initialHealth && hostArena.Resonance > initialResonance,
                "The client's hit did not change authoritative health and resonance.");
            clientArena.InputSource = () => default;
            yield return WaitFor(() => clientArena.Resonance > initialResonance
                && clientTarget.GetComponent<FusionSandboxActor>().Health < initialHealth,
                "Health and resonance changes did not replicate back to the client.");
        }

    }
}
