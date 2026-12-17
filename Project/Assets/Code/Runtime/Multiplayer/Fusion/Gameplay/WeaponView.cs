using Resonance.Combat;
using Resonance.Domain.Combat;
using UnityEngine;

namespace Resonance.Multiplayer.Fusion
{
    internal interface IWeaponView
    {
        void Advance(float now, Animator animator, WeaponDefinition equipped, bool reloading, bool aiming = false);
        void Play(WeaponDefinition weapon, Transform owner, bool local, float now);
        void Play(AudioClip clip, WeaponBallisticsType ballistics, Transform owner, bool local, float now, bool bot);
        void PlayBotReload(AudioClip clip, Transform owner);
    }

    internal sealed class WeaponView : IWeaponView
    {
        private static readonly int GunType = Animator.StringToHash("GunType");
        private static readonly int UpperState = Animator.StringToHash("UpperState");
        private float firingUntil;
        private AudioSource fireSource;

        public void Advance(float now, Animator animator, WeaponDefinition equipped, bool reloading, bool aiming = false)
        {
            if (animator == null || !animator.isActiveAndEnabled || animator.runtimeAnimatorController == null) return;

            animator.SetInteger(GunType, equipped?.BodyAnimationId ?? -1);
            var action = UpperBodyStateResolver.Resolve(now < firingUntil, aiming, reloading, false);
            animator.SetInteger(UpperState, (int)action);
        }

        public void Play(WeaponDefinition weapon, Transform owner, bool local, float now) =>
            Play(weapon.FireAudio, weapon.Ballistics, owner, local, now, false);

        public void Play(AudioClip clip, WeaponBallisticsType ballistics, Transform owner, bool local, float now, bool bot)
        {
            firingUntil = now + 0.1f;
            if (clip == null) return;
            float pitch = bot ? Random.Range(0.85f, 1.1f) : local ? Random.Range(1f, 1.075f) : 1f;
            PlayClip(clip, owner, local, ballistics == WeaponBallisticsType.Melee && !bot, pitch, !bot);
        }

        public void PlayBotReload(AudioClip clip, Transform owner) =>
            PlayClip(clip, owner, false, false, null, false);

        private void PlayClip(AudioClip clip, Transform owner, bool local, bool melee, float? pitch, bool varySpread)
        {
            if (fireSource == null)
            {
                fireSource = owner.gameObject.AddComponent<AudioSource>();
                fireSource.playOnAwake = false;
            }
            fireSource.spatialBlend = local ? 0f : 1f;
            fireSource.spatialize = !local;
            if (!local)
            {
                fireSource.rolloffMode = AudioRolloffMode.Linear;
                fireSource.minDistance = melee ? 2f : 9f;
                fireSource.maxDistance = melee ? 5f : 100f;
            }
            if (varySpread) fireSource.spread = Random.Range(1f, 1.5f);
            if (pitch.HasValue) fireSource.pitch = pitch.Value;
            fireSource.clip = clip;
            fireSource.Play();
        }
    }
}
