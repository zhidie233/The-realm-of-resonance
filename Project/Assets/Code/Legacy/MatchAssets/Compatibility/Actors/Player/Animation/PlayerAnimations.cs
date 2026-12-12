using UnityEngine;
using System.Collections.Generic;
using Resonance.Foundation;
using Resonance.Core;
using Resonance.Combat;
using Resonance.World;
namespace Resonance.Actors
{

    public partial class PlayerAnimations : MonoBehaviour
    {
        [SerializeField] private Animator m_animator = null;
        public Animator Animator
        {
            get => m_animator;
            set => m_animator = value;
        }

        public PlayerState BodyState
        {
            get;
            set;
        } = PlayerState.Idle;

        public PlayerFPState FPState
        {
            get;
            set;
        } = PlayerFPState.Idle;
        public bool IsGrounded
        {
            get;
            set;
        }
        public Vector3 Velocity
        {
            get;
            set;
        } = Vector3.zero;
        public Vector3 LocalVelocity
        {
            get;
            set;
        } = Vector3.zero;

        public AnimationCurve dropTiltAngleCurve = AnimationCurve.Linear(0, 0, 1, 1);
        public float blendSmoothness = 10;

        public NetworkFirearm CurrentNetworkGun
        {
            get;
            set;
        }
        public bool useFootSteps { get; set; } = false;
        public float VelocityMagnitude
        {
            get;
            set;
        }

        private RaycastHit footRay;
        private float reloadSpeed = 1;
        private PlayerState lastBodyState = PlayerState.Idle;
        private Footstep footstep;
        private float deltaTime = 0.02f;
        private Transform m_Transform;
        private Dictionary<string, int> animatorHashes;
        private bool HitType = false;
        private FirearmType cacheWeaponType = FirearmType.Machinegun;
        private float vertical, horizontal;
        private Transform PlayerRoot;
        private float turnSpeed;
        private float TurnLerp = 0;
        private float lastYRotation;
        private float movementSpeed;
        private float timeSinceLastMove = 0;

        protected virtual void Awake()
        {
            m_Transform = transform;
            useFootSteps = ProjectConfigRoot.Instance.syncRemoteFootsteps;
            if (PlayerReferences != null) PlayerRoot = PlayerReferences.transform;
            if (useFootSteps)
            {
                footstep = PlayerReferences.PlayerLocomotionController.GetFootStep();
            }
            if (animatorHashes == null)
            {
                FetchHashes();
            }
        }

        protected virtual void OnEnable()
        {
            AnimatorReloadEvent.OnTPReload += OnTPReload;
        }

        protected virtual void OnDisable()
        {
            AnimatorReloadEvent.OnTPReload -= OnTPReload;
        }

        void FetchHashes()
        {
            animatorHashes = new Dictionary<string, int>();
            animatorHashes.Add("BodyState", Animator.StringToHash("BodyState"));
            animatorHashes.Add("Vertical", Animator.StringToHash("Vertical"));
            animatorHashes.Add("Horizontal", Animator.StringToHash("Horizontal"));
            animatorHashes.Add("Speed", Animator.StringToHash("Speed"));
            animatorHashes.Add("Turn", Animator.StringToHash("Turn"));
            animatorHashes.Add("isGround", Animator.StringToHash("isGround"));
            animatorHashes.Add("UpperState", Animator.StringToHash("UpperState"));
            animatorHashes.Add("Move", Animator.StringToHash("Move"));
            animatorHashes.Add("GunType", Animator.StringToHash("GunType"));
        }

        void OnTPReload(bool enter, Animator theAnimator, AnimatorStateInfo stateInfo)
        {
            if (theAnimator != Animator || CurrentNetworkGun == null || CurrentNetworkGun.LocalGun == null) return;

            float duration = CurrentNetworkGun.LocalGun != null ? CurrentNetworkGun.LocalGun.GetReloadTime() : CurrentNetworkGun.Info.ReloadTime;
            reloadSpeed = enter ? (stateInfo.length / duration) : 1;
            Animator.SetFloat("ReloadSpeed", reloadSpeed);
        }

        protected virtual void Update()
        {
            deltaTime = Time.deltaTime;
            ControllerInfo();
            Animate();
            UpperControl();
            UpdateFootstep();
            DropPlayerAngle();
        }

