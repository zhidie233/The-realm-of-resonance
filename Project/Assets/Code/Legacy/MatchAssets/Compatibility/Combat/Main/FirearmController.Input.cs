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
        public void Setup(bool initial = false)
        {
            var mode = AmmoType == AmmunitionType.Clips ? AmmoStorageMode.Clips : AmmoStorageMode.Bullets;
            _ammoModel.Configure(mode, BulletsPerMagazine, numberOfClips, initial);
            EventBus.Publish(new LocalAmmoUpdatedEvent(_ammoModel.CurrentMagazine));

            if (WeaponType != FirearmType.Shotgun && WeaponType != FirearmType.Sniper)
                reloadPer = ReloadPer.Magazine;

            _aimPresenter.CaptureDefaults(transform);
            if (PlayerCamera == null) PlayerCamera = PlayerReferences.playerCamera;
            WeaponCamera = PlayerReferences.weaponCamera;
            WeaponCamera.fieldOfView = RuntimeServices.Settings != null ? (float)RuntimeServices.Settings.GetSettingOf("武器FOV") : 55;
            CanAim = true;
            ResolveInitialFireMode();
            ConfigureFirePipeline();
        }

        private void ResolveInitialFireMode()
        {
            if (WeaponType != FirearmType.Machinegun && WeaponType != FirearmType.Pistol && WeaponType != FirearmType.Burst) return;

            FireModeOption preferred = WeaponType == FirearmType.Machinegun
                ? FireModeOption.Auto
                : (WeaponType == FirearmType.Burst ? FireModeOption.Burst : FireModeOption.Single);
            FireModeOption resolved = FireModeSelector.ResolveInitialMode(preferred, CanAuto, CanSemi, CanSingle);
            if (resolved != preferred)
            {
                WeaponType = resolved == FireModeOption.Auto
                    ? FirearmType.Machinegun
                    : (resolved == FireModeOption.Burst ? FirearmType.Burst : FirearmType.Pistol);
            }
        }

        protected virtual void Update()
        {
            if (!_enable) return;

            InputUpdate();
            Aim();
            DetermineUpperState();

            _spreadModel.CurrentSpread = spread;
            bool isCrouching = PlayerReferences.PlayerLocomotionController.State == PlayerState.Crouching;
            spread = _spreadModel.Step(isFiring, isCrouching, spreadPerSecond, decreaseSpreadPerSec, extraSpread);
        }

        void InputUpdate()
        {
            if (Services.Rules.isChatOpen || !gunManager.isGameStarted || !Services.Menu.isCursorLocked) return;

            bool fireDown = GameInput.Fire(GameInputType.Down);
            if (!CommonUtil.isMobile)
            {
                if (CanFire)
                {
                    if (fireDown) SingleFire();
                    if (GameInput.Fire()) LoopFire();
                }
                else if (fireDown && bulletsLeft <= 0 && !isReloading)
                {
                    PlayEmptyFireSound();
                }

                isAiming = GameInput.Aim() && CanAim;
            }

            if (fireDown && isReloading && (WeaponType == FirearmType.Sniper || WeaponType == FirearmType.Shotgun) && bulletsLeft > 0)
            {
                CancelReloading();
            }

            if (Services.Menu.isCursorLocked) Services.Reticle.OnAim(isAiming);
            if (GameInput.Reload() && CanReload) Reload();
            if (WeaponType == FirearmType.Machinegun || WeaponType == FirearmType.Burst || WeaponType == FirearmType.Pistol) ChangeTypeFire();

            if (!CommonUtil.isMobile && WeaponType != FirearmType.Grenade && WeaponType != FirearmType.Knife)
            {
                if (WeaponType == FirearmType.Machinegun)
                {
                    isFiring = GameInput.Fire() && CanFire;
                }
                else if (fireDown && CanFire)
                {
                    isFiring = true;
                    CancelInvoke(nameof(CancelFiring));
                    Invoke(nameof(CancelFiring), 0.12f);
                }
            }
        }

        void ChangeTypeFire()
        {
            if (!GameInput.SwitchFireMode()) return;

            FireModeOption current = WeaponType == FirearmType.Machinegun
                ? FireModeOption.Auto
                : (WeaponType == FirearmType.Burst ? FireModeOption.Burst : FireModeOption.Single);
            FireModeOption next = FireModeSelector.CycleNextMode(current, CanAuto, CanSemi, CanSingle);
            WeaponType = next == FireModeOption.Auto
                ? FirearmType.Machinegun
                : (next == FireModeOption.Burst ? FirearmType.Burst : FirearmType.Pistol);
            UpdateUI();
            gunManager.PlaySound(0);
        }

        void SingleFire()
        {
            if ((PlayerReferences.PlayerLocomotionController.State == PlayerState.Running && Time.time - lastShotTime > EffectiveFireInterval * 2) || pendingFirstShot)
            {
                if (pendingFirstShot) return;
                isFiring = true;
                pendingFirstShot = true;
                FireAfterSprintAsync(false, WeaponActionToken).Forget();
            }
            else
            {
                GunTypeFire(false);
            }
            lastShotTime = Time.time;
        }

        void LoopFire()
        {
            if (triggerModule == null) ConfigureFirePipeline();
            if (configuredTrigger != WeaponTrigger.Automatic && configuredTrigger != WeaponTrigger.Charged) return;
            if ((PlayerReferences.PlayerLocomotionController.State == PlayerState.Running && Time.time - lastShotTime > EffectiveFireInterval * 5) || pendingFirstShot)
            {
                if (pendingFirstShot) return;
                isFiring = true;
                pendingFirstShot = true;
                FireAfterSprintAsync(true, WeaponActionToken).Forget();
            }
            else
            {
                GunTypeFire(true);
            }
            lastShotTime = Time.time;
        }

        private CancellationToken WeaponActionToken =>
            (weaponActions ??= CancellationTokenSource.CreateLinkedTokenSource(destroyCancellationToken)).Token;

        private async UniTask FireAfterSprintAsync(bool auto, CancellationToken cancellationToken)
        {
            await UniTask.Delay(TimeSpan.FromSeconds(Mathf.Max(0, delayFireOnSprinting)),
                cancellationToken: cancellationToken);
            pendingFirstShot = false;
            if (!auto || GameInput.Fire(GameInputType.Down))
                GunTypeFire(auto);
        }

        private void CancelWeaponActions()
        {
            var actions = weaponActions;
            weaponActions = null;
            actions?.Cancel();
            actions?.Dispose();
            isBursting = false;
        }

        private void ConfigureFirePipeline()
        {
            var definition = WeaponType == OriginalWeaponType ? Info.Definition : null;
            (configuredTrigger, configuredBallistics) = definition != null
                ? (definition.Trigger, definition.Ballistics)
                : WeaponDefinition.LegacyBehavior(WeaponType);
            triggerModule = new WeaponTriggerModule(configuredTrigger);
            ballisticsModules ??= new Dictionary<WeaponBallistics, IBallisticsModule>
            {
                [WeaponBallistics.StandardRound] = new WeaponBallisticsModule(FireStandardRound),
                [WeaponBallistics.PrecisionRound] = new WeaponBallisticsModule(SniperFire),
                [WeaponBallistics.Pellets] = new WeaponBallisticsModule(ShotgunFire),
                [WeaponBallistics.Throwable] = new WeaponBallisticsModule(() =>
                {
                    if (!grenadeFired) GrenadeFire();
                }),
                [WeaponBallistics.Melee] = new WeaponBallisticsModule(() =>
                {
                    if (!alreadyKnife) KnifeFire();
                }),
            };
        }

        private void FireStandardRound()
        {
            if (configuredTrigger == WeaponTrigger.Burst)
            {
                if (!isBursting) BurstFireAsync(WeaponActionToken).Forget();
            }
            else
            {
                MachineGunFire();
            }
        }

        void GunTypeFire(bool auto)
        {
            if (customWeapon != null)
            {
                customWeapon.OnFireDown();
                return;
            }
            if (triggerModule == null) ConfigureFirePipeline();
            if (triggerModule.Accepts(auto, Time.time) && ballisticsModules.TryGetValue(configuredBallistics, out var module))
                module.Fire();
        }

    }
}
