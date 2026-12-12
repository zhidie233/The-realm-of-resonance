using UnityEngine;

namespace Resonance.Anomaly
{
    public class Planet : MonoBehaviour
    {
        [SerializeField] private float rotationSpeed = 10f;

        private void Update()
        {
            transform.Rotate(rotationSpeed * Time.deltaTime, 0f, 0f);
        }
    }
}