        void ControllerInfo()
        {
            if (PlayerRoot != null)
                LocalVelocity = PlayerRoot.InverseTransformDirection(Velocity);

            float lerp = deltaTime * blendSmoothness;
            vertical = Mathf.Lerp(vertical, LocalVelocity.z, lerp);
            horizontal = Mathf.Lerp(horizontal, LocalVelocity.x, lerp);

            VelocityMagnitude = Velocity.magnitude;
            movementSpeed = Mathf.Lerp(movementSpeed, VelocityMagnitude, lerp);

            if (VelocityMagnitude > 0.1f)
            {
                timeSinceLastMove = Time.time;
            }

            turnSpeed = Mathf.DeltaAngle(lastYRotation, PlayerRoot.localEulerAngles.y);
            TurnLerp = Mathf.Lerp(TurnLerp, turnSpeed, lerp);

            if (BodyState != PlayerState.Idle || Time.time - timeSinceLastMove < 1)
            {
                TurnLerp = 0;
            }

            if (Time.frameCount % 7 == 0) lastYRotation = PlayerRoot.localEulerAngles.y;
        }

        void Animate()
        {
            if (Animator == null)
                return;

            CheckPlayerStates();

            Animator.SetInteger(animatorHashes["BodyState"], (int)BodyState);
            Animator.SetFloat(animatorHashes["Vertical"], vertical);
            Animator.SetFloat(animatorHashes["Horizontal"], horizontal);
            Animator.SetFloat(animatorHashes["Speed"], movementSpeed);
            Animator.SetFloat(animatorHashes["Turn"], TurnLerp);
            Animator.SetBool(animatorHashes["isGround"], IsGrounded);
        }

        void CheckPlayerStates()
        {
            if (BodyState != lastBodyState)
            {
                if (lastBodyState == PlayerState.Sliding && BodyState != PlayerState.Sliding)
                {
                    Animator.CrossFade(animatorHashes["Move"], 0.2f, 0);
                }
                if (BodyState == PlayerState.Sliding)
                {
                    Animator.Play("Slide", 0, 0);
                }
                else if (OnEnterPlayerState(PlayerState.Dropping))
                {
                    Animator.Play("EmptyUpper", 1, 0);
                }
                else if (OnEnterPlayerState(PlayerState.Gliding))
                {
                    Animator.Play("EmptyUpper", 1, 0);
                    Animator.CrossFade("gliding-1", 0.33f, 0);
                }

                if (OnExitPlayerState(PlayerState.Dropping))
                {
                    m_Transform.localRotation = Quaternion.identity;
                }

                lastBodyState = BodyState;
            }
        }

        public bool OnEnterPlayerState(PlayerState playerState)
        {
            if (BodyState == playerState && lastBodyState != playerState)
            {
                return true;
            }
            return false;
        }

        public bool OnExitPlayerState(PlayerState playerState)
        {
            if (lastBodyState == playerState && BodyState != playerState)
            {
                return true;
            }
            return false;
        }

        void UpperControl()
        {
            int _fpState = (int)FPState;
            if (_fpState == 9) { _fpState = 1; }
            Animator.SetInteger(animatorHashes["UpperState"], _fpState);
        }

        void DropPlayerAngle()
        {
            if (BodyState != PlayerState.Dropping) return;

            Vector3 pangle = m_Transform.localEulerAngles;
            float tilt = dropTiltAngleCurve.Evaluate(Mathf.Clamp01(VelocityMagnitude / (PlayerReferences.PlayerLocomotionController.GetSpeedOnState(PlayerState.Dropping) - 10)));
            pangle.x = Mathf.Lerp(0, 70, tilt);
            m_Transform.localRotation = Quaternion.Slerp(m_Transform.localRotation, Quaternion.Euler(pangle), deltaTime * 4);
        }

        void ResetHandsIK() { PlayerReferences.playerIK.ControlArmsWithIK = true; }

        public FirearmType GetCurrentWeaponType() { return cacheWeaponType; }

        private PlayerRig _playerReferences = null;
        private PlayerRig PlayerReferences
        {
            get
            {
                if (_playerReferences == null) _playerReferences = transform.GetComponentInParent<PlayerRig>();
                return _playerReferences;
            }
        }
    }
}
