using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.UI;
using System;
namespace Resonance.UI
{

    public class ScopeOverlay : MonoBehaviour
    {
        private static ScopeOverlay _instance;
        public static ScopeOverlay Instance
        {
            get
            {
                if (_instance == null)
                {
                    _instance = FindObjectOfType<ScopeOverlay>();
                }
                return _instance;
            }
        }

        public AnimationCurve transitionCurve = AnimationCurve.EaseInOut(0, 0, 1, 1);
        public GameObject content;
        public Image scopeImage;
        public CanvasGroup scopeAlpha;
        private CancellationTokenSource fade;

        public void SetActive(bool active)
        {
            scopeAlpha.alpha = 0;
            content.SetActive(active);
        }

        public void SetupWeapon(SniperScopeOverlay weapon)
        {
            scopeImage.sprite = weapon.ScopeTexture;
            scopeAlpha.alpha = 0;
        }
        public void Crossfade(bool fadeIn, float speed, float delay = 0, Action onFinish = null, Action onStart = null)
        {
            fade?.Cancel();
            var operation = CancellationTokenSource.CreateLinkedTokenSource(destroyCancellationToken);
            fade = operation;
            CrossfadeAsync(fadeIn, speed, delay, onFinish, onStart, operation).Forget();
        }

        private void OnDisable() => fade?.Cancel();

        private async UniTask CrossfadeAsync(bool fadeIn, float speed, float delay,
            Action onFinish, Action onStart, CancellationTokenSource operation)
        {
            var token = operation.Token;
            try
            {
                float origin = scopeAlpha.alpha;
                float target = fadeIn ? 1 : 0;
                if (fadeIn) content.SetActive(true);

                if (delay > 0) await UniTask.Delay(TimeSpan.FromSeconds(delay), cancellationToken: token);
                onStart?.Invoke();
                float elapsed = 0;
                while (elapsed < 1)
                {
                    token.ThrowIfCancellationRequested();
                    elapsed += speed > 0 ? Time.deltaTime / speed : 1;
                    scopeAlpha.alpha = Mathf.Lerp(origin, target, transitionCurve.Evaluate(elapsed));
                    await UniTask.Yield(PlayerLoopTiming.Update, token);
                }
                onFinish?.Invoke();
                if (!fadeIn && !token.IsCancellationRequested) content.SetActive(false);
            }
            finally
            {
                if (ReferenceEquals(fade, operation)) fade = null;
                operation.Dispose();
            }
        }
    }
}
