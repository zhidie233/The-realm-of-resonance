using System.Collections;
using System.Linq;
using Fusion;
using NUnit.Framework;
using Resonance.Combat;
using Resonance.Core;
using Resonance.Domain.Combat;
using Resonance.Domain.Match;
using Resonance.Domain.Networking;
using Resonance.Multiplayer.Fusion;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using MatchMode = Resonance.Foundation.GameMode;
using PlayerClass = Resonance.Foundation.PlayerClass;

namespace Resonance.Tests.PlayMode
{
    public sealed partial class FusionSessionTests
    {
        [UnityTest]
        public IEnumerator AuthoredThrowableSpawnsWithGravityAndSpendsOneRound()
        {
            const PlayerClass thrower = PlayerClass.Pathfinder;
            string selectionKey = $"{Application.productName}.playerclass";
            bool hadSelection = PlayerPrefs.HasKey(selectionKey);
            var previous = PlayerClassSelection.Read();
            PlayerClassSelection.Save(thrower);
            try
            {
                int index = SceneUtility.GetBuildIndexByScenePath("Assets/Scenes/Test.unity");
                var session = CreateSession();
                var rules = new MatchSessionRules(MatchMode.FreeMatch, 60, 0, 1, false);
                yield return VerifyOpen(session, new NetworkSessionOptions(null, NetworkSessionMode.Offline,
                    1, index, localMultiPeer: true, matchRules: rules));

                var runner = session.Runner;
                FusionSandboxArena arena = null;
                yield return WaitFor(() =>
                {
                    arena = FindArena(runner);
                    return arena != null && arena.CanFight && runner.TryGetPlayerObject(runner.LocalPlayer, out _);
                }, "The authored match did not spawn a player.");

                var actor = runner.GetPlayerObject(runner.LocalPlayer).GetComponent<FusionSandboxActor>();
                int slot = Enumerable.Range(0, 4).First(candidate =>
                    arena.GetWeapon((int)thrower, candidate)?.Ballistics == WeaponBallistics.Throwable);
                Assert.That(FindClearMapLane(arena, runner, out var start, out var direction), Is.True);
                actor.GetComponent<NetworkTransform>().Teleport(start);
                var aim = new Vector2(direction.x, direction.z);
                arena.InputSource = () => new FusionSandboxInput
                {
                    PlayerClass = (byte)thrower,
                    WeaponSlot = (byte)(slot + 1),
                    Aim = aim
                };
                yield return WaitFor(() => actor.PlayerClassIndex == (int)thrower && actor.WeaponSlot == slot,
                    "The Pathfinder did not equip its authored throwable.");
                double afterSwitch = runner.SimulationTime + 0.4;
                yield return WaitFor(() => runner.SimulationTime >= afterSwitch, "The weapon switch did not settle.");

                int magazine = actor.Magazine;
                var weapon = actor.CurrentWeapon;
                arena.InputSource = () => new FusionSandboxInput { Aim = aim, LookPitch = -40, Fire = true };
                FusionSandboxArena.ProjectileState projectile = default;
                yield return WaitFor(() =>
                {
                    projectile = arena.Projectiles.FirstOrDefault(item =>
                        item.Lifetime.IsRunning && item.Shooter == actor.Object.Id);
                    return projectile.Lifetime.IsRunning;
                }, "The throw did not launch a projectile.");

                Assert.That((bool)projectile.UsesGravity, Is.True);
                Assert.That(projectile.Damage, Is.EqualTo(weapon.Damage));
                Assert.That(actor.Magazine, Is.EqualTo(magazine - 1));
            }
            finally
            {
                if (hadSelection) PlayerClassSelection.Save(previous);
                else PlayerPrefs.DeleteKey(selectionKey);
            }
        }

