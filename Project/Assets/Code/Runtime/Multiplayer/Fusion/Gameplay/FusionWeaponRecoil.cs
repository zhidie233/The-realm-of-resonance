using DG.Tweening;
using UnityEngine;

namespace Resonance.Multiplayer.Fusion
{
    internal sealed class FusionWeaponRecoil
    {
        private const float ExpoDuration = 6.931472f;
        private Tween motion;
        private float target;
        private float speed;
        private float releaseAt;

        internal float Kick { get; private set; }

        internal void Apply(float amount, float recoilSpeed, float maximum, float now)
        {
            target = Mathf.Min(maximum, Mathf.Max(target, Kick) + amount);
            speed = recoilSpeed;
            releaseAt = now + 0.12f;
            MoveTo(target);
        }

        internal void UpdateFiring(bool automaticFireHeld, float now)
        {
            if (target <= 0 || automaticFireHeld || now < releaseAt) return;
            target = 0;
            MoveTo(0);
        }

        internal void Reset()
        {
            motion?.Kill();
            Kick = target = 0;
        }

        private void MoveTo(float angle)
        {
            motion?.Kill();
            motion = DOVirtual.Float(Kick, angle, ExpoDuration / speed, value => Kick = value)
                .SetEase(Ease.OutExpo);
        }
    }
}
