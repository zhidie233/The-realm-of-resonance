using UnityEngine;
using Resonance.Actors;
using Resonance.Foundation;

namespace Resonance.UI
{
    public class ClampIcon : MonoBehaviour
    {
        public bool isStatic = true;
        public bool isPooled = false;
        public Texture2D Icon;
        public Vector3 Offset;
        public float size = 50;
        public float timeToLive = 10;
        public Color m_Color = Color.white;

        private const float ClampBorder = 12f;

        private void OnEnable()
        {
            if (isPooled) Invoke(nameof(Disable), timeToLive);
        }

        private void OnGUI()
        {
            if (isStatic && !GameCursor.IsLocked) return;
            var camera = CameraOwnerTag.Resolve(gameObject.scene);
            if (camera == null) return;

            var viewport = camera.WorldToViewportPoint(transform.position + Offset);
            if (viewport.z <= 0f) return;

            float x = Mathf.Clamp(viewport.x * Screen.width, ClampBorder, Screen.width - ClampBorder);
            float y = Mathf.Clamp(Screen.height * (1f - viewport.y), ClampBorder, Screen.height - ClampBorder);
            var previousColor = GUI.color;
            GUI.color = m_Color;
            GUI.DrawTexture(new Rect(x - size * 0.5f, y - size * 0.5f, size, size), Icon);
            GUI.color = previousColor;
        }

        private void Disable() => gameObject.SetActive(false);
    }
}
