using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using System.Collections.Generic;
using UnityEngine;
using Resonance.Foundation;
using Resonance.Core;
using Resonance.Actors;
using Resonance.Match;
using Resonance.Multiplayer;
using Resonance.World;
using Resonance.UI;
using Resonance.Domain.Match;
namespace Resonance.Combat
{

    public partial class FirearmInventory : MonoBehaviour
    {
        private MatchSceneServices services;
        private MatchSceneServices Services => services ??= MatchSceneServices.ForActor(gameObject);

        [Header("武器列表")]
        public List<FirearmController> AllGuns = new List<FirearmController>();
        [HideInInspector] public List<FirearmController> PlayerEquip = new List<FirearmController>();
        [Header("玩家职业")]
        public PlayerClassPreset m_VanguardClass;
        public PlayerClassPreset m_ArtificerClass;
        public PlayerClassPreset m_PathfinderClass;
        public PlayerClassPreset m_GuardianClass;
        [Header("设置")]
        public int currentWeaponIndex = 0;
        public float SwitchTime = 1;
        public float PickUpTime = 2.5f;
        public ChangeWeaponStyle changeWeaponStyle = ChangeWeaponStyle.HideAndDraw;
        [Header("引用")]
        public Animator HeadAnimator;
        public AudioClip SwitchFireAudioClip;
        public FirearmController CurrentGun { get; set; }
        public bool CanSwitch { get; set; } = true;

        public bool isGameStarted { get; set; }
        public SwapOnPickup EquipPickUpMode { get; set; } = SwapOnPickup.Always;

        private int PreviousGun = 0;
        private bool isFastFire = false;
        public bool ObservedComponentsFoldoutOpen = false;
        private AudioSource ASource, fireAudioSource;

        protected virtual void Awake()
        {
            ASource = GetComponent<AudioSource>();
            isGameStarted = MatchTimeManager.HaveTimeStarted();
            SetupEquipment();
        }

        private void Start()
        {
            foreach (FirearmController g in PlayerEquip) { g?.Setup(true); }
            foreach (FirearmController guns in AllGuns) { guns.gameObject?.SetActive(false); }
            Services.Equipment?.SetEquipment(PlayerEquip);
            EquipPickUpMode = Services.Rules.swapOnPickupMode;
            var firstWeapon = PlayerEquip[currentWeaponIndex];
            TakeWeapon(firstWeapon);

            if (firstWeapon != null)
                EventBus.Publish(new WeaponSwitchedEvent(firstWeapon.WeaponID));

            if (Services.Game.GameMatchState == MatchState.Waiting && !Services.Game.FirstSpawnDone)
            {
                BlockWeaponTable();
            }
        }
        void SetupEquipment()
        {
            var actor = GetComponentInParent<PlayerConfig>();
            var currentClass = actor != null
                ? PlayerConfig.ReadClass(actor.photonView.InstantiationData)
                : PlayerClassSelection.Read();
            var pcl = GetClassPreset(currentClass);
            if (pcl == null)
            {
                Debug.LogError($"职业 {currentClass} 尚未指定职业预设。");
                return;
            }
            AddWeaponToSlot(0, GetGunOnListById(pcl.Primary), true);
            AddWeaponToSlot(1, GetGunOnListById(pcl.Secondary), true);
            AddWeaponToSlot(2, GetGunOnListById(pcl.Lethal), true);
            AddWeaponToSlot(3, GetGunOnListById(pcl.Perks), true);

            for (int i = 0; i < PlayerEquip.Count; i++)
            {
                if (PlayerEquip[i] == null) continue;
                PlayerEquip[i].Initialized();
            }
        }

        internal PlayerClassPreset GetClassPreset(PlayerClass playerClass)
        {
            return playerClass switch
            {
                PlayerClass.Vanguard => m_VanguardClass,
                PlayerClass.Pathfinder => m_PathfinderClass,
                PlayerClass.Artificer => m_ArtificerClass,
                PlayerClass.Guardian => m_GuardianClass,
                _ => null,
            };
        }

        protected virtual void OnEnable()
        {
            EventBus.Subscribe<WeaponPickedUpEvent>(OnEvt_onPickUpGun_PickUpGun);
            EventBus.Subscribe<MatchStartedEvent>(OnEvt_onMatchStart_OnMatchStart);
            EventBus.Subscribe<GameSettingsChangedEvent>(OnEvt_onGameSettingsChange_OnGameSettingsChanged);
        }

        protected virtual void OnDisable()
        {
            EventBus.Unsubscribe<WeaponPickedUpEvent>(OnEvt_onPickUpGun_PickUpGun);
            EventBus.Unsubscribe<MatchStartedEvent>(OnEvt_onMatchStart_OnMatchStart);
            EventBus.Unsubscribe<GameSettingsChangedEvent>(OnEvt_onGameSettingsChange_OnGameSettingsChanged);
        }

        protected virtual void Update()
        {
            if (!Services.Menu.isCursorLocked)
                return;

            InputControl();
            CurrentGun = PlayerEquip[currentWeaponIndex];
        }

