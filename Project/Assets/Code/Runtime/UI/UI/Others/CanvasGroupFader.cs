using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using DG.Tweening;
using UnityEngine;

namespace Resonance.UI
{
    public class CanvasGroupFader : MonoBehaviour
    {
        [Range(0.1f, 3)] public float duration = 0.75f;
        public AnimationCurve fadeCurve = AnimationCurve.EaseInOut(0, 0, 1, 1);

        private CanvasGroup cachedGroup;
        private CancellationTokenSource activeFade;
        private CanvasGroup Group => cachedGroup != null ? cachedGroup : cachedGroup = GetComponent<CanvasGroup>();

        public void SetAlpha(float alpha)
        {
            Group.alpha = alpha;
            if (alpha > 0) gameObject.SetActive(true);
        }

        public void FadeIn(float length = 0, Action onFinish = null) =>
            FadeAsync(true, length, onFinish).Forget();

        public void FadeOut(float length = 0, Action onFinish = null) =>
            FadeAsync(false, length, onFinish).Forget();

        public UniTask FadeInAsync(float length, CancellationToken cancellationToken) =>
            FadeAsync(true, length, cancellationToken: cancellationToken);

        public UniTask FadeOutAsync(float length, CancellationToken cancellationToken) =>
            FadeAsync(false, length, cancellationToken: cancellationToken);

        private async UniTask FadeAsync(bool fadeIn, float length, Action onFinish = null,
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            activeFade?.Cancel();
            gameObject.SetActive(true);
            var fade = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, destroyCancellationToken);
            activeFade = fade;
            try
            {
                float fadeDuration = length > 0 ? length : duration;
                await AnimateAlphaAsync(Group, fadeIn ? 0 : 1, fadeIn ? 1 : 0, fadeDuration, fade.Token, fadeCurve);
            }
            finally
            {
                if (ReferenceEquals(activeFade, fade)) activeFade = null;
                fade.Dispose();
            }

            onFinish?.Invoke();
            if (!fadeIn && activeFade == null)
                gameObject.SetActive(false);
        }

        internal static async UniTask AnimateAlphaAsync(CanvasGroup group, float from, float to, float seconds,
            CancellationToken cancellationToken, AnimationCurve curve = null)
        {
            cancellationToken.ThrowIfCancellationRequested();
            group.alpha = from;
            var tween = DOTween.To(() => group.alpha, value => group.alpha = value, to, seconds).SetEase(Ease.Linear);
            if (curve != null) tween.SetEase(curve);
            try
            {
                await UniTask.WaitUntil(() => !tween.IsActive(), cancellationToken: cancellationToken);
            }
            finally
            {
                tween.Kill();
            }
        }

        private void OnDisable() => activeFade?.Cancel();
    }
}
