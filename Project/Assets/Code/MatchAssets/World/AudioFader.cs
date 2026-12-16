using DG.Tweening;
using UnityEngine;
namespace Resonance.World
{

    public class AudioFader : MonoBehaviour
    {
        [Range(0, 1)] public float TargetVolume = 1;
        [Range(0, 5)] public float Delay = 0;
        [Header("Fade In")]
        public bool FadeInOnStart = true;
        public float FadeDuration = 1;
        public AnimationCurve FadeInCurve = new AnimationCurve(new Keyframe(0, 0), new Keyframe(1, 1));

        private AudioSource ASource;
        private Sequence fadeIn;

        void OnEnable()
        {
            ASource = GetComponent<AudioSource>();
            if (FadeInOnStart)
            {
                ASource.volume = 0;
                fadeIn = DOTween.Sequence().AppendInterval(Delay)
                    .AppendCallback(ASource.Play)
                    .Append(DOTween.To(() => ASource.volume, value => ASource.volume = value, TargetVolume, FadeDuration)
                        .SetEase(FadeInCurve));
            }
        }

        private void OnDisable() => fadeIn?.Kill();
    }
}
