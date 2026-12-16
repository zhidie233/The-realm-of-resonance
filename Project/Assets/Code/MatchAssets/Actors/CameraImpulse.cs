using DG.Tweening;
using UnityEngine;
using System.Collections.Generic;
using Resonance.Foundation;
using Resonance.Core;
using Resonance.World;
namespace Resonance.Actors
{

    public class CameraImpulse : MonoBehaviour
    {
        private Vector3 OriginPosition;
        private readonly Dictionary<string, ActiveShake> shakersRunning = new Dictionary<string, ActiveShake>();
        private sealed class ActiveShake
        {
            internal ShakePreset Preset;
            internal float Influence;
            internal float Envelope = 1;
            internal Tween Fade;
        }
        private Transform m_Transform;
        private Vector3 tempVector = Vector3.zero;
        float valX = 0;
        float valY = 0;
        float iAmplitude = 1;
        float iFrequency = 0;
        float maxAmplitude = 0;

        private void Awake()
        {
            m_Transform = transform;
            SetCurrentAsOriginPosition();
        }

        public void SetCurrentAsOriginPosition()
        {
            if (m_Transform == null) m_Transform = transform;
            OriginPosition = m_Transform.localEulerAngles;
        }

        private void OnEnable()
        {
            EventBus.Subscribe<CameraShakeEvent>(OnEvt_onLocalPlayerShake_OnShake);
        }

        private void OnDisable()
        {
            EventBus.Unsubscribe<CameraShakeEvent>(OnEvt_onLocalPlayerShake_OnShake);
            Stop();
        }

        public void SetShake(ShakePreset present, string key = "global")
        {
            AddShake(present, key, 1);
        }

        public void Stop()
        {
            foreach (var shake in shakersRunning.Values)
                shake.Fade?.Kill();
            shakersRunning.Clear();
            m_Transform.localRotation = Quaternion.Euler(OriginPosition);
        }

        void OnShake(ShakePreset present, string key, float influence)
        {
            AddShake(present, key, influence);
        }

        public void AddShake(ShakePreset present, string key, float influenced = 1)
        {
            if (present == null) return;
            RemoveShake(key);
            var shake = new ActiveShake { Preset = present, Influence = influenced };
            shakersRunning.Add(key, shake);
            if (!present.Loop)
            {
                float duration = present.Duration * (1 - present.fadeInTime);
                shake.Fade = DOTween.To(() => shake.Envelope, value => shake.Envelope = value, 0, duration)
                    .SetEase(Ease.Linear).OnComplete(() => RemoveShake(key));
            }
        }

        public void RemoveShake(string key)
        {
            if (!shakersRunning.Remove(key, out var shake)) return;
            shake.Fade?.Kill();
            if (shakersRunning.Count == 0)
                m_Transform.localRotation = Quaternion.Euler(OriginPosition);
        }

        private void LateUpdate()
        {
            if (shakersRunning.Count == 0) return;
            Vector3 offset = Vector3.zero;
            foreach (var shake in shakersRunning.Values)
            {
                var preset = shake.Preset;
                float amplitude = preset.amplitude * shake.Envelope;
                if (preset.shakeMethod == ShakePreset.ShakeMethod.PerlinNoise)
                    offset += Shake(amplitude, preset.frequency, preset.octaves, preset.persistence, preset.lacunarity,
                        preset.burstFrequency, preset.burstContrast, shake.Influence);
                else if (preset.shakeMethod == ShakePreset.ShakeMethod.RandomSet)
                    offset += ShakeSimple(amplitude);
            }
            m_Transform.localRotation = Quaternion.Euler(OriginPosition + offset);
        }

        public Vector3 ShakeSimple(float intensity)
        {
            tempVector.x = Random.Range(-intensity, intensity) * 0.5f;
            tempVector.y = Random.Range(-intensity, intensity) * 0.5f;
            tempVector.z = Random.Range(-intensity, intensity) * 0.5f;
            return tempVector;
        }

        public Vector3 Shake(float amplitude, float frequency, int octaves, float persistence, float lacunarity, float burstFrequency, int burstContrast, float influence)
        {
            valX = 0;
            valY = 0;
            amplitude = amplitude * 10;
            iAmplitude = 1;
            iFrequency = frequency;
            maxAmplitude = 0;
            float time = Time.time;
            float burstCoord = time / (1 - burstFrequency);

            float burstMultiplier = Mathf.PerlinNoise(burstCoord, burstCoord);

            burstMultiplier = Mathf.Pow(burstMultiplier, burstContrast);
            for (int i = 0; i < octaves; i++)
            {
                float noiseFrequency = time / (1 - iFrequency) / 10;

                float perlinValueX = Mathf.PerlinNoise(noiseFrequency, 0.5f);
                float perlinValueY = Mathf.PerlinNoise(0.5f, noiseFrequency);

                perlinValueX = (perlinValueX + 0.0352f) * 2 - 1;
                perlinValueY = (perlinValueY + 0.0345f) * 2 - 1;

                valX += perlinValueX * iAmplitude;
                valY += perlinValueY * iAmplitude;

                maxAmplitude += iAmplitude;

                iAmplitude *= persistence;
                iFrequency *= lacunarity;
            }

            valX *= burstMultiplier;
            valY *= burstMultiplier;

            valX /= maxAmplitude;
            valY /= maxAmplitude;

            valX *= (amplitude * influence);
            valY *= (amplitude * influence);
            tempVector.Set(valX, valX, 0);

            return tempVector;
        }

        private void OnEvt_onLocalPlayerShake_OnShake(CameraShakeEvent e) => OnShake(e.Preset, e.Key, e.Influence);
    }
}
