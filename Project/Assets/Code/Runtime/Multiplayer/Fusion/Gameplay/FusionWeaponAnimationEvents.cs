using System;
using UnityEngine;

namespace Resonance.Multiplayer.Fusion
{
    public sealed class FusionWeaponAnimationEvents : MonoBehaviour
    {
        [SerializeField] private AudioClip fireAudio;
        [SerializeField] private AudioClip[] reloadAudio = Array.Empty<AudioClip>();
        [SerializeField] private ParticleSystem[] particles = Array.Empty<ParticleSystem>();
        [SerializeField] private float particleRate;
        [SerializeField] private ParticleSystem[] muzzleParticles = Array.Empty<ParticleSystem>();
        [SerializeField] private ParticleSystem shell;
        [SerializeField] private GameObject[] heldProjectiles = Array.Empty<GameObject>();
        private Animator head;
        private AudioSource audioSource;

        internal void Bind(Animator animator) => head = animator;

        internal void SetProjectileLoaded(bool loaded)
        {
            foreach (var projectile in heldProjectiles)
                if (projectile.activeSelf != loaded) projectile.SetActive(loaded);
        }

        internal void PlayShotEffects(bool aiming)
        {
            if (!aiming)
            {
                foreach (var muzzle in muzzleParticles)
                {
                    if (muzzle == null) continue;
                    if (!muzzle.gameObject.activeSelf) muzzle.gameObject.SetActive(true);
                    muzzle.Play();
                }
            }
            if (shell != null) shell.Play();
        }

        public void ReloadSound(int index)
        {
            if (index >= 0 && index < reloadAudio.Length) PlayClip(reloadAudio[index]);
        }

        public void FireAudio()
        {
            if (fireAudio != null) PlayClip(fireAudio, UnityEngine.Random.Range(1f, 1.5f));
        }

        private void PlayClip(AudioClip clip, float pitch = 1f)
        {
            if (clip == null) return;
            if (audioSource == null && !TryGetComponent(out audioSource))
            {
                audioSource = gameObject.AddComponent<AudioSource>();
                audioSource.playOnAwake = false;
            }
            audioSource.pitch = pitch;
            audioSource.clip = clip;
            audioSource.Play();
        }

        public void PlayHeadAnimation(string motionName)
        {
            if (head == null) return;
            if (head.GetCurrentAnimatorStateInfo(0).normalizedTime >= 1f)
                head.Play(motionName, 0, 0);
            else
                head.CrossFade(motionName, 0.2f, 0);
        }

        public void PlayHeadShake()
        {
            if (head != null) head.Play("shake-small", 0, 0);
        }

        public void PlayThrow() { }
        public void PlayParticle(int index) => SetEmission(index, particleRate);
        public void StopParticle(int index) => SetEmission(index, 0);

        private void SetEmission(int index, float rate)
        {
            if (index < 0 || index >= particles.Length || particles[index] == null) return;
            var emission = particles[index].emission;
            emission.rateOverTime = rate;
        }
    }
}
