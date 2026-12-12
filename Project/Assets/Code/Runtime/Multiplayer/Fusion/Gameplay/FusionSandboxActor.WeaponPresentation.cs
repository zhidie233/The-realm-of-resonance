using Fusion;
using Resonance.Combat;
using UnityEngine;

namespace Resonance.Multiplayer.Fusion
{
    public sealed partial class FusionSandboxActor
    {
        [Networked] public int WeaponShots { get; private set; }
        [Networked] private int LastFiredWeapon { get; set; }
        [Networked] private int LastShotTick { get; set; }
        [Networked] private int DryFires { get; set; }
        private int observedWeaponShots;
        private int renderedShotTick;
        internal int PresentedShots { get; private set; }
        private int observedDryFires;
        private WeaponDefinition observedEquippedWeapon;
        private int reloadClipIndex;
        private readonly IWeaponView weaponView = new FusionWeaponView();
        private readonly FusionWeaponRecoil weaponRecoil = new FusionWeaponRecoil();
        internal float WeaponKick => weaponRecoil.Kick;

        private void RenderWeaponPresentation()
        {
            float now = Time.unscaledTime;
            var equipped = Health > 0 && !WeaponsHiddenOnLadder ? CurrentWeapon : null;
            if (HasInputAuthority)
            {
                if (equipped == null) weaponRecoil.Reset();
                else weaponRecoil.UpdateFiring(ResolveTrigger(equipped) == WeaponTrigger.Automatic &&
                    FireHeldLastTick && !IsReloading && Magazine > 0, now);
            }
            if (LastShotTick > renderedShotTick)
            {
                int shots = Mathf.Max(1, WeaponShots - observedWeaponShots);
                renderedShotTick = LastShotTick;
                PresentedShots += shots;
                var firedWeapon = IsBot ? CurrentWeapon : Arena.MatchRuntime.Weapon(LastFiredWeapon);
                if (firedWeapon != null)
                {
                    if (HasInputAuthority && equipped != null)
                        weaponRecoil.Apply(firedWeapon.Recoil * shots, firedWeapon.RecoilSpeed, firedWeapon.MaximumRecoil, now);
                    if (IsBot)
                        weaponView.Play(BotWeapon.fire, firedWeapon.Ballistics, transform, false, now, true);
                    else
                        weaponView.Play(firedWeapon, transform, HasInputAuthority, now);
                }
            }
            observedWeaponShots = WeaponShots;

            RenderWeaponAudio(equipped);
            weaponView.Advance(now, bodyAnimator, equipped, IsReloading, IsAiming);
        }

        private void RenderWeaponAudio(WeaponDefinition equipped)
        {
            if (equipped != observedEquippedWeapon)
            {
                observedEquippedWeapon = equipped;
                reloadClipIndex = 0;
                if (HasInputAuthority) PlayActorAudio(equipped?.EquipAudio);
            }

            if (observedDryFires != DryFires)
            {
                observedDryFires = DryFires;
                if (HasInputAuthority) PlayActorAudio(equipped?.DryFireAudio);
            }

            if (!IsReloading || equipped == null)
            {
                reloadClipIndex = 0;
                return;
            }

            if (!IsBot && (!HasInputAuthority || equipped.ReloadAudioByAnimation)) return;
            System.Collections.Generic.IReadOnlyList<AudioClip> clips = IsBot ? BotWeapon.reload : equipped.ReloadAudio;
            if (clips == null || clips.Count == 0) return;
            float remaining = ReloadTimer.RemainingTime(Runner).GetValueOrDefault();
            float elapsed = (IsBot ? BotReloadSeconds : equipped.ReloadSeconds) - remaining;
            if (IsBot && HasStateAuthority) elapsed -= BotReloadWindup;
            float clipInterval = IsBot ? BotReloadClipInterval : equipped.ReloadSeconds / clips.Count;
            int stage = Mathf.Min(clips.Count - 1, Mathf.FloorToInt(elapsed / clipInterval));
            if (reloadClipIndex <= stage)
            {
                if (IsBot) weaponView.PlayBotReload(clips[stage], transform);
                else PlayActorAudio(clips[stage]);
                reloadClipIndex = stage + 1;
            }
        }
    }
}
