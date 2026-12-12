#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;
namespace Resonance.Foundation
{
    public static class ResonanceRealmEditorUtils
    {
        static Texture2D m_RemoveButton;
        static Texture2D m_GrabHandle;
        public static Texture2D texRemoveButton
        {
            get
            {
                if (m_RemoveButton == null) { m_RemoveButton = EditorGUIUtility.FindTexture("Toolbar Minus"); }
                return m_RemoveButton;
            }
        }
        public static Texture2D texGrabHandle
        {
            get
            {
                if (m_GrabHandle == null) { m_GrabHandle = EditorGUIUtility.FindTexture("Toolbar Plus"); }
                return m_GrabHandle;
            }
        }

        public static void DrawTexture(Rect rect, Texture texture)
        {
            if (texture != null) { GUI.DrawTexture(rect, texture); }
        }
    }
}
#endif
