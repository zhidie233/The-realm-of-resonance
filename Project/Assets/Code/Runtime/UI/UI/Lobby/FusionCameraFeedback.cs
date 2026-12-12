using DG.Tweening;
using Resonance.Core;
using Resonance.Domain.Actors;
using Resonance.Foundation;
using Resonance.Multiplayer.Fusion;
using UnityEngine;
using UnityEngine.UI;

namespace Resonance.UI
{
    public sealed class FusionCameraFeedback : MonoBehaviour
    {
        [SerializeField] private CameraMotionRigConfig motion;
        [SerializeField] private float standingHeight;
        [SerializeField] private float crouchedHeight;
        [SerializeField] private float crouchDuration;
        [SerializeField] private float slideTilt;
        [SerializeField] private int scopedWeapon;
        [SerializeField] private Sprite scopeTexture;
        [SerializeField] private float scopeDuration;
        [SerializeField] private float scopeDelay;
        [SerializeField] private float breathingAmplitude;
        [SerializeField] private CanvasGroup scopeAlpha;
        [SerializeField] private GameObject scopeContent;
        [SerializeField] private Image scopeImage;
        [SerializeField] private AnimationCurve scopeCurve;
        private FusionSandboxActor observedActor;
        private int observedLandings;
        private float landingPitch;
        private float sideTilt;
        private float aimBegan;
        private bool scopeAiming;
        private bool stanceStarted;
        private bool crouched;
        private float cameraHeight;
        private float slideRoll;
        private Quaternion rotation = Quaternion.identity;
        private Tween landing;
        private Tween scopeFade;
        private Tween stance;

        internal void Render(FusionSandboxActor actor, FusionSandboxArena arena, bool sway)
        {
            if (actor != observedActor)
            {
                observedActor = actor;
                observedLandings = actor == null ? 0 : actor.Landings;
                ResetMotion();
            }
            if (actor == null || actor.Health <= 0)
            {
                HideScope(arena);
                ResetMotion();
                arena.SetCameraMotion(Quaternion.identity, 0, 0);
                return;
            }

            bool canScope = actor.CurrentWeapon != null && actor.CurrentWeapon.PresentationId == scopedWeapon;
            if (canScope)
                RenderScope(arena, actor.IsAiming && !actor.IsReloading && !arena.LocalMenuOpen &&
                    !arena.IsRoundFinished && !arena.IsMatchFinished);
            else
                HideScope(arena);

            RenderStance(actor);
            if (observedLandings != actor.Landings)
            {
                observedLandings = actor.Landings;
                landing?.Kill();
                landing = DOVirtual.Float(0, 1, motion.downMotionDuration,
                    progress => landingPitch = motion.downPitchMovement.Evaluate(progress) * motion.DownAmount)
                    .SetEase(Ease.Linear).SetLink(gameObject).OnComplete(() => landingPitch = 0);
            }

            if (GameCursor.IsLocked && sway)
            {
                float roll = actor.MovementMode == LocomotionMode.Slide ? 0 :
                    Mathf.Clamp(-GameInputDevices.GetAxis("Mouse X") * motion.tiltAngle, -motion.tiltAngle, motion.tiltAngle);
                if (motion.sideMoveEffector > 0)
                {
                    sideTilt = Mathf.Lerp(sideTilt, -InputHandler.HorizontalAxis * motion.sideMoveEffector,
                        Time.deltaTime * motion.smooth * 2);
                    roll += sideTilt;
                }
                float time = (Time.time - aimBegan) / motion.breathePeriod;
                var breath = scopeAiming ? breathingAmplitude *
                    new Vector3(Mathf.Cos(time * 0.5f), Mathf.Sin(time), 0) : Vector3.zero;
                breath.z = actor.IsAiming ? roll * motion.aimMultiplier : roll;
                rotation = Quaternion.Slerp(rotation, Quaternion.Euler(breath), Time.smoothDeltaTime * motion.smooth);
            }
            arena.SetCameraMotion(rotation * Quaternion.Euler(landingPitch, 0, 0),
                cameraHeight - actor.EyeHeightFromFeet, slideRoll);
        }

        private void RenderStance(FusionSandboxActor actor)
        {
            bool isCrouched = actor.IsCrouched;
            float targetHeight = isCrouched ? crouchedHeight : standingHeight;
            if (!stanceStarted)
            {
                stanceStarted = true;
                crouched = isCrouched;
                cameraHeight = targetHeight;
            }
            else if (crouched != isCrouched)
            {
                crouched = isCrouched;
                stance?.Kill();
                stance = DOTween.To(() => cameraHeight, value => cameraHeight = value, targetHeight, crouchDuration)
                    .SetEase(Ease.Linear).SetLink(gameObject);
            }
            float targetRoll = actor.MovementMode == LocomotionMode.Slide ? slideTilt : 0;
            slideRoll = Mathf.Lerp(slideRoll, targetRoll, Time.deltaTime * 4);
        }

        private void RenderScope(FusionSandboxArena arena, bool aiming)
        {
            if (scopeAiming == aiming) return;
            scopeAiming = aiming;
            scopeFade?.Kill();
            if (aiming)
            {
                aimBegan = Time.time;
                scopeContent.SetActive(true);
                scopeImage.sprite = scopeTexture;
            }
            scopeFade = DOTween.To(() => scopeAlpha.alpha, alpha => scopeAlpha.alpha = alpha,
                aiming ? 1 : 0, scopeDuration).SetEase(scopeCurve).SetLink(gameObject);
            if (aiming)
                scopeFade.SetDelay(scopeDelay).OnStart(() => arena.SetWeaponCameraVisible(false));
            else
                scopeFade.OnComplete(() => HideScope(arena));
        }

        private void HideScope(FusionSandboxArena arena)
        {
            if (!scopeContent.activeSelf) return;
            scopeFade?.Kill();
            scopeAiming = false;
            scopeAlpha.alpha = 0;
            scopeContent.SetActive(false);
            arena.SetWeaponCameraVisible(true);
        }

        private void ResetMotion()
        {
            landing?.Kill();
            stance?.Kill();
            stanceStarted = false;
            landingPitch = 0;
            sideTilt = 0;
            slideRoll = 0;
            rotation = Quaternion.identity;
        }
    }
}
