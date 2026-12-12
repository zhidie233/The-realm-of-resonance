using DG.Tweening;
using UnityEngine;
using Resonance.Core;
namespace Resonance.World
{

    public class AudioManager : MonoBehaviour
    {
        [Header("Audio Handler")]
        public AudioClipPool audioController;

        [Header("Scene Settings")]
        public float maxWeaponDistance = 75;
        public float maxExplosionDistance = 100;
        public float maxFootstepDistance = 30;
        public AudioRolloffMode audioRolloffMode = AudioRolloffMode.Logarithmic;

        [Header("Background")]
        [SerializeField] private AudioClip BackgroundClip;
        public float MaxBackgroundVolume = 0.3f;
        public AudioSource backgroundSource;
        private Tween backgroundFade;

        private void Start()
        {
            audioController.Initialized(this);
        }

        private void OnEnable()
        {
            MaxBackgroundVolume = RuntimeServices.MusicVolume;
        }

        public void PlayClip(string clipName)
        {
            audioController.PlayClip(clipName);
        }

        public void PlayBackground()
        {
            if (BackgroundClip == null) return;
            if (backgroundSource == null) { backgroundSource = gameObject.AddComponent<AudioSource>(); }

            backgroundSource.clip = BackgroundClip;
            backgroundSource.volume = 0;
            backgroundSource.playOnAwake = false;
            backgroundSource.loop = true;
            backgroundSource.Play();
            FadeBackgroundTo(MaxBackgroundVolume, 0.01f);
        }

        public void StopBackground()
        {
            if (backgroundSource == null) return;

            FadeBackgroundTo(0, 0.5f).OnComplete(backgroundSource.Stop);
        }

        public void ForceStopAllFades()
        {
            backgroundFade?.Kill();
        }

        private Tween FadeBackgroundTo(float volume, float speed)
        {
            ForceStopAllFades();
            var source = backgroundSource;
            var duration = Mathf.Abs(source.volume - volume) / speed;
            backgroundFade = DOTween.To(() => source.volume, value => source.volume = value, volume, duration)
                .SetEase(Ease.Linear);
            return backgroundFade;
        }

        private void OnDisable() => ForceStopAllFades();

        public float BackgroundVolume
        {
            set
            {
                if (backgroundSource != null) { backgroundSource.volume = value; }
            }
        }


        private static AudioManager _instance;
        public static AudioManager Instance
        {
            get
            {
                if (_instance == null)
                {
                    _instance = FindObjectOfType<AudioManager>();
                }
                return _instance;
            }
        }
    }
}
