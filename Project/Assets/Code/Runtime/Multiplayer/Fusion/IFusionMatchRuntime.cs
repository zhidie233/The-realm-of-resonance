using Resonance.Combat;
using Resonance.Core;
using Resonance.Domain.Actors;
using Resonance.Domain.Combat;
using Resonance.Domain.Match;
using Resonance.Foundation;
using UnityEngine;

namespace Resonance.Multiplayer.Fusion
{
    public readonly struct FusionLookControls
    {
        public readonly Vector2 Delta;
        public readonly float AimSensitivity;
        public readonly bool RelativeAim;
        public readonly int SmoothingFrames;
        public readonly float LerpSpeed;
        public readonly bool ClampPitch;
        public readonly Vector2 PitchLimits;

        public FusionLookControls(Vector2 delta, float aimSensitivity, bool relativeAim, int smoothingFrames,
            float lerpSpeed, bool clampPitch, Vector2 pitchLimits)
        {
            Delta = delta;
            AimSensitivity = aimSensitivity;
            RelativeAim = relativeAim;
            SmoothingFrames = smoothingFrames;
            LerpSpeed = lerpSpeed;
            ClampPitch = clampPitch;
            PitchLimits = pitchLimits;
        }
    }

    public readonly struct FusionMatchControls
    {
        public readonly Vector2 Movement;
        public readonly FusionLookControls Look;
        public readonly bool Fire;
        public readonly bool AimDownSights;
        public readonly bool SwitchFireMode;
        public readonly bool Jump;
        public readonly bool Reload;
        public readonly bool Sprint;
        public readonly bool Crouch;
        public readonly bool Stealth;
        public readonly int PlayerClass;
        public readonly string PlayerName;

        public FusionMatchControls(Vector2 movement, bool fire, bool jump, bool reload, bool sprint, bool crouch,
            int playerClass, FusionLookControls look, bool aimDownSights = false,
            string playerName = null, bool switchFireMode = false, bool stealth = false)
        {
            Movement = movement;
            Look = look;
            Fire = fire;
            AimDownSights = aimDownSights;
            SwitchFireMode = switchFireMode;
            Jump = jump;
            Reload = reload;
            Sprint = sprint;
            Crouch = crouch;
            Stealth = stealth;
            PlayerClass = playerClass;
            PlayerName = playerName;
        }
    }

    public enum RoundImpactKind : byte
    {
        Generic,
        Concrete,
        Wood,
        Metal,
        Sand,
        Water,
        Blood
    }

    public interface IFusionMatchRuntime
    {
        bool ResonanceEnabled { get; }
        bool SimulatedBallistics { get; }
        int HitTestFrameStep { get; }
        bool TracerRoundsVisual { get; }
        bool ShowGore { get; }
        bool ProjectileTrailsEnabled { get; }
        bool SelfExplosionDamage { get; }
        bool DiscardWeaponOnDeath { get; }
        bool FallDamageEnabled { get; }
        bool SyncRemoteFootsteps { get; }
        string BotNameFormat { get; }
        float RespawnDelay { get; }
        int SpawnProtectionSeconds { get; }
        int PrematchSeconds { get; }
        int EndMatchDelay { get; }
        AmmoStorageMode AmmoMode { get; }
        bool FireWhileSprinting { get; }
        int SuicideLimit { get; }
        DeathCamType DeathReplayMode { get; }
        Vector2 DeathCameraInput { get; }
        MatchContentCatalog.WeaponPickups WeaponPickupRules { get; }
        WeaponDefinition Weapon(int id);
        GameObject WeaponPickup(int id);
        bool AllowsWeaponPickup(GameMode mode);
        bool AllowsWeaponInSlot(int weapon, int slot);
        bool EquipPickedWeapon(bool replacing);
        bool PickupPressed();
        GameObject RoundTracerPrefab { get; }
        void ShowRoundImpact(RoundImpactKind kind, Vector3 point, Vector3 normal, Transform surface, Transform owner);
        void PlayExplosionShake(ScriptableObject preset, GameObject owner, System.Action<Vector3> apply);
        bool AllowTeamSwitch { get; }
        int TeamSwitchLimit { get; }
        LeaveSpectatorModeAction OnLeaveSpectatorMode { get; }
        BotKillPolicy BotKillCredit { get; }
        bool WaitForNextRound(GameMode mode);
        bool RespawnsAfterRound(GameMode mode);
        bool HideRoomAfterStart(GameMode mode);
        AttributeSet AttachActor(GameObject actor);
        void ReleaseActor(GameObject actor);
        GameObject FindPrefab(string assetGuid);
        T FindConfiguration<T>(string assetGuid) where T : ScriptableObject;
        FusionMatchControls ReadControls();
        (byte Slot, sbyte Cycle, bool Melee, bool Throw) ReadWeaponControls();
    }
}
