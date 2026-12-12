using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using Resonance.Actors;
using Resonance.Foundation;
using Resonance.World;
using UnityEngine;

namespace Resonance.Combat
{
    internal interface IRecoilModule
    {
        void Apply(PlayerRig player, float amount, float speed);
    }

    internal sealed class WeaponRecoilModule : IRecoilModule
    {
        public void Apply(PlayerRig player, float amount, float speed) =>
            player.recoil.SetRecoil(new KickbackHandler.KickbackData { Amount = amount, Speed = speed });
    }

    public interface IWeaponView
    {
        void Initialize(AudioSource source, AudioSource fireSource);
        void SyncFireVolume();
        AudioClip ResolveFireClip(AudioClip currentClip, AudioClip nextClip);
        void PlayFireAudio(AudioClip fireClip);
        void PlayClip(AudioClip clip, float pitch = 1);
        void PlayEmptyFireSound(FirearmType weaponType, AudioClip clip);
        void PlayReloadAudio(int part, bool configuredByAnimation, AudioClip first, AudioClip second, AudioClip third);
        UniTask DelayFireSoundAsync(AudioClip clip, float delay, AudioSource source, AudioClip nextClip,
            CancellationToken cancellationToken);
        UniTask ReloadSoundAsync(float duration, FirearmType type, int missingRounds,
            AudioClip first, AudioClip second, AudioClip third, FirearmInventory inventory,
            CancellationToken cancellationToken);
        void PlayMuzzleFx(bool isAiming, WeaponEffects effects, ParticleSystem muzzleFlash);
        void EjectShell(ParticleSystem shell);
        void PublishShake(ShakePreset preset, bool isAiming);
        void SetWeaponRenderersActive(Transform root, ref Renderer[] renderers, bool active, Action<bool> callback);
    }
}
