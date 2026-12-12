using UnityEngine;
using DG.Tweening;
namespace Resonance.Core
{

    public class ItemBobbing : MonoBehaviour
    {

        public float amount = 1.0f;
        public float speed = 4.0f;

        private Vector3 originPosition, targetPosition;
        private Tween bob;

        private void Awake()
        {
            originPosition = transform.localPosition;
            targetPosition = originPosition + new Vector3(0, amount, 0);
        }

        void OnEnable()
        {
            transform.localPosition = originPosition;
            bob = DOTween.To(() => transform.localPosition, value => transform.localPosition = value, targetPosition, speed)
                .SetLoops(-1, LoopType.Yoyo).SetEase(Ease.Linear);
        }

        private void OnDisable() => bob?.Kill();
    }
}
