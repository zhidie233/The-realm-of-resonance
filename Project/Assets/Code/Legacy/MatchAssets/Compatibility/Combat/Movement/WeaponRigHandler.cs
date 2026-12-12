using Cysharp.Threading.Tasks;
using System;
using System.Threading;
using UnityEngine;
using Resonance.Foundation;
using Resonance.Core;
using Resonance.Actors;
namespace Resonance.Combat
{
    public partial class WeaponRigHandler : MonoBehaviour
    {
        [Flags]
        public enum AnimationFlags
        {
            None = 0,
            Aiming = 1,
            QuickFire = 2,
            SplitReload = 4,
        }

        public enum WeaponRigType : short
        {
            TakeIn,
            TakeOut,
            Reload,
            Fire,
            AimFire,
        }

        public AnimationType m_AnimationType = AnimationType.Animation;
        public FireBlendMethod fireBlendMethod = FireBlendMethod.FireSpeed;
        public AnimationClip DrawName;
        public AnimationClip TakeOut;
        public AnimationClip SoloFireClip;
        public AnimationClip[] FireAnimations;
        public AnimationClip FireAimAnimation;
        public AnimationClip ReloadName;
        public AnimationClip IdleClip;
        [Range(0.1f, 5)] public float FireSpeed = 1.0f;
        [Range(0.1f, 5)] public float DrawSpeed = 1.0f;
        [Range(0.1f, 5)] public float HideSpeed = 1.0f;
        public AnimationClip StartReloadAnim;
        public AnimationClip InsertAnim;
        public AnimationClip AfterReloadAnim;
        [Range(0.1f, 5)] public float InsertSpeed = 1.0f;
        public AnimationClip QuickFireAnim;
        public ParticleSystem[] Particles;
        [Range(1, 10)] public float ParticleRate = 5;
        public bool HasParticles = false;
        public bool AnimatedMovements = false;
        public bool DrawAfterFire = false;

        public AudioClip Reload_1;
        public AudioClip Reload_2;
        public AudioClip Reload_3;
        public AudioClip m_Fire;

        private FirearmInventory GunManager;
        private bool cancelReload = false;
        private CancellationTokenSource animationTasks;
        private PlayerRig playerReferences;
        private AudioSource m_source;
        private FirearmType gunType = FirearmType.Machinegun;
        [NonSerialized] private FirearmController m_linkWeapon = null;
        public FirearmController ParentGun
        {
            get
            {
                if (m_linkWeapon == null)
                {
                    m_linkWeapon = transform.GetComponentInParent<FirearmController>(true);
                }
                return m_linkWeapon;
            }
        }

        void Awake()
        {
            gunType = ParentGun.Info.Type;
            GunManager = transform.GetComponentInParent<FirearmInventory>();
            playerReferences = GunManager.playerReferences;

            m_source = GetComponent<AudioSource>();
            if (m_source == null)
            {
                m_source = gameObject.AddComponent<AudioSource>();
                m_source.playOnAwake = false;
            }
        }

        void OnEnable()
        {
            animationTasks = CancellationTokenSource.CreateLinkedTokenSource(destroyCancellationToken);
            if (m_AnimationType == AnimationType.Animation)
            {
                Anim.wrapMode = WrapMode.Once;
            }
            else
            {
                if (AnimatedMovements) { playerReferences.weaponBob.AnimatedThis(UpdateAnimated, true); } else { playerReferences.weaponBob.AnimatedThis(null, false); }
                EventBus.Subscribe<LocalAimChangedEvent>(OnEvt_onLocalAimChanged_OnAim);
            }
        }

        private void OnDisable()
        {
            animationTasks?.Cancel();
            animationTasks?.Dispose();
            animationTasks = null;
            cancelReload = false;
            if (m_AnimationType == AnimationType.Animator)
            {
                EventBus.Unsubscribe<LocalAimChangedEvent>(OnEvt_onLocalAimChanged_OnAim);
            }
        }

        void OnAim(bool isAiming)
        {
            if (m_AnimationType == AnimationType.Animator)
            {
                if (!isAiming || ParentGun.FPState == PlayerFPState.Reloading) return;

                animator.Play("Idle", 0, 0);
            }
        }

        public float PlayFire(AnimationFlags flags = AnimationFlags.None)
        {
            switch (gunType)
            {
                case FirearmType.Knife:
                    return KnifeFire(flags.IsEnumFlagPresent(AnimationFlags.QuickFire));
                case FirearmType.Grenade:
                    return FireGrenade(flags.IsEnumFlagPresent(AnimationFlags.QuickFire));
                default:
                    if (!flags.IsEnumFlagPresent(AnimationFlags.Aiming))
                        return Fire();
                    else return AimFire();
            }
        }

        public void PlayReload(float reloadTime, int[] data, AnimationFlags flags = AnimationFlags.None, Action onFinish = null)
        {
            if (flags.IsEnumFlagPresent(AnimationFlags.SplitReload))
                SplitReload(reloadTime, data[0]);
            else
                Reload(reloadTime);
        }

