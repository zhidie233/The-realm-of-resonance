using UnityEngine;
using UnityEngine.InputSystem;

namespace Resonance.Core
{
    internal sealed class GamePointer : MonoBehaviour
    {
        private Texture2D image;
        private Texture2D transparentCursor;

        internal void SetImage(Texture2D texture)
        {
            if (image == texture) return;
            Destroy(transparentCursor);
            image = texture;
            transparentCursor = Instantiate(texture);
            transparentCursor.SetPixels32(new Color32[texture.width * texture.height]);
            transparentCursor.Apply();
            Cursor.SetCursor(transparentCursor, Vector2.zero, CursorMode.Auto);
        }

        private void OnGUI()
        {
            if (Event.current.type != EventType.Repaint || image == null || !Cursor.visible ||
                Cursor.lockState == CursorLockMode.Locked || !Application.isFocused || Mouse.current == null) return;

            Vector2 position = Mouse.current.position.ReadValue();
            if (position.x < 0 || position.x >= Screen.width || position.y < 0 || position.y >= Screen.height) return;

            GUI.depth = int.MinValue;
            GUI.DrawTexture(new Rect(position.x, Screen.height - position.y, image.width, image.height), image);
        }

        private void OnDestroy()
        {
            if (transparentCursor == null) return;
            Cursor.SetCursor(null, Vector2.zero, CursorMode.Auto);
            Destroy(transparentCursor);
        }
    }
}
