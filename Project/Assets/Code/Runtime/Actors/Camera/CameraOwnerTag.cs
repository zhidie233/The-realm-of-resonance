using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Resonance.Actors
{
    public class CameraOwnerTag : MonoBehaviour
    {
        private static readonly List<Camera> activeCameras = new List<Camera>();
        private Camera ownedCamera;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset() => activeCameras.Clear();

        private void OnEnable()
        {
            ownedCamera = GetComponent<Camera>();
            if (ownedCamera != null) activeCameras.Add(ownedCamera);
        }

        private void OnDisable() => activeCameras.Remove(ownedCamera);

        public static Camera CurrentCamera => Resolve(SceneManager.GetActiveScene());

        internal static Camera Resolve(Scene scene)
        {
            Camera selected = null;
            foreach (var camera in activeCameras)
            {
                if (camera == null || !camera.isActiveAndEnabled || camera.gameObject.scene != scene) continue;
                if (selected == null || camera.depth > selected.depth) selected = camera;
            }

            if (selected != null) return selected;
            var current = Camera.current;
            if (current != null && current.gameObject.scene == scene) return current;
            var main = Camera.main;
            return main != null && main.gameObject.scene == scene ? main : null;
        }
    }
}
