using System;
using DG.Tweening;
using Resonance.Core;
using Resonance.Domain.Actors;
using Resonance.Foundation;
using Resonance.Multiplayer.Fusion;
using UnityEngine;
using UnityEngine.UI;

namespace Resonance.UI
{
    public sealed class FusionCombatFeedback : MonoBehaviour
    {
        [Serializable]
        private struct Reticle
        {
            public FirearmType type;
            public GameObject visual;
            public bool isStatic;
            public float aimSize;
            public float fireSize;
        }

        [SerializeField] private Canvas playerCanvas;
        [SerializeField] private Image stanceIcon;
        [SerializeField] private Sprite standIcon;
        [SerializeField] private Sprite crouchIcon;
        [SerializeField] private CanvasGroup crosshair;
        [SerializeField] private RectTransform crosshairRect;
        [SerializeField] private Reticle[] reticles;
        [SerializeField] private float[] weaponScales;
        [SerializeField] private bool fadeOnAim;
        [SerializeField] private float scaleLerp;
        [SerializeField] private float onFireScaleRate;
        [SerializeField] private float onCrouchReduce;
        [SerializeField] private RectTransform hitMarker;
        [SerializeField] private CanvasGroup hitAlpha;
        [SerializeField] private float hitDuration;
        [SerializeField] private float hitSize;
        [SerializeField] private AnimationCurve hitScaleCurve;
        [SerializeField] private AnimationCurve hitAlphaCurve;
        [SerializeField] private CanvasGroup damageScreen;

        private FusionSandboxActor observedActor;
        private int observedHits;
        private int observedDamage;
        private int observedShots;
        private int weaponId = -1;
        private int styleIndex;
        private Vector2 crosshairSize;
        private Vector2 hitMarkerSize;
        private Vector2 targetSize;
        private float showCrosshair = -1;
        private float nextFireScale;
        private Tween hitTween;
        private Tween damageTween;
        private Tween sizeTween;
        private Tween fadeTween;

        private void Awake()
        {
            crosshairSize = crosshairRect.sizeDelta;
            hitMarkerSize = hitMarker.sizeDelta;
            hitAlpha.alpha = 0;
            damageScreen.alpha = 0;
        }

        internal void Render(FusionSandboxActor actor, FusionSandboxArena arena, ProjectConfigRoot config)
        {
            bool alive = actor != null && actor.Health > 0;
            playerCanvas.enabled = alive;
            if (!alive || actor != observedActor)
            {
                hitTween?.Kill();
                damageTween?.Kill();
                hitAlpha.alpha = 0;
                damageScreen.alpha = 0;
                observedActor = actor;
                if (!alive) return;
                observedHits = actor.ConfirmedHits;
                observedDamage = actor.HealthHits;
                observedShots = actor.WeaponShots;
            }

            if (observedHits != actor.ConfirmedHits)
            {
                observedHits = actor.ConfirmedHits;
                ShowHit();
            }
            if (observedDamage != actor.HealthHits)
            {
                observedDamage = actor.HealthHits;
                ShowDamage(Mathf.Max(1 - actor.Health / (float)FusionSandboxActor.MaximumHealth, 0.25f),
                    arena.DamageOverlayHold);
            }
            stanceIcon.sprite = actor.IsCrouched ? crouchIcon : standIcon;
            RenderCrosshair(actor, config, !arena.LocalMenuOpen && !arena.IsRoundFinished && !arena.IsMatchFinished);
        }

        private void RenderCrosshair(FusionSandboxActor actor, ProjectConfigRoot config, bool show)
        {
            var weapon = actor.CurrentWeapon;
            int currentId = weapon == null ? -1 : weapon.PresentationId;
            if (currentId != weaponId)
            {
                weaponId = currentId;
                int selected = weapon == null ? 0 :
                    Array.FindIndex(reticles, reticle => reticle.type == config.GetWeapon(currentId).Type);
                styleIndex = Mathf.Max(0, selected);
                for (int i = 0; i < reticles.Length; i++)
                    reticles[i].visual.SetActive(reticles[i].visual == reticles[styleIndex].visual);
            }

            var style = reticles[styleIndex];
            bool visible = show && config.reticleEnabled;
            crosshair.gameObject.SetActive(visible);
            if (!visible) return;

            float alpha = actor.IsAiming && fadeOnAim && !style.isStatic ? 0 : 1;
            if (showCrosshair != alpha)
            {
                showCrosshair = alpha;
                fadeTween?.Kill();
                fadeTween = DOTween.To(() => crosshair.alpha, value => crosshair.alpha = value, alpha, 1)
                    .SetEase((time, _, _, _) => (1 - Mathf.Exp(-10 * time)) / (1 - Mathf.Exp(-10)))
                    .SetLink(gameObject);
            }
            if (style.isStatic)
            {
                sizeTween?.Kill();
                crosshairRect.sizeDelta = crosshairSize;
                observedShots = actor.WeaponShots;
                return;
            }

            var crouch = actor.MovementMode == LocomotionMode.Crouch ? onCrouchReduce : 0;
            var desiredSize = actor.IsAiming ? Vector2.one * style.aimSize :
                crosshairSize + Vector2.one * (currentId < 0 ? 0 : weaponScales[currentId]);
            desiredSize -= Vector2.one * crouch;
            bool fired = observedShots != actor.WeaponShots && Time.time >= nextFireScale;
            observedShots = actor.WeaponShots;
            if (fired)
            {
                crosshairRect.sizeDelta = Vector2.one * (style.fireSize - crouch);
                nextFireScale = Time.time + onFireScaleRate;
            }
            if (!fired && targetSize == desiredSize && sizeTween != null && sizeTween.IsActive()) return;
            if (crosshairRect.sizeDelta == desiredSize) return;
            targetSize = desiredSize;
            sizeTween?.Kill();
            sizeTween = DOTween.To(() => crosshairRect.sizeDelta, value => crosshairRect.sizeDelta = value, desiredSize, 1)
                .SetEase((time, _, _, _) => (1 - Mathf.Exp(-scaleLerp * time)) / (1 - Mathf.Exp(-scaleLerp)))
                .SetUpdate(true).SetLink(gameObject);
        }

        private void ShowHit()
        {
            hitTween?.Kill();
            hitTween = DOVirtual.Float(0, 1, hitDuration, time =>
            {
                hitMarker.sizeDelta = Vector2.Lerp(hitMarkerSize, Vector2.one * hitSize, hitScaleCurve.Evaluate(time));
                hitAlpha.alpha = hitAlphaCurve.Evaluate(time);
            }).SetEase(Ease.Linear).SetUpdate(true).SetLink(gameObject);
        }

        private void ShowDamage(float amount, float hold)
        {
            damageTween?.Kill();
            float initial = damageScreen.alpha;
            float atRelease = Mathf.Lerp(amount, initial, Mathf.Exp(-6 * hold));
            damageTween = DOVirtual.Float(0, hold + amount, hold + amount, time =>
            {
                float elapsed = time - hold;
                damageScreen.alpha = elapsed <= 0
                    ? Mathf.Lerp(amount, initial, Mathf.Exp(-6 * time))
                    : amount - elapsed + 1f / 6 + (atRelease - amount - 1f / 6) * Mathf.Exp(-6 * elapsed);
            }).SetEase(Ease.Linear).SetLink(gameObject).OnComplete(() => damageScreen.alpha = 0);
        }
    }
}
