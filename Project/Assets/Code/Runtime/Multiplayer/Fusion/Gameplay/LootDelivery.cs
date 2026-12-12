using System;
using DG.Tweening;
using Resonance.Foundation;
using UnityEngine;

namespace Resonance.World
{
    public class LootDelivery : MonoBehaviour
    {
        public const float ExpandSeconds = 2f;
        public const float SettleSeconds = 1.5f;

        public Transform PackageHolder;
        public Transform CircleTransform;
        public GameObject DeliveryEffect;
        public TextMesh TimeText;
        public AnimationCurve DropCurve;
        public AnimationCurve LineExpandCurve;
        public AudioClip DropSound;

        private Sequence delivery;
        private LineRenderer line;
        private Animator circleAnimator;

        public void Dispatch(Vector3 dropPosition, float duration)
        {
            transform.position = dropPosition - Vector3.up * 0.1f;
            Vector3 initialPosition = transform.position + Vector3.up * 500f;
            PackageHolder.position = initialPosition;
            CircleTransform.localScale = Vector3.zero;
            circleAnimator = CircleTransform.GetComponent<Animator>();
            line = GetComponent<LineRenderer>();
            line.SetPosition(1, Vector3.zero);
            TimeText.gameObject.SetActive(false);

            delivery = DOTween.Sequence().SetAutoKill(false).Pause();
            delivery.Append(DOVirtual.Float(0, 1, ExpandSeconds, progress =>
            {
                CircleTransform.localScale = Vector3.one * (3f * progress);
                line.SetPosition(1, Vector3.up * (500f * progress));
            }).SetEase(LineExpandCurve));
            delivery.Append(DOVirtual.Float(0, 1, duration, progress =>
                PackageHolder.position = Vector3.Lerp(initialPosition, transform.position, progress)).SetEase(DropCurve));
            delivery.AppendInterval(SettleSeconds);
            delivery.SetEase(Ease.Linear).OnUpdate(() => ShowTime(delivery.Elapsed(), duration));
        }

        public void Seek(float elapsed) => delivery.Goto(elapsed);

        public void Play(Action onComplete) => delivery.OnComplete(() => onComplete()).Play();

        private void ShowTime(float elapsed, float duration)
        {
            bool falling = elapsed >= ExpandSeconds;
            circleAnimator.enabled = falling;
            TimeText.gameObject.SetActive(falling);
            if (falling)
                TimeText.text = StringHelpers.GetTimeFormat(0, Mathf.Max(0, duration + ExpandSeconds - elapsed));
        }

        public void Land()
        {
            Instantiate(DeliveryEffect, transform.position, Quaternion.identity, transform.parent);
            AudioSource.PlayClipAtPoint(DropSound, transform.position, 1f);
        }

        private void OnDestroy() => delivery?.Kill();
    }
}
