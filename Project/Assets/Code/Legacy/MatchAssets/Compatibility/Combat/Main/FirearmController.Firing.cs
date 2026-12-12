using System;
using System.Collections;
using System.Threading;
using Cysharp.Threading.Tasks;
using System.Collections.Generic;
using UnityEngine;
using Resonance.Foundation;
using Resonance.Domain.Combat;
using Resonance.Domain.Actors;
using Resonance.Core;
using Resonance.Actors;
using Resonance.Multiplayer;
using Resonance.World;
using Resonance.UI;

namespace Resonance.Combat
{
    public partial class FirearmController
    {
        void MachineGunFire()
        {
            float time = Time.time;
            if (nextFireTime > time) return;
            nextFireTime = time + (EffectiveFireInterval * 0.1f);
            FireOneShot();
            if (isAiming) WeaponAnimation?.PlayFire(WeaponRigHandler.AnimationFlags.Aiming);
            else WeaponAnimation?.PlayFire();
            OnFireCommons();
            PlayFX();
            CheckBullets();
        }

        void SniperFire()
        {
            float time = Time.time;
            if (time - EffectiveFireInterval > nextFireTime) nextFireTime = time - Time.deltaTime;
            while (nextFireTime < time)
            {
                FireOneShot();
                WeaponAnimation?.PlayFire();
                _audioFx.DelayFireSoundAsync(FireSound, delayForSecondFireSound, DelaySource, ReloadSound3, WeaponActionToken).Forget();
                OnFireCommons();
                gunManager.HeadAnimator.Play("Sniper", 0, 0);
                PlayFX();
                CheckBullets(delayForSecondFireSound + 0.2f);
            }
        }

        private float KnifeFire(bool quickFire = false)
        {
            if (Time.time - EffectiveFireInterval > nextFireTime) nextFireTime = Time.time - Time.deltaTime;
            float time = 0;
            while (nextFireTime < Time.time)
            {
                isFiring = true;
                alreadyKnife = true;
                FinishKnifeFireAsync(WeaponActionToken).Forget();
                CastMeleeHit();
                if (WeaponAnimation != null)
                {
                    time = quickFire ? WeaponAnimation.PlayFire(WeaponRigHandler.AnimationFlags.QuickFire) : WeaponAnimation.PlayFire();
                }
                PlayerNetwork.ReplicateFire(FirearmType.Knife, Vector3.zero, Vector3.zero);
                OnFireCommons();
                Services.Reticle.OnFire();
                isFiring = false;
                EventBus.Publish(new LocalWeaponFiredEvent(WeaponID));
            }
            return time;
        }

        private void CastMeleeHit()
        {
            Vector3 position = PlayerCamera.transform.position;
            Vector3 direction = PlayerCamera.transform.TransformDirection(Vector3.forward);
            float range = PlayerReferences.cameraRay == null ? Info.Range : Info.Range + PlayerReferences.cameraRay.ExtraRayDistance;
            if (!Physics.SphereCast(position, 0.2f, direction, out RaycastHit hit, range)) return;

            var damageable = hit.transform.GetComponent<IGameDamageable>();
            if (damageable != null)
            {
                var damageData = new DamageInfo
                {
                    Damage = Info.Damage,
                    GameActor = Services.Game.LocalActor,
                    Cause = DamageCause.Player,
                    Direction = _transform.position,
                    WeaponID = WeaponID,
                    ActorViewID = GameController.LocalPlayerViewID,
                    From = LocalPlayer.NickName
                };
                damageable.ReceiveDamage(damageData);
            }
            if (hit.transform.CompareTag(RuntimeServices.HITBOX_TAG))
            {
                Services.Pool.Instantiate("blood", hit.point, Quaternion.FromToRotation(Vector3.up, hit.normal));
            }
        }