        void InputControl()
        {
            if (!CanSwitch || Services.Rules.isChatOpen)
                return;

            if (GameInput.WeaponSlot(1))
            {
                ChangeCurrentWeaponTo(0);
            }
            else if (GameInput.WeaponSlot(2))
            {
                ChangeCurrentWeaponTo(1);
            }
            else if (GameInput.WeaponSlot(3))
            {
                ChangeCurrentWeaponTo(2);
            }
            else if (GameInput.WeaponSlot(4))
            {
                ChangeCurrentWeaponTo(3);
            }
            if (GameInput.QuickMelee() && PlayerEquip[3] != null && PlayerEquip[3].m_AllowQuickFire && currentWeaponIndex != 3 && !isFastFire)
            {
                DoFastKnifeShot();
            }
            if (GameInput.QuickNade() && PlayerEquip[2] != null && PlayerEquip[2].AllowQuickFire() && currentWeaponIndex != 2 && !isFastFire)
            {
                DoSingleGrenadeThrow();
            }

            if (PlayerEquip.Count <= 0 || PlayerEquip == null)
                return;
            if (InputHandler.isButtonDown("NextWeapon"))
            {
                SwitchNext();
            }
            if (InputHandler.isButtonDown("PreviousWeapon"))
            {
                SwitchPrevious();
            }
        }

        public FirearmController GetGunOnListById(int id)
        {
            FirearmController gun = null;
            if (AllGuns.Exists(x => x != null && x.WeaponID == id))
            {
                gun = AllGuns.Find(x => x.WeaponID == id);
            }
            else
            {
                Debug.LogError($"第一人称武器 {id} 未集成到玩家预制体“{Services.Game.LastInstancedPlayerPrefabName}”。");
            }
            return gun;
        }
        public void OnGameSettingsChanged()
        {
            if (RuntimeServices.Settings == null) return;
            float fov = (float)RuntimeServices.Settings.GetSettingOf("武器FOV");
            foreach (var item in PlayerEquip)
            {
                if (item == null) continue;
                item.SetDefaultWeaponCameraFOV(fov);
            }
        }
        private void AddWeaponToSlot(int slot, FirearmController weapon, bool addSlotIfNotExist = false)
        {
            if (PlayerEquip == null) PlayerEquip = new List<FirearmController>();
            if (PlayerEquip.Count - 1 < slot)
            {
                if (!addSlotIfNotExist)
                {
                    Debug.LogWarning($"武器槽位 {slot} 尚未预分配。");
                    return;
                }
                else
                {
                    while (PlayerEquip.Count - 1 < slot)
                    {
                        PlayerEquip.Add(null);
                    }
                }
            }
            PlayerEquip[slot] = weapon;
        }
        private Vector3 GetThrowPosition()
        {
            return playerReferences.PlayerCameraTransform.TransformPoint(Vector3.forward * 0.55f);
        }
        private Vector3 GetThrowDirection()
        {
            return playerReferences.PlayerCameraTransform.forward;
        }
        public void HeadAnimation(int state, float speed)
        {
            if (HeadAnimator == null)
                return;
            switch (state)
            {
                case 0:
                    HeadAnimator.SetInteger("Reload", 0);
                    break;
                case 1:
                    HeadAnimator.SetInteger("Reload", 1);
                    break;
                case 2:
                    HeadAnimator.SetInteger("Reload", 2);
                    break;
                case 3:
                    HeadAnimator.Play("Insert", 0, 0);
                    break;
            }
        }
        public void PlaySound(int id)
        {
            if (ASource == null) return;
            if (id == 0)
            {
                if (SwitchFireAudioClip == null) return;
                ASource.clip = SwitchFireAudioClip;
                ASource.Play();
            }
        }
        public AudioSource GetFireAudioSource()
        {
            if (fireAudioSource == null)
            {
                fireAudioSource = gameObject.AddComponent<AudioSource>();
                fireAudioSource.loop = false;
                fireAudioSource.playOnAwake = false;
            }
            return fireAudioSource;
        }
        public FirearmController GetCurrentWeapon()
        {
            if (CurrentGun == null)
            {
                return PlayerEquip[currentWeaponIndex];
            }
            else
            {
                return CurrentGun;
            }
        }
        public int GetCurrentWeaponID
        {
            get
            {
                if (GetCurrentWeapon() == null) { return -1; }
                return GetCurrentWeapon().WeaponID;
            }
        }
        void OnMatchStart() { isGameStarted = true; }
        public bool HasAWeaponActive()
        {
            foreach (var item in PlayerEquip)
            {
                if (item == null) continue;
                if (item.gameObject.activeSelf) return true;
            }
            return false;
        }
        private PlayerRig _playerReferences;
        public PlayerRig playerReferences
        {
            get
            {
                if (_playerReferences == null) _playerReferences = GetComponentInParent<PlayerRig>();
                return _playerReferences;
            }
        }
        [System.Serializable]
        public enum ChangeWeaponStyle
        {
            HideAndDraw,
            CounterStrike,
            HideCompletelyAndThenDraw,
        }
        private void OnEvt_onPickUpGun_PickUpGun(WeaponPickedUpEvent e) => PickUpGun(e.Data);
        private void OnEvt_onMatchStart_OnMatchStart(MatchStartedEvent e) => OnMatchStart();
        private void OnEvt_onGameSettingsChange_OnGameSettingsChanged(GameSettingsChangedEvent e) => OnGameSettingsChanged();
    }
}