        public float PlayTakeIn()
        {
            return DrawWeapon();
        }

        public float PlayTakeOut()
        {
            return HideWeapon();
        }

        public void CancelAnimation(WeaponRigType animationType)
        {
            if (animationType == WeaponRigType.Reload) cancelReload = true;
        }

        public float GetAnimationDuration(WeaponRigType animationType, float[] data = null)
        {
            switch (animationType)
            {
                case WeaponRigType.Fire:
                    return GetFireLength;
                case WeaponRigType.AimFire:
                    return FireAimAnimation.length / FireSpeed;
                case WeaponRigType.TakeIn:
                    return DrawName.length / DrawSpeed;
                case WeaponRigType.TakeOut:
                    return TakeOut.length / HideSpeed;
                case WeaponRigType.Reload:
                    if (ParentGun.reloadPer == FirearmController.ReloadPer.Magazine)
                        return ReloadName.length / ParentGun.Info.ReloadTime;
                    else
                    {
                        float insertD = InsertAnim.length / InsertSpeed;
                        if (data != null && data.Length > 0)
                        {
                            insertD = insertD * data[0];
                        }
                        return StartReloadAnim.length + AfterReloadAnim.length + insertD;
                    }
                default:
                    return 0;
            }
        }

        void UpdateAnimated(PlayerState playerState)
        {
            if (AnimatedMovements)
            {
                float speedPercentage = playerReferences.PlayerLocomotionController.VelocityMagnitude / playerReferences.PlayerLocomotionController.GetSpeedOnState(PlayerState.Running, true);
                animator.SetFloat("Speed", speedPercentage);
                animator.SetInteger("PlayerState", (int)playerState);

                if (speedPercentage > 0.55f && ParentGun.FPState != PlayerFPState.Reloading && ParentGun.WeaponType != FirearmType.Knife && ParentGun.WeaponType != FirearmType.Grenade)
                {
                    animator.CrossFade("Run", 0.2f);
                }
            }
        }
        public float DrawWeapon()
        {
            if (DrawName == null || !gameObject.activeInHierarchy)
                return 0;

            if (m_AnimationType == AnimationType.Animation)
            {
                Anim.Rewind(DrawName.name);
                Anim[DrawName.name].speed = DrawSpeed;
                Anim[DrawName.name].time = 0;
                Anim.Play(DrawName.name);

                return Anim[DrawName.name].length / DrawSpeed;
            }
            else
            {
                animator.SetFloat("DrawSpeed", DrawSpeed);
                animator.Play("Draw", 0, 0);
                animator.SetLayerWeight(1, 1);
                return DrawName.length / DrawSpeed;
            }
        }
        public float HideWeapon()
        {
            if (m_AnimationType == AnimationType.Animation)
            {
                if (TakeOut == null)
                    return 0;

                Anim[TakeOut.name].speed = HideSpeed;
                Anim[TakeOut.name].time = 0;
                Anim[TakeOut.name].wrapMode = WrapMode.Once;
                Anim.Play(TakeOut.name);
            }
            else
            {
                animator.SetFloat("HideSpeed", HideSpeed);
                animator.CrossFade("Hide", 0.25f);
            }
            return TakeOut == null ? 0 : TakeOut.length / HideSpeed;
        }
        public void PlayHeadAnimation(string motionName)
        {
            var animator = GunManager.HeadAnimator;

            if (animator == null) return;

            if (!animator.IsPlaying())
            {
                animator.Play(motionName, 0, 0);
            }
            else
            {
                animator.CrossFade(motionName, 0.2f, 0);
            }
        }

        public void PlayThrow()
        {

        }

        public void PlayParticle(int id)
        {
            ParticleSystem.EmissionModule m = Particles[id].emission;
            m.rateOverTime = ParticleRate;
        }

        public void StopParticle(int id)
        {
            ParticleSystem.EmissionModule m = Particles[id].emission;
            m.rateOverTime = 0;
        }

        public void PlayHeadShake() => GunManager.HeadAnimator.Play("shake-small", 0, 0);

        public float GetFireLength { get { return FireAimAnimation.length / FireSpeed; } }

        [Serializable]
        public enum AnimationType
        {
            Animation,
            Animator,
        }

        public enum FireBlendMethod
        {
            FireRate,
            FireSpeed,
            FireRateCrossFade,
            FireSpeedCrossFade
        }

        private Animator _Animator;
        private Animator animator
        {
            get
            {
                if (_Animator == null)
                {
                    _Animator = this.GetComponent<Animator>();
                }
                return _Animator;
            }
        }

        private Animation _Anim;
        private Animation Anim
        {
            get
            {
                if (_Anim == null)
                {
                    _Anim = this.GetComponent<Animation>();
                }
                return _Anim;
            }
        }

        private void OnEvt_onLocalAimChanged_OnAim(LocalAimChangedEvent e) => OnAim(e.IsAiming);
    }
}