        private async UniTask BurstFireAsync(CancellationToken cancellationToken)
        {
            isBursting = true;
            try
            {
                int shotCounter = 0;
                if (Time.time - lagBetweenBurst > nextFireTime) nextFireTime = Time.time - Time.deltaTime;
                int shots = Mathf.Min(roundsPerBurst, bulletsLeft);
                while (nextFireTime < Time.time)
                {
                    while (shotCounter < shots)
                    {
                        FireOneShot();
                        shotCounter++;
                        OnFireCommons();
                        PlayFX();
                        if (isAiming) WeaponAnimation?.PlayFire(WeaponRigHandler.AnimationFlags.Aiming);
                        else WeaponAnimation?.PlayFire();
                        await Delay(EffectiveFireInterval, cancellationToken);
                        if (bulletsLeft <= 0) break;
                    }
                    nextFireTime += lagBetweenBurst;
                    CheckBullets();
                }
            }
            finally
            {
                if (!cancellationToken.IsCancellationRequested) isBursting = false;
            }
        }

        private static UniTask Delay(float seconds, CancellationToken cancellationToken) =>
            UniTask.Delay(TimeSpan.FromSeconds(Mathf.Max(0, seconds)), cancellationToken: cancellationToken);

        void ShotgunFire()
        {
            if (Time.time - EffectiveFireInterval > nextFireTime) nextFireTime = Time.time - Time.deltaTime;
            int pelletCounter = 0;
            while (nextFireTime < Time.time)
            {
                do { FireOneShot(); pelletCounter++; } while (pelletCounter < pelletsPerShot);
                if (!SoundReloadByAnim) _audioFx.DelayFireSoundAsync(FireSound, delayForSecondFireSound, DelaySource, ReloadSound3, WeaponActionToken).Forget();
                else PlayFireAudio();
                WeaponAnimation?.PlayFire();
                OnFireCommons();
                PlayFX();
                CheckBullets(delayForSecondFireSound + 0.3f);
            }
        }

        void GrenadeFire(bool fastFire = false)
        {
            if (grenadeFired || (Time.time - nextFireTime) <= EffectiveFireInterval) return;
            if (!fastFire && bulletsLeft == 0 && RemainingClips > 0) { Reload(1); return; }
            isFiring = true;
            grenadeFired = true;
            if (ThrowByAnimation)
            {
                nextFireTime = Time.time + EffectiveFireInterval;
                if (fastFire) WeaponAnimation?.PlayFire(WeaponRigHandler.AnimationFlags.QuickFire);
                else WeaponAnimation?.PlayFire();
            }
            else ThrowGrenadeAsync(fastFire).Forget();
        }

        public async UniTask ThrowGrenadeAsync(bool fastFire = false, bool useDelay = true)
        {
            var cancellationToken = WeaponActionToken;
            float t = 0;
            float throwForce = BulletSpeed * 22;
            float upwardForce = bulletDropFactor * 33;
            if (useDelay)
            {
                nextFireTime = Time.time + EffectiveFireInterval;
                t = fastFire ? WeaponAnimation.PlayFire(WeaponRigHandler.AnimationFlags.QuickFire) : WeaponAnimation.PlayFire();
                float d = fastFire ? DelayFire + WeaponAnimation.GetAnimationDuration(WeaponRigHandler.WeaponRigType.TakeIn) : DelayFire;
                await Delay(d, cancellationToken);
            }
            Vector3 direction = PlayerCamera.transform.forward * throwForce + _transform.parent.up * upwardForce;
            Vector3 origin = muzzlePoint.position;
            FireOneProjectile(direction, origin);
            bulletsLeft--;
            UpdateUI();
            Kick();
            PlayerNetwork.IsFireGrenade(spread, origin, transform.parent.rotation, direction);
            PlayFireAudio();
            isFiring = false;
            if (bulletsLeft <= 0) OnAmmoLauncher.ForEach(x => { if (x != null) x.SetActive(false); });
            if (!fastFire && AutoReload)
            {
                if (useDelay) await Delay(t - DelayFire, cancellationToken);
                if (bulletsLeft <= 0 && RemainingClips > 0) Reload(0);
                else if (bulletsLeft <= 0) gunManager?.OnReturnWeapon();
            }
        }

