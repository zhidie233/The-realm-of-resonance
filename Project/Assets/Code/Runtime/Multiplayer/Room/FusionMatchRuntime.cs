using System.IO;
using System.Linq;
using System.Threading;
using Cysharp.Threading.Tasks;
using DG.Tweening;
using Resonance.Actors;
using Resonance.Combat;
using Resonance.Core;
using Resonance.Domain.Actors;
using Resonance.Domain.Combat;
using Resonance.Domain.Match;
using Resonance.Domain.Networking;
using Resonance.Foundation;
using Resonance.Multiplayer.Fusion;
using Resonance.World;
using UnityEngine;
using UnityEngine.SceneManagement;
using VContainer.Unity;

namespace Resonance.Multiplayer
{
    internal sealed class FusionMatchRuntime : IFusionMatchRuntime
    {
        private readonly LifetimeScope matchScope;
        private readonly ProjectConfigRoot config;
        private readonly AssetPreloader assets;
        private FusionRoundEffects roundEffects;
        internal GameObject HudPrefab => assets.FindPrefab(config.matchContent.HudPrefab.AssetGUID);

        internal FusionMatchRuntime(LifetimeScope matchScope, ProjectConfigRoot config, AssetPreloader assets)
        {
            this.matchScope = matchScope;
            this.config = config;
            this.assets = assets;
        }

        internal async UniTask PreloadAsync(NetworkSessionOptions options, CancellationToken cancellationToken)
        {
            var scene = options.SceneBuildIndex >= 0
                ? Path.GetFileNameWithoutExtension(SceneUtility.GetScenePathByBuildIndex(options.SceneBuildIndex))
                : null;
            if (config.matchContent == null) return;
            await assets.LoadAsync<ScriptableObject>(config.matchContent.Configurations, cancellationToken);
            if (scene == "FusionSandbox") return;
            await assets.LoadAsync<GameObject>(config.matchContent.Select(scene, options.MatchRules?.Mode), cancellationToken);
            await assets.LoadAsync<GameObject>(config.WeaponTable.Select(entry => entry.WorldPrefabReference), cancellationToken);
            await assets.LoadAsync<GameObject>(config.WeaponTable.Select(weapon => weapon.Definition)
                .Where(weapon => weapon.Ballistics is WeaponBallistics.Throwable or WeaponBallistics.Custom)
                .Select(weapon => weapon.ProjectileVisual), cancellationToken);
            if (options.Mode != NetworkSessionMode.DedicatedServer)
            {
                await assets.LoadAsync<GameObject>(new[] { config.matchContent.HudPrefab }, cancellationToken);
                var visuals = config.matchContent.RoundVisuals;
                await assets.LoadAsync<GameObject>(visuals.impacts.Select(effect => effect.prefab)
                    .Append(visuals.tracer).Append(visuals.mark), cancellationToken);
                await assets.LoadAsync<ScriptableObject>(new[] { visuals.marksBySurface }, cancellationToken);
                roundEffects = new FusionRoundEffects(assets, visuals);
            }
        }

        public bool ResonanceEnabled => config.resonanceEnabled;
        public bool SimulatedBallistics => config.simulatedBallistics;
        public int HitTestFrameStep => config.hitTestFrameStep;
        public bool TracerRoundsVisual => config.tracerRoundsVisual;
        public bool ShowGore => config.showGore;
        public bool ProjectileTrailsEnabled => config.projectileTrailsEnabled;
        public bool SelfExplosionDamage => config.selfExplosionDamage;
        public bool DiscardWeaponOnDeath => config.DiscardWeaponOnDeath;
        public bool FallDamageEnabled => config.fallDamageEnabled;
        public bool SyncRemoteFootsteps => config.syncRemoteFootsteps;
        public string BotNameFormat => config.botTagFormat;
        public float RespawnDelay => config.respawnDelay;
        public int SpawnProtectionSeconds => config.spawnShieldTime;
        public int PrematchSeconds => config.prematchCountdownEnabled ? config.prematchTime : 0;
        public int EndMatchDelay => config.endMatchDelay;
        public AmmoStorageMode AmmoMode => config.AmmoType == AmmunitionType.Clips
            ? AmmoStorageMode.Clips : AmmoStorageMode.Bullets;
        public bool FireWhileSprinting => config.fireWhileSprinting;
        public int SuicideLimit => config.suicideLimit;
        public DeathCamType DeathReplayMode => config.deathReplayMode;
        public Vector2 DeathCameraInput => new Vector2(GameInputDevices.GetAxis("Mouse X"), GameInputDevices.GetAxis("Mouse Y"));
        public MatchContentCatalog.WeaponPickups WeaponPickupRules => config.matchContent.WeaponPickupRules;
        public WeaponDefinition Weapon(int id) => config.GetWeapon(id).Definition;
        public GameObject WeaponPickup(int id) => assets.FindPrefab(config.GetWeapon(id).WorldPrefabReference.AssetGUID);
        public bool AllowsWeaponPickup(GameMode mode) => config.gameModeTable.Find(entry => entry.gameMode == mode).allowWeaponPickup;
        public bool AllowsWeaponInSlot(int weapon, int slot) => config.weaponSlotGuide.CanBeOnSlot(config.GetWeapon(weapon).Type, slot);
        public bool EquipPickedWeapon(bool replacing) => config.swapOnPickupMode == SwapOnPickup.Always ||
            config.swapOnPickupMode == (replacing ? SwapOnPickup.OnlyOnReplacements : SwapOnPickup.OnlyOnEmptySlots);
        public bool PickupPressed() => InputHandler.isButtonDown("Interact");
        public GameObject RoundTracerPrefab => roundEffects.Tracer;
        public void ShowRoundImpact(RoundImpactKind kind, Vector3 point, Vector3 normal, Transform surface, Transform owner) =>
            roundEffects.Play(kind, point, normal, surface, owner, config.impactDecals);

