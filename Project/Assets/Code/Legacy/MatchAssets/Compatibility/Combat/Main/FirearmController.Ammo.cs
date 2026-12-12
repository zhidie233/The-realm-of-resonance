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
        public void CheckBullets(float delay = 0)
        {
            if (bulletsLeft <= 0 && RemainingClips > 0 && AutoReload) Reload(delay);
        }

        public void Reload(float delay = 0.2f)
        {
            if (isReloading || !gameObject.activeInHierarchy) return;
            reloadAction?.Cancel();
            reloadAction = CancellationTokenSource.CreateLinkedTokenSource(WeaponActionToken);
            RunReloadAsync(delay, reloadAction).Forget();
        }

        private async UniTask RunReloadAsync(float delay, CancellationTokenSource action)
        {
            try
            {
                await DoReloadAsync(delay, action.Token);
            }
            finally
            {
                if (ReferenceEquals(reloadAction, action)) reloadAction = null;
                action.Dispose();
            }
        }

        private async UniTask DoReloadAsync(float waitTime, CancellationToken cancellationToken)
        {
            isAiming = CanFire = false;
            if (isReloading) return;
            await UniTask.Delay(TimeSpan.FromSeconds(Mathf.Max(0, waitTime)),
                cancellationToken: cancellationToken);
            if (RemainingClips > 0 || inReloadMode)
            {
                isReloading = true;
                if (WeaponAnimation != null)
                {
                    if (reloadPer == ReloadPer.Bullet)
                    {
                        int add = _ammoModel.CalculateSplitReloadRounds(BulletsPerMagazine);
                        WeaponAnimation.PlayReload(ReloadTime, new int[] { add }, WeaponRigHandler.AnimationFlags.SplitReload);
                        return;
                    }
                    WeaponAnimation.PlayReload(ReloadTime, null);
                }
                if (!SoundReloadByAnim)
                {
                    int missing = BulletsPerMagazine - bulletsLeft;
                    _audioFx.ReloadSoundAsync(ReloadTime, WeaponType, missing, ReloadSound, ReloadSound2, ReloadSound3,
                        gunManager, WeaponActionToken).Forget();
                }
                if (!inReloadMode) _ammoModel.ConsumeClipOnReloadStart();
                if (WeaponType == FirearmType.Grenade) OnAmmoLauncher.ForEach(x => { x?.SetActive(true); });
                await UniTask.Delay(TimeSpan.FromSeconds(ReloadTime), cancellationToken: cancellationToken);
                FillMagazine();
            }
            UpdateUI();
            isReloading = inReloadMode = false;
            CanAim = CanFire = true;
        }

        public void FillMagazine()
        {
            _ammoModel.FillMagazine(BulletsPerMagazine);
            EventBus.Publish(new LocalAmmoUpdatedEvent(_ammoModel.CurrentMagazine));
        }

        public void AddBullet(int bullet)
        {
            _ammoModel.AddSingleRound(bullet);
            EventBus.Publish(new LocalAmmoUpdatedEvent(_ammoModel.CurrentMagazine));
            UpdateUI();
        }

        public void SetInfiniteAmmo(bool infinite)
        {
            _ammoModel.SetInfiniteAmmo(infinite, BulletsPerMagazine);
            EventBus.Publish(new LocalAmmoUpdatedEvent(_ammoModel.CurrentMagazine));
            if (gameObject.activeInHierarchy) UpdateUI();
        }

        void DetermineUpperState()
        {
            if (PlayerNetwork == null) return;
            FPState = (PlayerFPState)(byte)UpperBodyStateResolver.Resolve(
                isFiring, isAiming, isReloading, controller.State == PlayerState.Running);
            PlayerNetwork.FPState = FPState;
        }

        public void SetToAim() => _aimPresenter.SnapToAim(_transform, AimPosition, aimRotation);
        public void PlayFireAudio() => _audioFx.PlayFireAudio(FireSound);

        public void FinishReload()
        {
            _ammoModel.ConsumeClipOnReloadStart();
            isReloading = false;
            CanAim = true;
            CanFire = true;
            inReloadMode = false;
        }

        public void PlayReloadAudio(int part) => _audioFx.PlayReloadAudio(part, SoundReloadByAnim, ReloadSound, ReloadSound2, ReloadSound3);
        public void PlayEmptyFireSound() => _audioFx.PlayEmptyFireSound(WeaponType, DryFireSound);

        private async UniTask FinishKnifeFireAsync(CancellationToken cancellationToken)
        {
            await Delay(0.5f, cancellationToken);
            isFiring = false;
            alreadyKnife = false;
        }

        public float DisableWeapon(bool isFastKill = false)
        {
            CanAim = false;
            if (isReloading) { inReloadMode = true; isReloading = false; }
            CanFire = false;
            gunManager?.HeadAnimation(0, 1);
            if (PlayerCamera == null) PlayerCamera = PlayerReferences.playerCamera;
            if (!isFastKill)
            {
                CancelWeaponActions();
            }
            return WeaponAnimation != null ? WeaponAnimation.PlayTakeOut() : 0;
        }

        void DrawComplete()
        {
            CanFire = !Services.Game.GameFinish;
            CanAim = true;
            if (!inReloadMode) return;
            if (WeaponType == FirearmType.Grenade)
            {
                FillMagazine();
                inReloadMode = false;
                UpdateUI();
            }
            else
            {
                Reload(0.2f);
            }
        }

        public bool OnPickUpAmmo(int bullets, int projectiles, int weaponID)
        {
            var result = _ammoModel.TryPickUpAmmo(
                bullets, projectiles, weaponID, WeaponID,
                WeaponType == FirearmType.Knife, WeaponType == FirearmType.Grenade,
                BulletsPerMagazine, maxNumberOfClips);
            if (!result.Consumed) return false;

            if (result.ShouldNotify)
            {
                string msg = result.IsGrenade
                    ? string.Format("+{0} {1}", result.AddedAmount.ToString(), Info.Name)
                    : string.Format("+{0} {1} Bullets", result.AddedAmount, Info.Name);
                new GameLocalNotification(msg);
            }
            UpdateUI();
            return true;
        }

        public void OverrideMuzzlePoint(Transform newPoint) { defaultMuzzlePoint = muzzlePoint; muzzlePoint = newPoint; }

        public void SetWeaponRenderersActive(bool active) =>
            _audioFx.SetWeaponRenderersActive(_transform, ref weaponRenderers, active, onWeaponRenderersActive);

        public float GetReloadTime()
        {
            if (reloadPer == ReloadPer.Bullet && WeaponAnimation != null)
            {
                int add = _ammoModel.CalculateSplitReloadRounds(BulletsPerMagazine);
                return WeaponAnimation.GetAnimationDuration(WeaponRigHandler.WeaponRigType.Reload, new float[] { add });
            }
            return ReloadTime;
        }

        void CancelFiring() => isFiring = false;
        void CancelReloading() => WeaponAnimation?.CancelAnimation(WeaponRigHandler.WeaponRigType.Reload);
        public void ResetDefaultMuzzlePoint() { if (defaultMuzzlePoint != null) muzzlePoint = defaultMuzzlePoint; }
        public void UpdateUI()
        {
            var hud = RuntimeHud.Current;
            if (hud == null) return;
            var fireMode = GetFireType();
            string label = fireMode == FireType.Auto ? GameTexts.FireTypeAuto
                : fireMode == FireType.Semi ? GameTexts.FireTypeSemi
                : fireMode == FireType.Single ? GameTexts.FireTypeSingle : "--";
            hud.SetWeapon(new WeaponHudValue(bulletsLeft, bulletsPerClip, RemainingClips,
                HasInfiniteAmmo, Info.Type == FirearmType.Knife, label));
        }
        public void SetDefaultWeaponCameraFOV(float fov) => WeaponCamera.fieldOfView = fov;
        public Vector3 GetDefaultPosition() => _aimPresenter.DefaultPosition;

        public FireType GetFireType() => WeaponType switch
        {
            FirearmType.Machinegun => FireType.Auto,
            FirearmType.Burst => FireType.Semi,
            FirearmType.Knife => FireType.Undefined,
            _ => FireType.Single
        };

        public FirearmType WeaponType
        {
            get
            {
                if (currentGunType == FirearmType.None) currentGunType = Info.Type;
                return currentGunType;
            }
            set
            {
                currentGunType = value;
                triggerModule = null;
            }
        }

        public FirearmType OriginalWeaponType => Info.Type;
        public int GetCompactClips => _ammoModel.GetCompactClips(BulletsPerMagazine);
        public bool CanFire { get => bulletsLeft > 0 && _canFire && !isReloading && FireWhileRun; set => _canFire = value; }
        private float EffectiveFireInterval => Info.FireRate / Mathf.Max(0.01f,
            ActorScope.GetAttributes(PlayerReferences.gameObject).Evaluate(GameplayAttribute.FireRate, 1));

        public bool FireRatePassed => (Time.time - nextFireTime) > EffectiveFireInterval;
        public bool AllowQuickFire() => m_AllowQuickFire && bulletsLeft > 0 && FireRatePassed;

        public bool CanAim
        {
            get
            {
                if (WeaponType == FirearmType.Grenade || WeaponType == FirearmType.Knife) return false;
                if (controller.GetRunToAimBehavior() == PlayerRunToAimBehavior.BlockAim && controller.State == PlayerState.Running) return false;
                return _canAim;
            }
            set => _canAim = value;
        }

        bool CanReload => _ammoModel.CanReload(
            BulletsPerMagazine,
            controller.State == PlayerState.Running,
            isReloading,
            WeaponType == FirearmType.Knife,
            nextFireTime < Time.time);

        bool FireWhileRun => Services.Rules.fireWhileSprinting || controller.State != PlayerState.Running;
        public bool CanBeTaken() => _ammoModel.CanBeTaken(canBeTakenWhenIsEmpty);
        public bool IsOutOfAmmo() => _ammoModel.IsOutOfAmmo();

        public PlayerLocomotionController controller => PlayerReferences.PlayerLocomotionController;
        public PlayerNetworkHandler PlayerNetwork => PlayerReferences.playerNetwork;
        private FirearmInventory gunManager => PlayerReferences.gunManager;
        private PlayerRig _playerReferences;
        public PlayerRig PlayerReferences
        {
            get
            {
                if (_playerReferences == null) _playerReferences = transform.root.GetComponent<PlayerRig>();
                return _playerReferences;
            }
        }
        private WeaponRigHandler _anim;
        public WeaponRigHandler WeaponAnimation
        {
            get
            {
                if (_anim == null) _anim = GetComponentInChildren<WeaponRigHandler>();
                return _anim;
            }
        }

        [Serializable] public enum ShotInstanceMethod { Pooled, Instanced }
        [Serializable] public enum ReloadPer { Bullet, Magazine }
        public struct ShotInstanceData { public Vector3 Position; public Quaternion Rotation; public Vector3 ProjectedHitPoint; }

    #if UNITY_EDITOR
        public bool _aimRecord = false;
        public Vector3 _defaultPosition = new Vector3(-100, 0, 0);
        public Vector3 _defaultRotation = new Vector3(-100, 0, 0);
        private void OnDrawGizmos()
        {
            if (muzzlePoint == null) return;
            Gizmos.color = new Color(0, 1, 0, 0.4f);
            Gizmos.DrawSphere(muzzlePoint.position, 0.022f);
            Gizmos.color = Color.white;
        }
    #endif

        private void HandleAmmoPickupQuery(AmmoPickupQuery q) { if (OnPickUpAmmo(q.Bullets, q.Projectiles, q.WeaponId)) q.Consumed = true; }
        private void HandleRoundEnded(RoundEndedEvent e) => _enable = false;
    }
}
