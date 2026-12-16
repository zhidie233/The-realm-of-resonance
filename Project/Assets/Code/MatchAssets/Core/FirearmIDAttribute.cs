using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif
namespace Resonance.Core
{
    [System.AttributeUsage(System.AttributeTargets.Field)]
    public class FirearmIDAttribute : PropertyAttribute
    {
        public FirearmIDAttribute()
        {

        }
    }

    #if UNITY_EDITOR
    [CustomPropertyDrawer(typeof(FirearmIDAttribute))]
    public class InspectorButtonPropertyDrawer : PropertyDrawer
    {
        public override void OnGUI(Rect position, SerializedProperty prop, GUIContent label)
        {
            prop.intValue = EditorGUI.Popup(position, prop.displayName, prop.intValue, ProjectConfigRoot.Instance.WeaponStringList());
        }

        public override float GetPropertyHeight(SerializedProperty property, GUIContent label)
        {
            return EditorGUIUtility.singleLineHeight + 2;
        }
    }
    #endif
}