        [UnityTest]
        public IEnumerator WeaponPresentationDrivesTheAuthoredUpperBodyController()
        {
            var rig = new GameObject("Weapon Animation Test", typeof(Animator));
            try
            {
                var animator = rig.GetComponent<Animator>();
                animator.runtimeAnimatorController = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(
                    "Assets/Art/Animations/Player/Controllers/Player Animations [Override].overrideController");
                var weapon = AssetDatabase.LoadAssetAtPath<WeaponDefinition>("Assets/Config/WeaponBehaviors/Knife.asset");
                yield return null;

                var view = new FusionWeaponView();
                view.Advance(1f, animator, weapon, false);
                Assert.That(animator.GetInteger("GunType"), Is.EqualTo((int)Resonance.Foundation.FirearmType.Knife));
                Assert.That(animator.GetInteger("UpperState"), Is.EqualTo((int)UpperBodyActionState.Idle));

                view.Play(weapon, rig.transform, false, 1f);
                view.Advance(1f, animator, weapon, false);
                Assert.That(animator.GetInteger("UpperState"), Is.EqualTo((int)UpperBodyActionState.Firing));
                view.Advance(1.25f, animator, weapon, true);
                Assert.That(animator.GetInteger("UpperState"), Is.EqualTo((int)UpperBodyActionState.Reloading));
            }
            finally
            {
                Object.Destroy(rig);
            }
        }

        [UnityTest]
        public IEnumerator ConfiguredBurstAndChargeAdvanceOnSimulationTicks()
        {
            var session = CreateSession();
            var options = new NetworkSessionOptions(null, NetworkSessionMode.Offline, 1, sandboxSceneIndex,
                localMultiPeer: true);
            yield return VerifyOpen(session, options);

            var weapon = ScriptableObject.CreateInstance<WeaponDefinition>();
            try
            {
                using var config = new SerializedObject(weapon);
                config.FindProperty("burstShotCount").intValue = 2;
                config.FindProperty("chargeSeconds").floatValue = 0.2f;
                config.ApplyModifiedPropertiesWithoutUndo();

                var runner = session.Runner;
                var state = new TriggerState();
                var single = FusionWeaponTrigger.For(WeaponTrigger.Single);
                var automatic = FusionWeaponTrigger.For(WeaponTrigger.Automatic);
                Assert.That(single.WantsShot(weapon, true, true, runner, ref state), Is.True);
                Assert.That(single.WantsShot(weapon, true, false, runner, ref state), Is.False);
                Assert.That(automatic.WantsShot(weapon, true, false, runner, ref state), Is.True);
                Assert.That(automatic.WantsShot(weapon, false, false, runner, ref state), Is.False);

                var burst = FusionWeaponTrigger.For(WeaponTrigger.Burst);
                Assert.That(burst.WantsShot(weapon, true, true, runner, ref state), Is.True);
                Assert.That(state.BurstRemaining, Is.EqualTo(2));
                burst.CommitShot(ref state);
                Assert.That(burst.WantsShot(weapon, false, false, runner, ref state), Is.True);
                burst.CommitShot(ref state);
                Assert.That(burst.WantsShot(weapon, false, false, runner, ref state), Is.False);

                var charge = FusionWeaponTrigger.For(WeaponTrigger.Charged);
                Assert.That(charge.WantsShot(weapon, true, true, runner, ref state), Is.False);
                Assert.That(state.Charge.RemainingTime(runner), Is.EqualTo(0.2f).Within(runner.DeltaTime));
                Assert.That(charge.WantsShot(weapon, false, false, runner, ref state), Is.False);
                Assert.That(state.Charge.IsRunning, Is.False);

                Assert.That(charge.WantsShot(weapon, true, true, runner, ref state), Is.False);
                yield return WaitFor(() => state.Charge.Expired(runner), "The configured charge did not expire.");
                Assert.That(charge.WantsShot(weapon, true, false, runner, ref state), Is.True);
                charge.CommitShot(ref state);
                Assert.That(charge.WantsShot(weapon, true, false, runner, ref state), Is.False);

                Assert.That(charge.WantsShot(weapon, false, false, runner, ref state), Is.False);
                Assert.That(charge.WantsShot(weapon, true, true, runner, ref state), Is.False);
                yield return WaitFor(() => state.Charge.Expired(runner), "The second charge did not expire.");
                Assert.That(charge.WantsShot(weapon, true, false, runner, ref state), Is.True);
            }
            finally
            {
                Object.Destroy(weapon);
            }
        }
    }
}
