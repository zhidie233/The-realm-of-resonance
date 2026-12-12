using UnityEngine;

namespace Resonance.Foundation
{
    public static class GameCursor
    {
        public static bool Blocked { get; set; }
        public static bool IsLocked => IsMobile || !Cursor.visible || Cursor.lockState == CursorLockMode.Locked;

        public static bool IsMobile
        {
            get
            {
#if (UNITY_ANDROID || UNITY_IOS || UNITY_IPHONE) && !UNITY_EDITOR
                return true;
#else
                return false;
#endif
            }
        }

        public static void SetLocked(bool locked)
        {
            if (Blocked) return;
            Cursor.visible = !locked;
            Cursor.lockState = locked && !IsMobile ? CursorLockMode.Locked : CursorLockMode.None;
        }
    }
}
