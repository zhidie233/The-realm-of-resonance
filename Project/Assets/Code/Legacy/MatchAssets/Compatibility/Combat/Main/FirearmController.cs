using System;
using System.Collections;
using System.Threading;
using Cysharp.Threading.Tasks;
using System.Collections.Generic;
using UnityEngine;
using Resonance.Foundation;
using Resonance.Domain.Combat;
using Resonance.Domain.Actors;
using Resonance.Core;
using Resonance.Actors;
using Resonance.Multiplayer;
using Resonance.World;
using Resonance.UI;

namespace Resonance.Combat
{
    public partial class FirearmController : NetworkActorBehaviour
    {
        private MatchSceneServices services;
        private MatchSceneServices Services => services ??= MatchSceneServices.ForActor(gameObject);

        public enum FireType { Undefined, Auto, Single, Semi }

        private FirearmData m_gunInfo = null;
        public FirearmData Info
        {
            get
            {
                if (m_gunInfo == null) m_gunInfo = Services.Rules.GetWeapon(WeaponID);
                return m_gunInfo;
            }
            set => m_gunInfo = value;
        }
        public int WeaponID;

        public int bulletsLeft
        {
            get => _ammoModel.CurrentMagazine;
            set
            {
                _ammoModel.CurrentMagazine = value;
                EventBus.Publish(new LocalAmmoUpdatedEvent(_ammoModel.CurrentMagazine));
            }
        }
        public bool isAiming { get; set; }
        public bool isFiring { get; set; }

        public LauncherFirearm customWeapon;
        public float CrossHairScale = 8;
        public ShotInstanceMethod bulletInstanceMethod = ShotInstanceMethod.Pooled;
        public string BulletName = "bullet";
        public GameObject bulletPrefab;
        public GameObject grenade = null;
        public ParticleSystem muzzleFlash = null;
        public Transform muzzlePoint = null;
        public WeaponEffects weaponFX = null;
        public ParticleSystem shell = null;
        public GameObject impactEffect = null;
        public Vector3 AimPosition;
        public Vector3 aimRotation = Vector3.zero;
        public bool useSmooth = true;
        public float AimSmooth;
        public ShakePreset shakerPreset;
        [Range(0, 179)] public float aimZoom = 50;
        public bool CanAuto = true;
        public bool CanSemi = true;
        public bool CanSingle = true;
        public int pelletsPerShot = 10;
        public float delayForSecondFireSound = 0.45f;
        public int roundsPerBurst = 3;
        public float lagBetweenBurst = 0.5f;
        public List<GameObject> OnAmmoLauncher = new List<GameObject>();
        public bool ThrowByAnimation = false;
        public int impactForce = 50;
        public float bulletSpeed = 200.0f;
        public float bulletDropFactor = 1;
        public bool AutoReload = true;
        public bool m_AllowQuickFire = true;
        public ReloadPer reloadPer = ReloadPer.Bullet;
        public int bulletsPerClip = 50;
        public int numberOfClips = 5;
        public int maxNumberOfClips = 10;
        public float DelayFire = 0.85f;
        public float delayFireOnSprinting = 0.12f;
        public Vector2 spreadMinMax = new Vector2(1, 3);
        public float spreadAimMultiplier = 0.5f;
        public float spreadPerSecond = 0.2f;
        public float spread = 0.0f;
        public float decreaseSpreadPerSec = 0.5f;
        [HideInInspector] public bool isReloading = false;
        public float RecoilAmount = 5.0f;
        public float RecoilSpeed = 2;
        public bool SoundReloadByAnim = false;
        public AudioClip TakeSound;
        public AudioClip FireSound;
        public AudioClip DryFireSound;
        public AudioClip ReloadSound;
        public AudioClip ReloadSound2 = null;
        public AudioClip ReloadSound3 = null;
        public AudioSource DelaySource = null;
        public Renderer[] weaponRenderers = null;
        public PlayerConfig playerSettings;

        public int Damage { get => Info.Damage + extraDamage; set => extraDamage = value; }
        public int RemainingClips { get => _ammoModel.ReserveCount; set => _ammoModel.ReserveCount = value; }
        public float Zoom { get => aimZoom + extraZoom; set => extraZoom = value; }
        public int BulletsPerMagazine { get => bulletsPerClip + extraBullets; set => extraBullets = value; }
        public float MaxSpread { get => extraSpread; set => extraSpread = value; }
        public float WeaponWeight { get => Info.Weight + extraWeight; set => extraWeight = value; }
        public float WeaponRecoil { get => RecoilAmount + extraRecoil; set => extraRecoil = value; }
        public float AimSpeed { get => AimSmooth + extraAimSpeed; set => extraAimSpeed = value; }
        public float ReloadTime { get => Info.ReloadTime + extraReloadTime; set => extraReloadTime = value; }
        public float BulletSpeed { get => bulletSpeed + extraBulletSpeed; set => extraBulletSpeed = value; }
        public int Range { get => Info.Range + extraRange; set => extraRange = value; }
        public AudioClip FireAudioClip
        {
            get => FireSound;
            set => FireSound = _audioFx.ResolveFireClip(FireSound, value);
        }

