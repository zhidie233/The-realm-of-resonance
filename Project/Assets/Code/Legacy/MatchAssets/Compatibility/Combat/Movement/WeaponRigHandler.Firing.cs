using Cysharp.Threading.Tasks;
using System;
using System.Threading;
using UnityEngine;
using Resonance.Foundation;
using Resonance.Core;
using Resonance.Actors;
namespace Resonance.Combat
{
    public partial class WeaponRigHandler
    {
        public float Fire()
        {
            if (m_AnimationType == AnimationType.Animation)
            {
                if (FireAnimations.Length <= 0)
                    return 0;

                int id = UnityEngine.Random.Range(0, FireAnimations.Length);
                if (FireAnimations[id] == null) { id = 0; }

                string n = FireAnimations[id].name;
                Anim.Rewind(n);
                Anim[n].speed = FireSpeed;
                Anim.Play(n);

                return FireAnimations[id].length / FireSpeed;
            }
            else
            {
                float fireSpeed = FireSpeed;
                if (fireBlendMethod == FireBlendMethod.FireRate || fireBlendMethod == FireBlendMethod.FireRateCrossFade)
                {
                    fireSpeed = ((SoloFireClip.length * 0.5f) / ParentGun.Info.FireRate);
                }

                animator.SetFloat("FireSpeed", fireSpeed);
                if (fireBlendMethod == FireBlendMethod.FireRate || fireBlendMethod == FireBlendMethod.FireSpeed)
                {
                    animator.Play("Fire", 0, 0.03f);
                }
                else
                {
                    animator.CrossFade("Fire", 0.025f, 0, 0.03f);
                }

                return SoloFireClip.length / FireSpeed;
            }
        }
        public float KnifeFire(bool Quickfire)
        {
            if (m_AnimationType == AnimationType.Animation)
            {
                if (FireAimAnimation == null)
                    return 0;

                string an = Quickfire ? QuickFireAnim.name : FireAimAnimation.name;
                Anim[an].speed = FireSpeed;
                Anim.Play(an);

                return Anim[an].length / FireSpeed;
            }
            else
            {
                animator.SetFloat("FireSpeed", FireSpeed);
                string an = Quickfire ? "QuickFire" : "Fire";
                animator.Play(an, 0, 0);
                if (SoloFireClip == null) return FireSpeed;
                return SoloFireClip.length / FireSpeed;
            }
        }
        public float FireGrenade(bool fastFire)
        {
            if (fastFire)
            {
                if (animationTasks != null) FastGrenade(animationTasks.Token).Forget();
                return GetFireLength + (DrawName.length / DrawSpeed);
            }
            else
            {
                if (m_AnimationType == AnimationType.Animation)
                {
                    return AimFire();
                }
                else
                {
                    animator.SetFloat("FireSpeed", FireSpeed);
                    animator.Play("Fire", 0, 0);
                    float t = SoloFireClip.length / FireSpeed;
                    animator.SetLayerWeight(1, 0);
                    if (DrawAfterFire) { Invoke(nameof(DrawWeapon), ((t + ParentGun.Info.ReloadTime)) - (GetAnimationDuration(WeaponRigType.TakeIn) * 0.5f)); }
                    return t;
                }
            }
        }

        private async UniTask FastGrenade(CancellationToken cancellationToken)
        {
            await UniTask.Delay(TimeSpan.FromSeconds(Mathf.Max(0, DrawWeapon())), cancellationToken: cancellationToken);
            AimFire();
        }
        public void ThrowProjectile()
        {
            ParentGun.ThrowGrenadeAsync(false, false).Forget();
        }

        public float AimFire()
        {
            if (m_AnimationType == AnimationType.Animation)
            {
                if (FireAimAnimation == null)
                    return 0;

                Anim.Rewind(FireAimAnimation.name);
                Anim[FireAimAnimation.name].speed = FireSpeed;
                Anim.Play(FireAimAnimation.name);

                return FireAimAnimation.length / FireSpeed;
            }
            else
            {
                float fireSpeed = FireSpeed;
                if (fireBlendMethod == FireBlendMethod.FireRate || fireBlendMethod == FireBlendMethod.FireRateCrossFade)
                {
                    fireSpeed = ((SoloFireClip.length * 0.5f) / ParentGun.Info.FireRate);
                }

                animator.SetFloat("FireSpeed", fireSpeed);
                if (fireBlendMethod == FireBlendMethod.FireRate || fireBlendMethod == FireBlendMethod.FireSpeed)
                {
                    animator.Play("AimFire", 0, 0.02f);
                }
                else
                {
                    animator.CrossFade("AimFire", 0.025f, 0, 0.02f);
                }
                return FireAimAnimation.length / FireSpeed;
            }
        }
    }
}
