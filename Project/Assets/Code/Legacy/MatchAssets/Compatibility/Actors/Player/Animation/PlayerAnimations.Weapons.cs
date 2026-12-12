using UnityEngine;
using System.Collections.Generic;
using Resonance.Foundation;
using Resonance.Core;
using Resonance.Combat;
using Resonance.World;
namespace Resonance.Actors
{
    public partial class PlayerAnimations
    {
        public void BlockWeapons(int blockState)
        {
            if (PlayerReferences == null || PlayerReferences.playerIK == null) return;

            bool baredHands = blockState == 1;

            PlayerReferences.playerIK.ControlArmsWithIK = !baredHands;

            if (blockState != 2)
            {
                int id = baredHands ? -1 : (int)cacheWeaponType;

                if (animatorHashes != null) Animator.SetInteger(animatorHashes["GunType"], id);
            }
        }

        public void OnGetHit()
        {
            int r = Random.Range(0, 2);
            string hit = (r == 1) ? "Right Hit" : "Left Hit";
            Animator.Play(hit, 2, 0);
        }

        private void UpdateFootstep()
        {
            if (!useFootSteps) return;
            if (VelocityMagnitude < 0.3f) return;

            bool isClimbing = (BodyState == PlayerState.Climbing);
            if ((!IsGrounded && !isClimbing) || BodyState == PlayerState.Sliding)
                return;

            if (BodyState == PlayerState.Stealth)
            {
                footstep?.SetVolumeMultiplier(footstep.stealthModeVolumeMultiplier);
            }
            else
            {
                footstep?.SetVolumeMultiplier(1f);
            }

            footstep?.UpdateStep(movementSpeed);
        }

        public void PlayFireAnimation(FirearmType typ)
        {
            if (CurrentNetworkGun != null && CurrentNetworkGun.useCustomPlayerAnimations)
            {
                if (!string.IsNullOrEmpty(CurrentNetworkGun.customFireAnimationName))
                {
                    Animator.Play(CurrentNetworkGun.customFireAnimationName, 1, 0);
                    return;
                }
            }

            switch (typ)
            {
                case FirearmType.Knife:
                    Animator.Play("FireKnife", 1, 0);
                    break;
                case FirearmType.Machinegun:
                    Animator.Play("RifleFire", 1, 0);
                    break;
                case FirearmType.Burst:
                    Animator.Play("BurstFire", 1, 0);
                    break;
                case FirearmType.Pistol:
                    Animator.Play("PistolFire", 1, 0);
                    break;
                case FirearmType.Launcher:
                    Animator.Play("LauncherFire", 1, 0);
                    break;
            }
        }

        public void HitPlayer()
        {
            if (Animator != null)
            {
                HitType = !HitType;
                int ht = (HitType) ? 1 : 0;
                Animator.SetInteger("HitType", ht);
                Animator.SetTrigger("Hit");
            }
        }

        public void UpdateAnimatorParameters()
        {
            ControllerInfo();
            Animate();
            UpperControl();
        }

        public void SetNetworkGun(FirearmType weaponType, NetworkFirearm networkGun)
        {
            if (Animator == null || !Animator.gameObject.activeInHierarchy) return;

            cacheWeaponType = weaponType;
            CurrentNetworkGun = networkGun;

            if (animatorHashes == null) FetchHashes();

            if (networkGun != null)
            {
                Animator?.SetInteger(animatorHashes["GunType"], networkGun.GetUpperStateID());
                Animator.Play("Equip", 1, 0);
            }

            if (CurrentNetworkGun == null || CurrentNetworkGun.LocalGun == null)
            {
                reloadSpeed = 1;
            }

            if (this != null)
            {
                PlayerReferences.playerIK.ControlArmsWithIK = false;

                CancelInvoke(nameof(ResetHandsIK));
                Invoke(nameof(ResetHandsIK), 0.3f);
            }
        }
    }
}