        public float nextFireTime { get; set; }
        public Camera PlayerCamera { get; private set; }
        public bool BlockAimFoV { get; set; }
        public bool HasInfiniteAmmo => _ammoModel.HasInfiniteAmmo;
        public Action<bool> onWeaponRenderersActive;

        private bool _enable = true;
        public bool canBeTakenWhenIsEmpty = true;
        private bool alreadyKnife = false;
        private Camera WeaponCamera;
        private bool inReloadMode = false;
        private AmmunitionType AmmoType = AmmunitionType.Bullets;
        private bool isInitialized = false;
        private Transform _transform;
        public ShotData BulletSettings = new ShotData();
        public PlayerFPState FPState = PlayerFPState.Idle;
        public int extraDamage, extraBullets = 0;
        private Transform defaultMuzzlePoint = null;
        private float extraWeight, extraRecoil, extraAimSpeed, extraReloadTime, extraBulletSpeed, extraZoom, extraSpread = 0;
        private int extraRange = 0;
        private bool grenadeFired = false;
        private bool isBursting = false;
        private float lastShotTime = 0;
        private bool pendingFirstShot = false;
        private bool _canFire = false;
        private bool _canAim;
        private FirearmType currentGunType = FirearmType.None;

        private CancellationTokenSource weaponActions;
        private CancellationTokenSource reloadAction;

        private readonly IAmmoModule _ammoModel = new AmmoInventoryModel();
        private readonly SpreadRecoilModel _spreadModel = new SpreadRecoilModel();
        private readonly WeaponAimPresenter _aimPresenter = new WeaponAimPresenter();
        private readonly IWeaponView _audioFx = new WeaponAudioFxPresenter();

        private readonly IRecoilModule recoilModule = new WeaponRecoilModule();
        private Dictionary<WeaponBallistics, IBallisticsModule> ballisticsModules;
        private ITriggerModule triggerModule;
        private WeaponTrigger configuredTrigger;
        private WeaponBallistics configuredBallistics;

        protected virtual void Awake() => Initialized();

        public void Initialized()
        {
            if (isInitialized)
            {
                _audioFx.SyncFireVolume();
                return;
            }

            _transform = transform;
            playerSettings = PlayerReferences.playerSettings;
            _audioFx.Initialize(GetComponent<AudioSource>(), PlayerReferences.gunManager.GetFireAudioSource());
            PlayerCamera = PlayerReferences.playerCamera;

            _spreadModel.SetBaseRange(spreadMinMax.x, spreadMinMax.y);
            AmmoType = Services.Rules.AmmoType;
            Services.Reticle.Block = false;
            Setup();
            customWeapon?.Initialize(this);
            isInitialized = true;
        }

        protected virtual void OnEnable()
        {
            if (!isInitialized) return;

            _audioFx.PlayClip(TakeSound);
            CanFire = false;
            pendingFirstShot = false;
            ConfigureFirePipeline();
            UpdateUI();
            if (WeaponAnimation) Invoke(nameof(DrawComplete), WeaponAnimation.PlayTakeIn());
            else DrawComplete();

            EventBus.Subscribe<AmmoPickupQuery>(HandleAmmoPickupQuery);
            EventBus.Subscribe<RoundEndedEvent>(HandleRoundEnded);
            Services.Reticle.SetupCrosshairForWeapon(this);
            playerSettings?.DoSpawnWeaponRenderEffect(weaponRenderers);
            OnAmmoLauncher.ForEach(x => { x?.SetActive(true); });
        }

        protected virtual void OnDisable()
        {
            EventBus.Unsubscribe<AmmoPickupQuery>(HandleAmmoPickupQuery);
            EventBus.Unsubscribe<RoundEndedEvent>(HandleRoundEnded);
            alreadyKnife = false;
            if (PlayerCamera == null) PlayerCamera = PlayerReferences.playerCamera;
            CancelWeaponActions();
            if (isReloading) { inReloadMode = true; isReloading = false; }
            isAiming = false;
            isFiring = false;
            _aimPresenter.ResetAimState();
            ResetDefaultMuzzlePoint();
        }

    }
}
