using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;
using Resonance.Foundation;
namespace Resonance.Core
{

    public class ParticleFade : MonoBehaviour
    {
        [GameToggle] public bool StartFadeEmit = false;
        [GameToggle] public bool DestroyAfterTime = false;
        [Range(1, 20)] public float Emission = 12;
        [Range(1, 10)] public float DestroyTime = 7;

        private CancellationTokenSource emissionTransition;

        private void Start()
        {
            if (DestroyAfterTime) Invoke(nameof(DestroyParticles), DestroyTime);
            if (StartFadeEmit) BeginTransition(resetEmission: true, autoDestroy: false, onFinish: null);
        }

        private void OnDisable() => emissionTransition?.Cancel();

        private void DestroyParticles() => DoFadeOut();

        public void DoFadeOut(bool autoDestroy = true, Action onFinish = null) =>
            BeginTransition(resetEmission: false, autoDestroy, onFinish);

        private void BeginTransition(bool resetEmission, bool autoDestroy, Action onFinish)
        {
            emissionTransition?.Cancel();
            var operation = CancellationTokenSource.CreateLinkedTokenSource(destroyCancellationToken);
            emissionTransition = operation;
            UpdateEmissionAsync(resetEmission, autoDestroy, onFinish, operation).Forget();
        }

        private async UniTask UpdateEmissionAsync(bool resetEmission, bool autoDestroy, Action onFinish,
            CancellationTokenSource operation)
        {
            var token = operation.Token;
            try
            {
                var particles = GetComponent<ParticleSystem>();
                var rate = particles.emission;
                float endRate = resetEmission ? Emission : 0;
                var curve = rate.rateOverTime;
                if (resetEmission)
                {
                    curve = 0;
                    rate.rateOverTime = curve;
                }

                while (curve.constant != endRate)
                {
                    curve.constant = Mathf.MoveTowards(curve.constant, endRate, Time.deltaTime * 7);
                    rate.rateOverTime = curve;
                    await UniTask.Yield(PlayerLoopTiming.Update, token);
                }
                if (resetEmission) return;

                float lifetime = Mathf.Max(0, particles.main.startLifetime.constant);
                await UniTask.Delay(TimeSpan.FromSeconds(lifetime), cancellationToken: token);
                onFinish?.Invoke();
                if (autoDestroy && !token.IsCancellationRequested) Destroy(gameObject);
            }
            finally
            {
                if (ReferenceEquals(emissionTransition, operation)) emissionTransition = null;
                operation.Dispose();
            }
        }
    }
}
