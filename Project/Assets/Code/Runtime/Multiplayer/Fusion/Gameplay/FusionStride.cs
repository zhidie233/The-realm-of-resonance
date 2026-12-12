using DG.Tweening;
using Resonance.Core;
using Resonance.Domain.Actors;
using UnityEngine;

namespace Resonance.Multiplayer.Fusion
{
    public sealed class FusionStride : MonoBehaviour
    {
        [System.Serializable]
        private sealed class SprintPose
        {
            public Transform visual;
            public Vector3 position;
            public Vector3 rotation;
            public Vector3 reloadPosition;
            public Vector3 reloadRotation;
            public float inSpeed;
            public float outSpeed;
            public float rotationSpeed;
            public float acceleration;
            public AnimationCurve curve;
            private Pose rest;
            private bool sprinting;
            private bool reloading;
            private Tween transition;
            private Tween ramp;

            public void Capture() => rest = new Pose(visual.localPosition, visual.localRotation);

            public void Present(bool sprint, bool reload)
            {
                sprint &= visual.gameObject.activeInHierarchy;
                if (sprinting == sprint && (!sprint || reloading == reload)) return;
                bool entering = sprint && !sprinting;
                sprinting = sprint;
                reloading = reload;
                ramp?.Kill();
                transition?.Kill();
                var target = sprint ? new Pose(reload ? reloadPosition : position,
                    Quaternion.Euler(reload ? reloadRotation : rotation)) : rest;
                const float expoDuration = 6.931472f;
                float duration = expoDuration / (sprint ? inSpeed : outSpeed);
                transition = DOTween.Sequence().SetUpdate(UpdateType.Late).SetLink(visual.gameObject)
                    .Join(visual.DOLocalMove(target.position, duration).SetEase(Ease.OutExpo))
                    .Join(visual.DOLocalRotateQuaternion(target.rotation, duration / rotationSpeed).SetEase(Ease.OutExpo));
                if (entering)
                {
                    transition.timeScale = 0;
                    ramp = DOVirtual.Float(0, 1, expoDuration / acceleration, t => transition.timeScale = curve.Evaluate(t))
                        .SetEase(Ease.OutExpo).SetLink(visual.gameObject);
                }
            }
        }

        [SerializeField] private Transform pivot;
        [SerializeField] private SwaySettings settings;
        [SerializeField] private Vector2 headBob;
        [SerializeField] private Transform arms;
        [SerializeField] private float push;
        [SerializeField] private float sideAngle;
        [SerializeField] private float aimMultiplier;
        [SerializeField] private float pushSpeed;
        [SerializeField] private float tiltSpeed;
        [SerializeField] private SprintPose[] sprintPoses;
        private Tween cycle;
        private Vector3 angles;
        private Vector2 direction;
        private bool grounded;
        private bool moving;
        private bool running;
        private bool aiming;

        private void Awake()
        {
            foreach (var pose in sprintPoses) pose.Capture();
            var armOrigin = arms.localPosition;
            var armRotation = arms.localRotation;
            var pushMotion = arms.DOLocalMove(armOrigin, 1).SetEase(Ease.Linear).SetAutoKill(false).SetLink(gameObject);
            var sideMotion = arms.DOLocalRotateQuaternion(armRotation, 1)
                .SetEase(Ease.Linear).SetAutoKill(false).SetLink(gameObject);
            var origin = pivot.localPosition;
            var rotation = pivot.localRotation;
            var position = DOTween.To(() => pivot.localPosition, value => pivot.localPosition = value, origin, 1)
                .SetEase(Ease.Linear).SetAutoKill(false).SetLink(gameObject);
            var tilt = DOTween.To(() => angles, value =>
            {
                angles = value;
                pivot.localRotation = rotation * Quaternion.Euler(value);
            }, Vector3.zero, 1).SetEase(Ease.Linear).SetAutoKill(false).SetLink(gameObject);

            const float turn = 2 * Mathf.PI;
            cycle = DOVirtual.Float(0, turn, turn * Time.fixedDeltaTime, phase =>
            {
                float weight = aiming ? aimMultiplier : 1;
                float depth = direction.y * push * weight * (aiming ? 0.1f : 1);
                var lean = armRotation * Quaternion.Euler(0, 0, -direction.x * sideAngle * weight);
                pushMotion.ChangeEndValue(armOrigin + Vector3.back * depth, 1f / pushSpeed, true).Play();
                sideMotion.ChangeEndValue(lean, 1f / tiltSpeed, true).Play();
                float pitch = Wave(settings.pitchCurve, phase * 2);
                float roll = Wave(settings.rollCurve, phase);
                float amount = running ? settings.RunOscillationAmount : settings.WalkOscillationAmount;
                if (!moving) amount *= 0.1f;
                if (aiming) amount *= settings.AimIntensity;
                var offset = new Vector3(moving ? roll : 0, settings.pitchTowardUp ? pitch : -pitch, 0);
                var euler = new Vector3(pitch * (running ? settings.RunEulerXAmount : settings.EulerXAmount),
                    0, roll * (running ? settings.RunEulerZAmount : settings.EulerZAmount));
                if (aiming) euler *= settings.aimRotationIntensity;
                float duration = 1f / (running ? settings.RunLerpSpeed : settings.WalkLerpSpeed);
                position.ChangeEndValue(grounded ? origin + offset * amount : origin, duration, true).Play();
                tilt.ChangeEndValue(moving ? euler : Vector3.zero, duration, true).Play();
            }).SetEase(Ease.Linear).SetLoops(-1).SetUpdate(UpdateType.Fixed).SetLink(gameObject);
        }

        internal Quaternion Present(FusionSandboxActor actor, bool isAiming, bool menuOpen)
        {
            float speed = actor.PlanarVelocity.magnitude;
            direction = menuOpen ? Vector2.zero : Vector2.ClampMagnitude(actor.PlanarVelocity, 1);
            grounded = actor.MovementMode is LocomotionMode.Grounded or LocomotionMode.Crouch or LocomotionMode.Slide;
            moving = grounded && !menuOpen && speed > 0.1f;
            running = moving && actor.IsSprinting;
            aiming = isAiming;
            bool sprint = running && speed > 1 && !aiming && !actor.IsFiring;
            foreach (var pose in sprintPoses) pose.Present(sprint, actor.IsReloading);
            cycle.timeScale = !moving ? settings.idleBobbingSpeed : running
                ? speed * 0.03f * settings.RunSpeedMultiplier
                : speed * 0.06f * settings.WalkSpeedMultiplier;
            return Quaternion.Euler(angles.x * 0.33f * headBob.x, 0, angles.z * headBob.y);
        }

        private static float Wave(AnimationCurve curve, float phase) =>
            2 * Mathf.Clamp01(curve.Evaluate((Mathf.Sin(phase) + 1) * 0.5f)) - 1;
    }
}