        public async UniTask FastGrenadeFireAsync(Action callBack)
        {
            var cancellationToken = WeaponActionToken;
            float tt = WeaponAnimation.GetAnimationDuration(WeaponRigHandler.WeaponRigType.AimFire)
                + WeaponAnimation.GetAnimationDuration(WeaponRigHandler.WeaponRigType.TakeIn);
            GrenadeFire(true);
            await Delay(tt, cancellationToken);
            if (RemainingClips > 0)
            {
                bulletsLeft++;
                if (!HasInfiniteAmmo) RemainingClips--;
                UpdateUI();
            }
            callBack();
            gameObject.SetActive(false);
        }

        public void QuickMelee(Action callBack) => QuickMeleeAsync(callBack, WeaponActionToken).Forget();

        private async UniTask QuickMeleeAsync(Action callBack, CancellationToken cancellationToken)
        {
            float tt = KnifeFire(true);
            await Delay(tt, cancellationToken);
            callBack();
            gameObject.SetActive(false);
        }

        void FireOneShot()
        {
            BuildBulletData();
            var instanceData = GetBulletPosition();
            GameObject instancedBullet = Services.Pool.Instantiate(BulletName, instanceData.Position, instanceData.Rotation);
            instancedBullet.GetComponent<ProjectileBase>().InitProjectile(BulletSettings);
            Services.Reticle.OnFire();
            PlayerNetwork.ReplicateFire(OriginalWeaponType, instanceData.ProjectedHitPoint, BulletSettings.Inaccuracy);
            EventBus.Publish(new LocalWeaponFiredEvent(WeaponID));
            if (bulletsLeft == 0) Reload();
        }

        void FireOneProjectile(Vector3 direction, Vector3 origin)
        {
            BuildBulletData();
            GameObject newNoobTube = Instantiate(grenade, origin, transform.parent.rotation);
            var proRigid = newNoobTube.GetComponent<Rigidbody>();
            if (proRigid != null) proRigid.AddForce(direction, ForceMode.Impulse);
            newNoobTube.GetComponent<ProjectileBase>().InitProjectile(BulletSettings);
            grenadeFired = false;
            EventBus.Publish(new LocalWeaponFiredEvent(WeaponID));
        }

        public void OnFireCommons()
        {
            PlayFireAudio();
            if (WeaponType != FirearmType.Knife) bulletsLeft--;
            UpdateUI();
            nextFireTime += EffectiveFireInterval;
            _audioFx.EjectShell(shell);
            Kick();
            _audioFx.PublishShake(shakerPreset, isAiming);
        }

        public void PlayFX() => _audioFx.PlayMuzzleFx(isAiming, weaponFX, muzzleFlash);

        public ShotInstanceData GetBulletPosition() => BallisticsSolver.ComputeShotInstanceData(
            _transform.parent, PlayerCamera, muzzlePoint, ProjectConfigRoot.TagsAndLayerSettings.LocalPlayerHittableLayers, isAiming, WeaponType);

        public void BuildBulletData() => BallisticsSolver.PopulateBulletData(BulletSettings, this, _spreadModel);

        void Aim()
        {
            bool activeAim = _aimPresenter.UpdateAim(
                _transform, PlayerCamera, PlayerReferences, controller,
                isAiming, isReloading, BlockAimFoV, useSmooth, AimSpeed,
                AimPosition, aimRotation, Zoom, Time.deltaTime);
            _spreadModel.ApplyAimState(activeAim, spreadAimMultiplier);
            spreadMinMax = new Vector2(_spreadModel.CurrentMin, _spreadModel.CurrentMax);
        }

        public void Kick() => recoilModule.Apply(PlayerReferences, WeaponRecoil, RecoilSpeed);

    }
}
