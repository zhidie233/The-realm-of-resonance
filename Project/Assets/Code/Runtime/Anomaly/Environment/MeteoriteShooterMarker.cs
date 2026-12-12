using UnityEngine;
using Resonance.Actors;

namespace Resonance.Anomaly
{
    public class MeteoriteShooterMarker : MonoBehaviour
    {
        private Transform target;
        private float displayTime;
        private float timer;
        public void Initialize(Transform actor, float time)
        {
            target = actor;
            displayTime = time;
            timer = 0f;

            if (target != null)
            {
                transform.SetParent(target);
                transform.localPosition = Vector3.up * 3f;
            }
        }

        private void Update()
        {
            if (target == null)
            {
                Destroy(gameObject);
                return;
            }

            timer += Time.deltaTime;
            if (timer >= displayTime)
            {
                Destroy(gameObject);
                return;
            }

            Camera cam = CameraOwnerTag.Resolve(gameObject.scene);
            if (cam != null)
            {
                transform.LookAt(cam.transform);
                transform.Rotate(0f, 180f, 0f);
            }
        }

    }
}
