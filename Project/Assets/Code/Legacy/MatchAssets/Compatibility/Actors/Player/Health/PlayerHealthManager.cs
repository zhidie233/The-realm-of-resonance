using Photon.Pun;
using Photon.Realtime;
using System;
using Cysharp.Threading.Tasks;
using UnityEngine;
using Resonance.Foundation;
using Resonance.Domain.Actors;
using Resonance.Core;
using Resonance.Combat;
using Resonance.Bots;
using Resonance.Match;
using Resonance.Multiplayer;
using Resonance.World;
using Resonance.UI;
namespace Resonance.Actors
{

    public partial class PlayerHealthManager : PlayerHealthManagerBase
    {
        private MatchSceneServices services;
        private MatchSceneServices Services => services ??= MatchSceneServices.ForActor(gameObject);

        [Header("Settings")]
        [Range(0, 100)] public int health = 100;
        [Range(1, 100)] public int maxHealth = 100;
        [Range(1, 10)] public float StartRegenerateIn = 4f;
        [Range(1, 5)] public float RegenerationSpeed = 3f;
        [Range(10, 100)] public int RegenerateUpTo = 100;

        [Header("GUI")]
        public Gradient HealthColorGradient;
        [Header("Shake")]
        [ScriptableDrawer] public ShakePreset damageShakerPreset;

        [Header("Effects")]
        public AudioClip[] HitsSound;
        [SerializeField] private AudioClip[] InjuredSounds = null;

        private bool m_autoHealthRecovery = false;
        public bool autoHealthRecovery { get => m_autoHealthRecovery; set => m_autoHealthRecovery = value; }

        const string FallMethod = "FallDown";
        private CharacterController m_CharacterController;
        private bool isDead = false;
        private string lastDamageGiverActor;
        private int KillReward, ScorePerHeadshot;
        private PlayerNetworkHandler PlayerSync;
        private float TimeToRegenerate = 4;
        private FirearmInventory GunManager;
        private bool isSubscribed = false;
        private int protectTime;
        private AttributeSet attributes;
        private AttributeSet Attributes => attributes ??= ActorScope.GetAttributes(gameObject);
        private RepeatHitDamage repeatHitDamage;
        private CanvasGroup DamageAlpha;
        private float damageAlphaValue, uiFadeDelay = 0;
        private Team thisPlayerTeam = Team.None;
        private bool showIndicator = false;
        private float nextHealthSend = 0;
        private PlayerRig playerReferences;
        private int currentHealth = 100;

        protected virtual void Awake()
        {
            if (!PhotonNetwork.IsConnected) return;

            playerReferences = GetComponent<PlayerRig>();
            m_CharacterController = playerReferences.characterController;
            PlayerSync = playerReferences.playerNetwork;
            GunManager = playerReferences.gunManager;
            DamageAlpha = Services.Hud.PlayerUI.DamageAlpha;
            m_autoHealthRecovery = Services.Rules.autoHealthRecovery;
            protectTime = Services.Rules.spawnShieldTime;
            showIndicator = Services.Rules.hitDirectionIndicator;
        }

        void Start()
        {
            if (!isConnected)
                return;

            currentHealth = health;
            thisPlayerTeam = (Team)photonView.InstantiationData[0];
            if (isMine)
            {
                RuntimeServices.LocalPlayer.IsAlive = true;
                gameObject.name = PhotonNetwork.NickName;
                UpdateUI();
            }
            if (protectTime > 0)
            {
                Attributes.Apply(new GameplayEffect(GameplayTag.SpawnProtection, protectTime, 0,
                    GameplayTagGroup.None), Time.timeAsDouble);
                InvokeRepeating(nameof(OnProtectCount), 1, 1);
            }
        }

        protected virtual void OnEnable()
        {
            if (this.isMine)
            {
                GameController.LocalPlayerViewID = this.photonView.ViewID;
                EventBus.Subscribe<HealthPickedUpEvent>(OnEvt_onPickUpHealth_OnPickUp);
                EventBus.Subscribe<RoundEndedEvent>(OnEvt_onRoundEnd_OnRoundEnd);
                NetworkCallbacks.PlayerEnteredRoom += OnPhotonPlayerConnected;
                isSubscribed = true;
            }
        }

        protected virtual void OnDisable()
        {
            if (isSubscribed)
            {
                EventBus.Unsubscribe<HealthPickedUpEvent>(OnEvt_onPickUpHealth_OnPickUp);
                EventBus.Unsubscribe<RoundEndedEvent>(OnEvt_onRoundEnd_OnRoundEnd);
                NetworkCallbacks.PlayerEnteredRoom -= OnPhotonPlayerConnected;
                isSubscribed = false;
            }
            if (repeatHitDamage != null) CancelRepeatHit();
        }

        protected virtual void Update()
        {
            if (isMine)
            {
                ApplyPeriodicDamage();
                DamageUI();
                RegenerateHealth();
            }
        }

        private void OnEvt_onPickUpHealth_OnPickUp(HealthPickedUpEvent e) => OnPickUp(e.Amount);
        private void OnEvt_onRoundEnd_OnRoundEnd(RoundEndedEvent e) => OnRoundEnd();
    }
}
