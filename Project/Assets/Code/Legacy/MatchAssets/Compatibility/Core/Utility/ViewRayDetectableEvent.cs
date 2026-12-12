using UnityEngine;
namespace Resonance.Core
{
    public class ViewRayDetectableEvent : MonoBehaviour, IRayDetectable
    {
        public UnityEngine.Events.UnityEvent onDetected;
        public UnityEngine.Events.UnityEvent onUndetected;

        public void OnRayDetectedByPlayer()
        {
            onDetected?.Invoke();
        }

        public void OnUnDetectedByPlayer()
        {
            onUndetected?.Invoke();
        }
    }
}
