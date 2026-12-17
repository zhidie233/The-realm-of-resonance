using System.Collections.Generic;
using Resonance.Foundation;
using UnityEngine;
using UnityEngine.AddressableAssets;

namespace Resonance.Combat
{
    public enum WeaponTriggerType
    {
        Single,
        Automatic,
        Burst,
        Charged,
    }

    public enum WeaponBallisticsType
    {
        StandardRound,
        PrecisionRound,
        Pellets,
        Throwable,
        Melee,
        Custom,
    }

    [CreateAssetMenu(fileName = "WeaponDefinition", menuName = "项目/武器/行为定义")]
    public sealed class WeaponDefinition : ScriptableObject
    {
        [System.Serializable]
        public struct ThrowSettings
        {
            public float releaseDelay;
            public float fuse;
            public float trailDelay;
            public GameObject effect;
            public float effectDuration;
            public float blastRadius;
            public LayerMask blastLayers;
            public ScriptableObject blastShake;
            public int fireDamage;
            public float fireEmission;
            public float fadeAfter;
        }

        private static readonly Dictionary<FirearmType, (WeaponTriggerType, WeaponBallisticsType)> Legacy =
            new Dictionary<FirearmType, (WeaponTriggerType, WeaponBallisticsType)>
            {
                [FirearmType.Machinegun] = (WeaponTriggerType.Automatic, WeaponBallisticsType.StandardRound),
                [FirearmType.Pistol] = (WeaponTriggerType.Single, WeaponBallisticsType.StandardRound),
                [FirearmType.Burst] = (WeaponTriggerType.Burst, WeaponBallisticsType.StandardRound),
                [FirearmType.Shotgun] = (WeaponTriggerType.Single, WeaponBallisticsType.Pellets),
                [FirearmType.Sniper] = (WeaponTriggerType.Single, WeaponBallisticsType.PrecisionRound),
                [FirearmType.Grenade] = (WeaponTriggerType.Single, WeaponBallisticsType.Throwable),
                [FirearmType.Knife] = (WeaponTriggerType.Single, WeaponBallisticsType.Melee),
                [FirearmType.Launcher] = (WeaponTriggerType.Single, WeaponBallisticsType.Custom),
            };

        [SerializeField] private WeaponTriggerType trigger;
        [SerializeField] private bool selectableFireMode;
        [SerializeField] private bool canAuto;
        [SerializeField] private bool canBurst;
        [SerializeField] private bool canSingle;
        [SerializeField, Min(1)] private int burstShotCount = 3;
        [SerializeField, Min(0.01f)] private float chargeSeconds = 0.5f;
        [SerializeField] private WeaponBallisticsType ballistics;
        [SerializeField, Min(1)] private int damage = 20;
        [SerializeField, Min(1)] private int range = 30;
        [SerializeField, Min(0.01f)] private float fireInterval = 0.3f;
        [SerializeField, Min(0.01f)] private float reloadSeconds = 2.5f;
        [SerializeField] private bool autoReload;
        [SerializeField] private bool canBeTakenWhenEmpty = true;
        [SerializeField, Min(0)] private float emptyReloadDelay;
        [SerializeField, Min(1)] private int magazineCapacity = 30;
        [SerializeField, Min(0)] private int reserveAmmunition = 90;
        [SerializeField, Min(0)] private int maximumClips = 10;
        [SerializeField, Min(1)] private int pellets = 10;
        [SerializeField, Min(1)] private float projectileSpeed = 20f;
        [SerializeField] private AssetReferenceGameObject projectileVisual;
        [SerializeField] private ThrowSettings projectile;
        [SerializeField] private AudioClip fireAudio;
        [SerializeField] private AudioClip equipAudio;
        [SerializeField] private AudioClip dryFireAudio;
        [SerializeField] private AudioClip[] reloadAudio;
        [SerializeField] private bool reloadAudioByAnimation;
        [SerializeField] private AudioClip impactAudio;
        [SerializeField] private AnimationClip drawAnimation;
        [SerializeField] private AnimationClip reloadAnimation;
        [SerializeField] private AnimationClip startReloadAnimation;
        [SerializeField] private AnimationClip insertReloadAnimation;
        [SerializeField] private AnimationClip finishReloadAnimation;
        [SerializeField] private float insertReloadSeconds;
        [SerializeField] private AnimationClip aimFireAnimation;
        [SerializeField] private AnimationClip quickFireAnimation;
        [SerializeField] private AnimationClip[] fireAnimations;
        [SerializeField] private float drawAnimationSpeed = 1f;
        [SerializeField] private float fireAnimationSpeed = 1f;
        [SerializeField] private int presentationId = -1;
        [SerializeField] private int bodyAnimationId = -1;
        [SerializeField, Min(0)] private float recoil;
        [SerializeField] private float recoilSpeed;
        [SerializeField] private float maximumRecoil;
        [SerializeField] private float standingShotHeight;
        [SerializeField] private float crouchedShotHeight;
        [SerializeField] private Vector3 muzzlePosition;
        [SerializeField] private Vector3 aimedMuzzlePosition;
        [SerializeField, Range(1, 179)] private float aimFieldOfView = 50f;
        [SerializeField] private float aimSpeed;
        [SerializeField] private bool smoothAim;
        [SerializeField] private bool blockAimFieldOfView;
        [SerializeField] private Vector3 aimPosition;
        [SerializeField] private Vector3 aimRotation;
        [SerializeField, Range(0, 1)] private float aimSpreadMultiplier = 0.5f;
        [SerializeField] private Vector2 spreadRange;
        [SerializeField] private float initialSpread;
        [SerializeField] private float spreadGrowth;
        [SerializeField] private float spreadRecovery;
        [SerializeField] private float bulletSpeed;
        [SerializeField] private float bulletDropFactor;

