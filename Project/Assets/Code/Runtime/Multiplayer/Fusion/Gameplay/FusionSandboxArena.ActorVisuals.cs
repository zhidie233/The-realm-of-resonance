using System;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.Rendering.Universal;

namespace Resonance.Multiplayer.Fusion
{
    public sealed partial class FusionSandboxArena
    {
        [SerializeField] private AssetReferenceGameObject[] actorVisuals = Array.Empty<AssetReferenceGameObject>();
        [SerializeField] private AssetReferenceGameObject[] firstPersonVisuals = Array.Empty<AssetReferenceGameObject>();
        [SerializeField] private RuntimeAnimatorController playerAnimator;
        [SerializeField] private RuntimeAnimatorController botAnimator;
        [SerializeField] private Transform playerViewRoot;
        [SerializeField] private Animator weaponHeadAnimator;
        private FusionWeaponModels firstPersonRig;
        private FusionStride stride;
        private Quaternion strideRotation = Quaternion.identity;
        private int firstPersonTeam;
        private float hipFieldOfView;
        private float weaponFieldOfView;
        private Camera weaponViewCamera;
        private int pickupStarts;
        private bool weaponCameraVisible = true;
        private Quaternion cameraMotion = Quaternion.identity;
        private float cameraHeightOffset;
        private float slideCameraRoll;

        public void SetCameraMotion(Quaternion motion, float heightOffset, float slideRoll)
        {
            cameraMotion = motion;
            cameraHeightOffset = heightOffset;
            slideCameraRoll = slideRoll;
        }

        public void SetWeaponCameraVisible(bool visible)
        {
            weaponCameraVisible = visible;
            if (weaponViewCamera != null) weaponViewCamera.enabled = visible;
        }

        public void ApplyFieldOfView(float viewFov, float weaponFov)
        {
            if (arenaCamera == null) return;
            if (viewFov > 0f) hipFieldOfView = Mathf.Clamp(viewFov, 1f, 179f);
            if (weaponFov > 0f) weaponFieldOfView = Mathf.Clamp(weaponFov, 1f, 179f);
            if (weaponViewCamera != null && weaponFieldOfView > 0f)
                weaponViewCamera.fieldOfView = weaponFieldOfView;
        }

        internal GameObject FindActorVisual(int team, IFusionMatchRuntime runtime)
        {
            if (runtime == null || actorVisuals.Length < 3) return null;
            var reference = actorVisuals[team == 3 ? 2 : team == 2 ? 1 : 0];
            return reference == null ? null : runtime.FindPrefab(reference.AssetGUID);
        }

        internal RuntimeAnimatorController FindActorAnimator(bool isBot) => isBot ? botAnimator : playerAnimator;
        internal bool UsesFirstPersonCamera => arenaCamera != null && arenaCamera.enabled &&
            Runner.Config.PeerMode == global::Fusion.NetworkProjectConfig.PeerModes.Single;

        private void UpdateFirstPersonRig(FusionSandboxActor actor)
        {
            if (firstPersonRig != null && firstPersonTeam != actor.Team)
            {
                arenaCamera.GetComponent<UniversalAdditionalCameraData>().cameraStack.Remove(weaponViewCamera);
                Destroy(firstPersonRig.gameObject);
                firstPersonRig = null;
                ResetLook(actor.transform.eulerAngles.y);
            }
            if (firstPersonRig == null)
            {
                if (hipFieldOfView <= 0f) hipFieldOfView = arenaCamera.fieldOfView;
                if (firstPersonVisuals.Length < 2 || matchRuntime == null) return;
                var reference = firstPersonVisuals[actor.Team == 2 ? 1 : 0];
                var prefab = matchRuntime.FindPrefab(reference.AssetGUID);
                if (prefab == null) return;
                var rig = Instantiate(prefab, arenaCamera.transform, false);
                firstPersonRig = rig.GetComponent<FusionWeaponModels>();
                stride = rig.GetComponent<FusionStride>();
                firstPersonTeam = actor.Team;
                weaponViewCamera = rig.GetComponent<Camera>();
                weaponViewCamera.enabled = weaponCameraVisible;
                if (weaponFieldOfView > 0f) weaponViewCamera.fieldOfView = weaponFieldOfView;
                arenaCamera.GetComponent<UniversalAdditionalCameraData>().cameraStack.Add(weaponViewCamera);
            }

            var weapon = actor.Health > 0 && !actor.WeaponsHiddenOnLadder ? actor.CurrentWeapon : null;
            if (pickupStarts != actor.PickupStarts)
            {
                pickupStarts = actor.PickupStarts;
                weaponHeadAnimator.Play("TakeGun", 0, 0);
            }
            bool aiming = weapon != null && actor.IsAiming && !LocalMenuOpen;
            if (weapon != null && !weapon.BlockAimFieldOfView)
            {
                float sprintFov = actor.IsSprinting ? movement.sprintFov : 0f;
                arenaCamera.fieldOfView = Mathf.Lerp(arenaCamera.fieldOfView,
                    aiming ? weapon.AimFieldOfView : hipFieldOfView + sprintFov, Time.deltaTime * weapon.AimSpeed);
            }
            firstPersonRig.Equip(weapon?.PresentationId ?? -1);
            firstPersonRig.PresentFirstPersonWeapon(weapon, aiming, actor.IsReloading, actor.PresentedShots,
                actor.ThrowStarts, actor.IsQuickAction, actor.Magazine > 0, weaponHeadAnimator, actor.ReloadPhase);
            firstPersonRig.UpdateAim(weapon, aiming);
            strideRotation = stride.Present(actor, aiming, LocalMenuOpen);
        }
    }
}
