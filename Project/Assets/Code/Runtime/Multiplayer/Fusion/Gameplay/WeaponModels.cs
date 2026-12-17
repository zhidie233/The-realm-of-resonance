using System;
using Resonance.Combat;
using UnityEngine;

namespace Resonance.Multiplayer.Fusion
{
    public sealed class WeaponModels : MonoBehaviour
    {
        [Serializable]
        private struct Model
        {
            public int weaponId;
            public GameObject visual;
        }

        [SerializeField] private Model[] models;
        private int equipped = -2;
        private Transform activeModel;
        private Pose restPose;
        private Animation rig;
        private WeaponAnimationEvents animationEvents;
        private int lastShots;
        private int lastThrowStarts;
        private bool reloading;
        private SplitReloadPhase splitReloadPhase;

        internal void Equip(int weaponId)
        {
            if (equipped == weaponId) return;
            if (activeModel != null) activeModel.SetLocalPositionAndRotation(restPose.position, restPose.rotation);
            activeModel = null;
            rig = null;
            animationEvents = null;
            equipped = weaponId;
            foreach (var model in models)
            {
                bool selected = model.weaponId == weaponId;
                model.visual.SetActive(selected);
                if (!selected) continue;
                activeModel = model.visual.transform;
                restPose = new Pose(activeModel.localPosition, activeModel.localRotation);
            }
        }

        internal void PresentFirstPersonWeapon(WeaponDefinition weapon, bool aiming, bool isReloading, int shots,
            int throwStarts, bool quick, bool hasRounds,
            Animator headAnimator, SplitReloadPhase reloadPhase)
        {
            if (activeModel == null || weapon == null)
            {
                rig = null;
                animationEvents = null;
                reloading = false;
                splitReloadPhase = SplitReloadPhase.None;
                lastShots = shots;
                lastThrowStarts = throwStarts;
                return;
            }

            if (rig == null || !rig.transform.IsChildOf(activeModel))
            {
                rig = activeModel.GetComponentInChildren<Animation>(true);
                animationEvents = rig != null ? rig.GetComponent<WeaponAnimationEvents>() : null;
                if (animationEvents != null) animationEvents.Bind(headAnimator);
                reloading = false;
                splitReloadPhase = SplitReloadPhase.None;
                lastShots = shots;
                lastThrowStarts = throwStarts;
                if (quick && weapon.Ballistics == WeaponBallisticsType.Melee)
                    PlayClip(weapon.QuickFireAnimation, weapon.FireAnimationSpeed);
                else
                    PlayClip(weapon.DrawAnimation, weapon.DrawAnimationSpeed);
            }

            if (throwStarts != lastThrowStarts && weapon.Ballistics == WeaponBallisticsType.Throwable)
                PlayClip(quick ? weapon.QuickFireAnimation : weapon.AimFireAnimation, weapon.FireAnimationSpeed);
            if (weapon.Ballistics == WeaponBallisticsType.Throwable)
                animationEvents.SetProjectileLoaded(hasRounds || isReloading);
            if (shots != lastShots && weapon.Ballistics != WeaponBallisticsType.Throwable)
            {
                var clips = weapon.FireAnimations;
                var clip = (aiming || weapon.Ballistics is WeaponBallisticsType.Custom or WeaponBallisticsType.Melee) &&
                    weapon.AimFireAnimation != null ? weapon.AimFireAnimation :
                    clips != null && clips.Count > 0 ? clips[UnityEngine.Random.Range(0, clips.Count)] : null;
                PlayClip(clip, weapon.FireAnimationSpeed);
                animationEvents?.PlayShotEffects(aiming);
            }
            if (reloadPhase != splitReloadPhase) PlaySplitReload(weapon, reloadPhase);
            if (reloadPhase == SplitReloadPhase.None && isReloading && !reloading && weapon.ReloadAnimation != null)
                PlayClip(weapon.ReloadAnimation, weapon.ReloadAnimation.length / Mathf.Max(0.01f, weapon.ReloadSeconds));
            lastShots = shots;
            lastThrowStarts = throwStarts;
            reloading = isReloading;
            splitReloadPhase = reloadPhase;
        }

        private void PlaySplitReload(WeaponDefinition weapon, SplitReloadPhase phase)
        {
            var clip = phase switch
            {
                SplitReloadPhase.Opening => weapon.StartReloadAnimation,
                SplitReloadPhase.Inserting => weapon.InsertReloadAnimation,
                SplitReloadPhase.Closing => weapon.FinishReloadAnimation,
                _ => null,
            };
            if (rig == null || clip == null || rig[clip.name] == null) return;
            var state = rig[clip.name];
            state.wrapMode = phase == SplitReloadPhase.Inserting ? WrapMode.Loop : WrapMode.Once;
            state.speed = phase == SplitReloadPhase.Inserting ? clip.length / weapon.InsertReloadSeconds : 1f;
            rig.CrossFade(clip.name, phase == SplitReloadPhase.Inserting ? 0.3f : 0.2f);
        }

        private void PlayClip(AnimationClip clip, float speed)
        {
            if (rig == null || clip == null || rig[clip.name] == null) return;
            rig[clip.name].speed = speed;
            rig.Rewind(clip.name);
            rig.Play(clip.name);
        }

        internal void UpdateAim(WeaponDefinition weapon, bool aiming)
        {
            if (activeModel == null || weapon == null) return;
            var targetPosition = aiming ? weapon.AimPosition : restPose.position;
            var targetRotation = aiming ? Quaternion.Euler(weapon.AimRotation) : restPose.rotation;
            float step = Time.deltaTime * weapon.AimSpeed;
            var position = weapon.SmoothAim
                ? Vector3.Lerp(activeModel.localPosition, targetPosition, step)
                : Vector3.MoveTowards(activeModel.localPosition, targetPosition, step);
            activeModel.SetLocalPositionAndRotation(position, Quaternion.Slerp(activeModel.localRotation, targetRotation, step));
        }
    }
}
