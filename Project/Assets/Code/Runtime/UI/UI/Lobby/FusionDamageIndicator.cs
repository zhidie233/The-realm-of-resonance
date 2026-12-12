using DG.Tweening;
using Resonance.Multiplayer.Fusion;
using UnityEngine;

namespace Resonance.UI
{
    public sealed class FusionDamageIndicator : MonoBehaviour
    {
        [SerializeField] private RectTransform pivot;
        [SerializeField] private CanvasGroup indicator;
        private FusionSandboxActor observedActor;
        private int observedHits;
        private Vector3 origin;
        private Tween fade;

        internal void Render(FusionSandboxActor actor, FusionSandboxArena arena, bool enabledByRules)
        {
            if (!enabledByRules || actor == null || actor.Health <= 0 || observedActor != actor)
            {
                fade?.Kill();
                indicator.alpha = 0;
                observedActor = actor;
                observedHits = actor == null ? 0 : actor.DirectionalHits;
                return;
            }
            if (actor.DirectionalHits != observedHits)
            {
                observedHits = actor.DirectionalHits;
                origin = actor.LastHitOrigin;
                fade?.Kill();
                if (origin == Vector3.zero)
                {
                    indicator.alpha = 0;
                    return;
                }
                indicator.alpha = 1;
                fade = DOTween.To(() => indicator.alpha, value => indicator.alpha = value, 0, 1)
                    .SetDelay(2).SetEase(Ease.Linear).SetLink(gameObject);
            }
            if (indicator.alpha <= 0) return;

            var camera = arena.ViewTransform;
            var bearing = origin - camera.position;
            bearing.y = 0;
            bearing.Normalize();
            var forward = camera.forward;
            float angle = (1 - Vector3.Dot(forward, bearing)) * 90;
            pivot.eulerAngles = new Vector3(0, 0, Vector3.Cross(forward, bearing).y > 0 ? -angle : angle);
        }
    }
}