        public WeaponTriggerType Trigger => trigger;
        public bool SelectableFireMode => selectableFireMode;
        public bool CanAuto => canAuto;
        public bool CanBurst => canBurst;
        public bool CanSingle => canSingle;
        public int BurstShotCount => burstShotCount;
        public float ChargeSeconds => chargeSeconds;
        public WeaponBallisticsType Ballistics => ballistics;
        public int Damage => damage;
        public int Range => range;
        public float FireInterval => fireInterval;
        public float ReloadSeconds => reloadSeconds;
        public bool AutoReload => autoReload;
        public bool CanBeTakenWhenEmpty => canBeTakenWhenEmpty;
        public float EmptyReloadDelay => emptyReloadDelay;
        public int MagazineCapacity => magazineCapacity;
        public int ReserveAmmunition => reserveAmmunition;
        public int MaximumClips => maximumClips;
        public int Pellets => pellets;
        public float ProjectileSpeed => projectileSpeed;
        public AssetReferenceGameObject ProjectileVisual => projectileVisual;
        public ThrowSettings Projectile => projectile;
        public AudioClip FireAudio => fireAudio;
        public AudioClip EquipAudio => equipAudio;
        public AudioClip DryFireAudio => dryFireAudio;
        public IReadOnlyList<AudioClip> ReloadAudio => reloadAudio;
        public bool ReloadAudioByAnimation => reloadAudioByAnimation;
        public AudioClip ImpactAudio => impactAudio;
        public AnimationClip DrawAnimation => drawAnimation;
        public AnimationClip ReloadAnimation => reloadAnimation;
        public bool ReloadsPerRound => startReloadAnimation != null && insertReloadAnimation != null && finishReloadAnimation != null;
        public AnimationClip StartReloadAnimation => startReloadAnimation;
        public AnimationClip InsertReloadAnimation => insertReloadAnimation;
        public AnimationClip FinishReloadAnimation => finishReloadAnimation;
        public float InsertReloadSeconds => insertReloadSeconds;
        public AnimationClip AimFireAnimation => aimFireAnimation;
        public AnimationClip QuickFireAnimation => quickFireAnimation;
        public IReadOnlyList<AnimationClip> FireAnimations => fireAnimations;
        public float DrawAnimationSpeed => drawAnimationSpeed;
        public float FireAnimationSpeed => fireAnimationSpeed;
        public int PresentationId => presentationId;
        public int BodyAnimationId => bodyAnimationId;
        public float Recoil => recoil;
        public float RecoilSpeed => recoilSpeed;
        public float MaximumRecoil => maximumRecoil;
        public float StandingShotHeight => standingShotHeight;
        public float CrouchedShotHeight => crouchedShotHeight;
        public Vector3 MuzzlePosition => muzzlePosition;
        public Vector3 AimedMuzzlePosition => aimedMuzzlePosition;
        public bool CanAim => ballistics != WeaponBallisticsType.Melee && ballistics != WeaponBallisticsType.Throwable;
        public float AimFieldOfView => aimFieldOfView;
        public float AimSpeed => aimSpeed;
        public bool SmoothAim => smoothAim;
        public bool BlockAimFieldOfView => blockAimFieldOfView;
        public Vector3 AimPosition => aimPosition;
        public Vector3 AimRotation => aimRotation;
        public float AimSpreadMultiplier => aimSpreadMultiplier;
        public Vector2 SpreadRange => spreadRange;
        public float InitialSpread => initialSpread;
        public float SpreadGrowth => spreadGrowth;
        public float SpreadRecovery => spreadRecovery;
        public float BulletSpeed => bulletSpeed;
        public float BulletDropFactor => bulletDropFactor;

        public static (WeaponTriggerType Trigger, WeaponBallisticsType Ballistics) LegacyBehavior(FirearmType type)
        {
            return Legacy.TryGetValue(type, out var behavior)
                ? behavior
                : (WeaponTriggerType.Single, WeaponBallisticsType.Custom);
        }
    }
}
