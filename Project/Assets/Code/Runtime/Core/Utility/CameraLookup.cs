using UnityEngine;
namespace Resonance.Core
{

    public class CameraLookup : MonoBehaviour
    {
        void Start()
        {
            Canvas canvas = GetComponent<Canvas>();
            canvas.worldCamera = Camera.main;
        }
    }
}
