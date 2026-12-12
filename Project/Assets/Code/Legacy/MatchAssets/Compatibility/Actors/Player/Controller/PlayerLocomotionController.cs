using System;
using System.Collections;
using UnityEngine;
using Resonance.Foundation;
using Resonance.Domain.Actors;
using Resonance.Core;
using Resonance.Match;
using Resonance.World;
using Resonance.UI;
using Resonance.Multiplayer;
namespace Resonance.Actors
{

    public partial class PlayerLocomotionController : NetworkActorBehaviour
    {
        private MatchSceneServices services;
        private MatchSceneServices Services => services ??= MatchSceneServices.ForActor(gameObject);

        public PlayerState State 
        {
            get; 
            set; 
        } = PlayerState.Idle;
        private PlayerLocomotionController _gameController = null;
        public PlayerLocomotionController GameController
        {
            get
            {
                if (_gameController == null) TryGetComponent(out _gameController);
                return _gameController;
            }
        }

        [Header("设置")]
        public float WalkSpeed = 4.5f;
        public float runSpeed = 8;
        public float stealthSpeed = 1;
        public float crouchSpeed = 2;
        public float slideSpeed = 10;
        public float climbSpeed = 1f;
        public float jumpSpeed;
        public float acceleration = 9;
        public float slopeFriction = 3f;

        public float crouchTransitionSpeed = 0.25f;
        public float crouchHeight = 1.4f;

        public bool canSlide = true;
        [Range(0.2f, 1.5f)] public float slideTime = 0.75f;
        [Range(1, 12)] public float slideFriction = 10;
        [Range(0.1f, 2.5f)] public float slideCoolDown = 1.2f;
        public float slideCameraTiltAngle = -22;

        [Range(0, 2)] public float JumpMinRate = 0.82f;
        public float jumpMomentumBooster = 2;
        public float momentumDecaySpeed = 5;
        [Range(0, 2)] public float AirControlMultiplier = 0.8f;
        public float m_StickToGroundForce;
        public float m_GravityMultiplier;

        [GameToggle] public bool RunFovEffect = true;
        public float runFOVAmount = 8;
        [GameToggle] public bool KeepToCrouch = true;
        public bool canStealthMode = true;
        [Header("坠落伤害")]
        [GameToggle] public bool FallDamage = true;
        [Range(0.1f, 5f)]
        public float SafeFallDistance = 3;
        [Range(3, 25)]
        public float DeathFallDistance = 15;
        public PlayerRunToAimBehavior runToAimBehavior = PlayerRunToAimBehavior.StopRunning;
        [Header("空中控制")]
        public float dropControlSpeed = 25;
        public Vector2 dropTiltSpeedRange = new Vector2(20, 60);
        [Header("鼠标视角")] 
        public MouseLook mouseLook;
        public Transform headRoot;
        public Transform CameraRoot;
        [Header("头部摇晃")]
        [Range(0, 1.2f)] public float headBobMagnitude = 0.9f;
        public float headVerticalBobMagnitude = 0.4f;
        public LerpControlledBob m_JumpBob = new LerpControlledBob();
        [Header("脚步声")]
        public Footstep footstep;
        public AudioClip jumpSound;
        public AudioClip landSound;
        public AudioClip slideSound;
        [Header("界面")]
        public Sprite StandIcon;
        public Sprite CrouchIcon;

        public float RunFov { get; set; } = 0;
        public CollisionFlags m_CollisionFlags { get; set; }
        public Vector3 Velocity { get; set; }
        public float VelocityMagnitude { get; set; }
        public bool isControllable { get; set; } = true;

        private bool hasPlatformJump = false;
        private float PlatformJumpForce = 0;
        private bool _jump, jumpPressed;
        private Vector2 _input = new Vector2();
        private Vector3 targetDirection, moveDirection = Vector3.zero;
        private bool _previouslyGrounded = true;
        private bool _jumping = false;
        private AudioSource _audioSource;
        private bool Finish = false;
        private Vector3 defaultCameraRPosition;
        private bool isAiming = false;
        private bool MoveToStarted = false;
        private CharacterController _characterController;
        private float lastJumpTime = 0;
        private float WeaponWeight = 1;
        private Transform _transform;
        private RaycastHit[] SurfaceRay = new RaycastHit[1];
        private Vector3 desiredMove, momentum = Vector3.zero;
        private float VerticalInput, HorizontalInput;
        private float capsuleRadius;
        private readonly Vector3 feetPositionOffset = new Vector3(0, 0.8f, 0);
        private PlayerRig playerReferences;
        private PlayerState lastState = PlayerState.Idle;
        private Vector3 surfaceNormal, surfacePoint = Vector3.zero;
        private float defaultStepOffset = 0.4f;
        private float desiredSpeed = 4;
        private float defaultHeight = 2;
        private bool overrideNextLandEvent = false;

        private readonly StanceDriver _stanceDriver = new StanceDriver();
        private readonly LadderDriver _ladderDriver = new LadderDriver();
        private readonly AirborneMotionTracker _airborneTracker = new AirborneMotionTracker();
        private AttributeSet attributes;
        private AttributeSet Attributes => attributes ??= ActorScope.GetAttributes(gameObject);

