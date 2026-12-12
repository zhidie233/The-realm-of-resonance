using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
namespace Resonance.Anomaly
{

    public class GravityFacility : MonoBehaviour
    {
        private static readonly HashSet<GravityFacility> active = new HashSet<GravityFacility>();
        public static int RegistrationVersion { get; private set; }

        public Vector3 StartLimitPosition = new Vector3(0, 500f, 0);
        public Vector3 FinalLimitPosition = new Vector3(0, 60f, 0);
        public Quaternion StartLimitRotation = Quaternion.identity;
        public Quaternion FinalLimitRotation = Quaternion.identity;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetRegistrations()
        {
            active.Clear();
            RegistrationVersion = 0;
        }

        private void OnEnable()
        {
            active.Add(this);
            RegistrationVersion++;
        }

        private void OnDisable()
        {
            active.Remove(this);
            RegistrationVersion++;
        }

        public static IEnumerable<GravityFacility> ActiveIn(Scene scene)
        {
            foreach (var facility in active)
                if (facility.gameObject.scene == scene) yield return facility;
        }

        public void UpdateTransformBasedOnResonance(float resonanceValue, float maxResonance)
        {
            float t = Mathf.Clamp01(resonanceValue / maxResonance);
            Vector3 newPosition = Vector3.Lerp(StartLimitPosition, FinalLimitPosition, t);
            Quaternion newRotation = Quaternion.Lerp(StartLimitRotation, FinalLimitRotation, t);
            bool positionChanged = Vector3.Distance(transform.position, newPosition) > 0.1f;
            bool rotationChanged = Quaternion.Angle(transform.rotation, newRotation) > 0.1f;
            if (positionChanged || rotationChanged)
            {
                transform.position = newPosition;
                transform.rotation = newRotation;
            }
        }

        public void MoveToStartTransform()
        {
            transform.position = StartLimitPosition;
            transform.rotation = StartLimitRotation;
        }

        public void MoveToFinalTransform()
        {
            transform.position = FinalLimitPosition;
            transform.rotation = FinalLimitRotation;
        }
    }
}