        public void PlayExplosionShake(ScriptableObject preset, GameObject owner, System.Action<Vector3> apply)
        {
            var shake = (ShakePreset)preset;
            DOTween.Kill(owner);
            DOVirtual.Float(1, 0, shake.Duration * (1 - shake.fadeInTime),
                strength => apply(ExplosionShake(shake, strength, Time.time)))
                .SetEase(Ease.Linear).SetId(owner).SetLink(owner).OnKill(() => apply(Vector3.zero));
        }

        private static Vector3 ExplosionShake(ShakePreset shake, float strength, float time)
        {
            float wave = 0;
            float total = 0;
            float amplitude = 1;
            float frequency = shake.frequency;
            for (int octave = 0; octave < shake.octaves; octave++)
            {
                float sample = time / (1 - frequency) / 10;
                wave += ((Mathf.PerlinNoise(sample, 0.5f) + 0.0352f) * 2 - 1) * amplitude;
                total += amplitude;
                amplitude *= shake.persistence;
                frequency *= shake.lacunarity;
            }
            float burst = time / (1 - shake.burstFrequency);
            float angle = wave / total * Mathf.Pow(Mathf.PerlinNoise(burst, burst), shake.burstContrast) *
                shake.amplitude * 10 * strength;
            return new Vector3(angle, angle, 0);
        }
        public bool AllowTeamSwitch => config.allowTeamSwitch;
        public int TeamSwitchLimit => config.teamSwitchLimit;
        public LeaveSpectatorModeAction OnLeaveSpectatorMode => config.onLeaveSpectatorMode;
        public BotKillPolicy BotKillCredit => config.botKillCredit;
        public bool WaitForNextRound(GameMode mode) =>
            config.gameModeTable.Find(entry => entry.gameMode == mode).spawnOnRoundBegin ==
            GameModeSettings.OnRoundBegin.WaitUntilRoundFinish;
        public bool RespawnsAfterRound(GameMode mode) =>
            config.gameModeTable.Find(entry => entry.gameMode == mode).onDeath ==
            GameModeSettings.OnDeath.SpawnAfterRoundFinish;
        public bool HideRoomAfterStart(GameMode mode) =>
            config.gameModeTable.Find(entry => entry.gameMode == mode).HideRoomAfterStart;

        public (byte Slot, sbyte Cycle, bool Melee, bool Throw) ReadWeaponControls()
        {
            byte selected = 0;
            for (byte slot = 1; slot <= 4; slot++)
            {
                if (!InputHandler.isButtonDown($"Weapon{slot}")) continue;
                selected = slot;
                break;
            }
            int cycle = (InputHandler.isButtonDown("NextWeapon") ? 1 : 0) -
                (InputHandler.isButtonDown("PreviousWeapon") ? 1 : 0);
            return (selected, (sbyte)cycle, InputHandler.isButtonDown("FastKnife"), InputHandler.isButtonDown("QuickNade"));
        }

        public FusionMatchControls ReadControls() =>
            new FusionMatchControls(
                new Vector2(InputHandler.HorizontalAxis, InputHandler.VerticalAxis),
                InputHandler.isButton("Fire"), InputHandler.isButton("Jump"), InputHandler.isButton("Reload"),
                !config.InputBindings.runWithButton || InputHandler.isButton("Run"), InputHandler.isButton("Crouch"),
                (int)PlayerClassSelection.Read(), ReadLook(), InputHandler.isButton("Aim"), PlayerPrefs.GetString(NetProtocol.GetUniqueKey("playername")),
                InputHandler.isButton("FireType"), InputHandler.isButton("Stealth"));

        private FusionLookControls ReadLook()
        {
            var settings = config.RuntimeSettings;
            float sensitivity = (float)settings.GetSettingOf("灵敏度");
            float aimSensitivity = (float)settings.GetSettingOf("瞄准灵敏度");
            bool horizontal = (bool)settings.GetSettingOf("倒置水平视角");
            bool vertical = (bool)settings.GetSettingOf("倒置垂直视角");
            var delta = new Vector2(GameInputDevices.GetAxis("Mouse X") * (horizontal ? -sensitivity : sensitivity),
                GameInputDevices.GetAxis("Mouse Y") * (vertical ? -sensitivity : sensitivity));
            var look = config.mouseLookSettings;
            return new FusionLookControls(delta, aimSensitivity,
                look.aimSensitivityAdjust == MouseLookSettings.AimSensitivityAdjust.Relative,
                look.useSmoothing ? (int)look.framesOfSmoothing : 0,
                look.lerpMovement ? look.smoothTime : 0, look.ClampPitch, look.PitchLimits);
        }

        public AttributeSet AttachActor(GameObject actor)
        {
            ActorScope.Attach(actor, matchScope, _ => { });
            return ActorScope.GetAttributes(actor);
        }

        public void ReleaseActor(GameObject actor)
        {
            if (actor != null && actor.TryGetComponent<ActorScope>(out var scope)) scope.Release();
        }

        public GameObject FindPrefab(string assetGuid) => assets.FindPrefab(assetGuid);
        public T FindConfiguration<T>(string assetGuid) where T : ScriptableObject => assets.FindAsset<T>(assetGuid);
    }
}