        public float EffectiveJumpSpeed => Attributes.Evaluate(GameplayAttribute.JumpSpeed, jumpSpeed);

        public void SetJumpSpeedOverride(float? overrideSpeed, float gravityFactor = 1)
        {
            if (!overrideSpeed.HasValue)
            {
                ClearJumpSpeedOverride();
                return;
            }

            Attributes.Apply(new GameplayEffect(GameplayTag.LowGravity, double.PositiveInfinity, 0,
                GameplayTagGroup.Gravity,
                new AttributeModifier(GameplayAttribute.JumpSpeed, ModifierOperation.Override, overrideSpeed.Value),
                new AttributeModifier(GameplayAttribute.Gravity, ModifierOperation.Multiply, gravityFactor)),
                Time.timeAsDouble);
        }

        public void ClearJumpSpeedOverride() => Attributes.Remove(GameplayTag.LowGravity);

        private bool Crouching { get => _stanceDriver.IsCrouching; set => _stanceDriver.IsCrouching = value; }
        private bool forcedCrouch { get => _stanceDriver.ForcedCrouch; set => _stanceDriver.ForcedCrouch = value; }
        private bool lastCrouchState { get => _stanceDriver.LastCrouchState; set => _stanceDriver.LastCrouchState = value; }
        private float slideForce { get => _stanceDriver.SlideForce; set => _stanceDriver.SlideForce = value; }
        private float lastSlideTime { get => _stanceDriver.LastSlideTime; set => _stanceDriver.LastSlideTime = value; }
        private bool isClimbing => _ladderDriver.IsClimbing;
        private ClimbableLadder _ladder => _ladderDriver.CurrentLadder;
        private bool JumpImmune { get => _airborneTracker.JumpImmune; set => _airborneTracker.JumpImmune = value; }

        protected virtual void Awake()
        {
            if (!photonView.IsMine)
                return;

            _transform = transform;
            playerReferences = GetComponent<PlayerRig>();
            _characterController = playerReferences.characterController;
            defaultCameraRPosition = CameraRoot.localPosition;
            _audioSource = gameObject.AddComponent<AudioSource>();
            mouseLook.Init(_transform, headRoot);
            lastJumpTime = Time.time;
            defaultStepOffset = _characterController.stepOffset;
            capsuleRadius = _characterController.radius * 0.5f;
            defaultHeight = _characterController.height;
            isControllable = MatchTimeManager.HaveTimeStarted();
        }

        protected virtual void OnEnable()
        {
            EventBus.Subscribe<RoundEndedEvent>(HandleRoundEnded);
            EventBus.Subscribe<WeaponSwitchedEvent>(HandleWeaponSwitched);
            EventBus.Subscribe<MatchStartedEvent>(HandleMatchStarted);
            EventBus.Subscribe<GameSettingsChangedEvent>(HandleGameSettingsChanged);
            EventBus.Subscribe<LocalAimChangedEvent>(HandleLocalAimChanged);
        }

        protected virtual void OnDisable()
        {
            m_JumpBob.Stop();
            _stanceDriver.CancelCrouchTransition();
            EventBus.Unsubscribe<RoundEndedEvent>(HandleRoundEnded);
            EventBus.Unsubscribe<WeaponSwitchedEvent>(HandleWeaponSwitched);
            EventBus.Unsubscribe<MatchStartedEvent>(HandleMatchStarted);
            EventBus.Unsubscribe<GameSettingsChangedEvent>(HandleGameSettingsChanged);
            EventBus.Unsubscribe<LocalAimChangedEvent>(HandleLocalAimChanged);
        }

        protected virtual void Update()
        {
            Velocity = _characterController.velocity;
            VelocityMagnitude = Velocity.magnitude;

            if (Finish) return;

            MovementInput();
            CheckStates();
        }

        protected virtual void LateUpdate()
        {
            UpdateMouseLook();

            if (Finish) return;
            if (_characterController == null || !_characterController.enabled) return;

            moveDirection = Vector3.Lerp(moveDirection, targetDirection, acceleration * Time.deltaTime);
            m_CollisionFlags = _characterController.Move(moveDirection * Time.deltaTime);
        }
        public void FixedUpdate()
        {
            if (Finish || _characterController == null || !_characterController.enabled || MoveToStarted)
                return;
            GroundDetection();
            if (Services.Menu.isCursorLocked && !Services.Rules.isChatOpen)
            {
                GetInput(out float s);
                desiredSpeed = Mathf.Lerp(desiredSpeed, s, Time.fixedDeltaTime * 8);
                speed = desiredSpeed;
            }
            else if (State != PlayerState.Sliding)
            {
                _input = Vector2.zero;
            }
            StepLocomotion();
        }

        private void OnStateChanged(PlayerState from, PlayerState to)
        {
            if (from == PlayerState.Crouching || to == PlayerState.Crouching)
            {
                DoCrouchTransition();
            }
            else if (from == PlayerState.Sliding || to == PlayerState.Sliding)
            {
                DoCrouchTransition();
            }
            EventBus.Publish(new LocalPlayerStateChangedEvent(from, to));
        }
    }
}
