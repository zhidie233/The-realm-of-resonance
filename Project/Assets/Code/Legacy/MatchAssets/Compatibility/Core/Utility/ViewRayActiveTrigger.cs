using UnityEngine;
namespace Resonance.Core
{
    public class ViewRayActiveTrigger : MonoBehaviour
    {

        private void OnTriggerEnter(Collider other)
        {
            if (!other.isLocalPlayerCollider()) return;

            SetDetectionActive(true);
        }

        private void OnTriggerExit(Collider other)
        {
            if (!other.isLocalPlayerCollider()) return;

            SetDetectionActive(false);
        }

        private void SetDetectionActive(bool active)
        {
            if (RuntimeServices.LocalPlayerReferences == null) return;

            RuntimeServices.LocalPlayerReferences.cameraRay.IsCurrentlyDetecting = active;
        }
    }
}
