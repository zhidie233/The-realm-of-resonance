#if UNITY_EDITOR
using System.Collections;
using UnityEditor;
namespace Resonance.Foundation
{
    public static class EditorCoroutines
    {
        public static void StartBackgroundTask(IEnumerator task)
        {
            if (task == null) { return; }

            void Step()
            {
                if (!task.MoveNext()) { EditorApplication.update -= Step; }
            }

            EditorApplication.update += Step;
        }
    }
}
#endif
