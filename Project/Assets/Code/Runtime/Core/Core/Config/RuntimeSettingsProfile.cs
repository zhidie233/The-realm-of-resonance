using System.Collections.Generic;
using UnityEngine;
using System.Globalization;
#if UNITY_EDITOR
using UnityEditor;
#endif
using Resonance.Foundation;
using Resonance.Core;
namespace Resonance.UI
{
    [CreateAssetMenu(fileName = "Settings Profile", menuName = "项目/Settings/Profile")]
    public class RuntimeSettingsProfile : ScriptableObject
    {
        public enum ResolutionApplication
        {
            NoApply,
            ApplyCurrent,
            ApplyUserSelected
        }

        [Reorderable]
        public List<SettingValue> settingValues = new List<SettingValue>();
        public int[] RefreshRates = new int[] { 30, 60, 120, 144, 200, 260, 0 };
        public object GetSettingOf(string settingName)
        {
            int index = settingValues.FindIndex(x => x.Name.ToLower() == settingName.ToLower());
            if (index == -1) { Debug.LogWarning($"当前配置档案中没有定义设置项 {settingName}。"); return null; }

            return settingValues[index].GetValue();
        }
        public void SetSettingOf(string settingName, object value, bool autoSave = false)
        {
            int index = settingValues.FindIndex(x => x.Name.ToLower() == settingName.ToLower());
            if (index == -1) { Debug.LogWarning($"当前配置档案中没有定义设置项 {settingName}。"); return; }

            settingValues[index].SetSettingValue(value, autoSave);
        }
        public bool HasSettingDefinedFor(string settingName)
        {
            return settingValues.Exists(x => x.Name.ToLower() == settingName.ToLower());
        }
        public void SaveSettings()
        {
            foreach (var item in settingValues)
            {
                item.SaveValue();
            }
        }
        public void ApplySettings(ResolutionApplication resolutionApplication, bool fireCallback = true)
        {
            QualitySettings.SetQualityLevel((int)GetSettingOf("质量"), true);
            QualitySettings.anisotropicFiltering = (AnisotropicFiltering)(int)GetSettingOf("各向异性");
            int antiA = (int)GetSettingOf("抗锯齿");
            QualitySettings.antiAliasing = antiA;
            ApplyAudioSettings();

            bool antialiasing = antiA == 0 ? false : true;
            EventBus.Publish(new PostEffectChangedEvent((bool)GetSettingOf("CrAberration"), antialiasing, (bool)GetSettingOf("Bloom"),
                (bool)GetSettingOf("SSAO"), (bool)GetSettingOf("动态模糊")));
    #if !UNITY_WEBGL
            if (!GameCursor.IsMobile)
            {
                ApplyResolutionSettings(resolutionApplication);
            }
    #endif

            if (fireCallback)
                EventBus.Publish(new GameSettingsChangedEvent());
        }

        internal void ApplyAudioSettings()
        {
            AudioListener.pause = !(bool)GetSettingOf("音频");
            AudioListener.volume = (float)GetSettingOf("音量");
        }

        public void ApplyResolutionSettings(ResolutionApplication resolutionApplication)
        {
            if (resolutionApplication == ResolutionApplication.NoApply) return;

            if (resolutionApplication == ResolutionApplication.ApplyCurrent) DisplayResolutions.Refresh(this);

            int displayModeID = (int)GetSettingOf("Display Mode");
            if (displayModeID != -1)
            {
                var currentResolution = Screen.currentResolution;
                if (resolutionApplication == ResolutionApplication.ApplyUserSelected)
                {
                    currentResolution = DisplayResolutions.Current.GetRelativeResolution();
                }
                else if (resolutionApplication == ResolutionApplication.ApplyCurrent)
                {
                    if (DisplayResolutions.Current != null)
                    {
                        currentResolution = DisplayResolutions.Current.GetResolution();
                    }
                }

                Screen.SetResolution(currentResolution.width, currentResolution.height, (FullScreenMode)displayModeID);
            }
        }

        [ContextMenu("Delete Saved")]
        public void DeleteSavedSettings()
        {
            foreach (var item in settingValues)
            {
                item.DeleteSavedValue();
            }
        }

        [System.Serializable]
        public class SettingValue
        {
            public string Name;
            public ValueType valueType = ValueType.Integer;
            public string Value;

            private bool hasBeenModified = false;

            public object GetValue()
            {
                string v = PlayerPrefs.GetString(SettingKey, Value);
                switch (valueType)
                {
                    case ValueType.Bool:
                        return v == "1" ? true : false;
                    case ValueType.Float:
                        float f = 0f;
                        v = v.Replace(",", ".");
                        if (float.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out f))
                        {
                            return f;
                        }
                        else
                        {
                            Debug.LogWarning($"无法解析设置项“{Name}”的值：{v}");
                            return f;
                        }
                    case ValueType.Integer:
                        int iv = 0;
                        if (int.TryParse(v, out iv))
                        {
                            return iv;
                        }
                        else
                        {
                            Debug.LogWarning($"无法解析设置项“{Name}”的值：{v}");
                            return iv;
                        }
                    case ValueType.String:
                    default:
                        return v;
                }
            }

            public void SetSettingValue(object value, bool autoSave = false)
            {
                string v = "";
                if (value is bool) { v = (bool)value == true ? "1" : "0"; }
                else { v = value.ToString(); }
                Value = v;

                hasBeenModified = true;

                if (autoSave)
                {
                    SaveValue();
                }
            }

            public void SaveValue()
            {
                if (!hasBeenModified) return;

                PlayerPrefs.SetString(SettingKey, Value);
                hasBeenModified = false;
            }

            public void DeleteSavedValue() => PlayerPrefs.DeleteKey(SettingKey);

            public string SettingKey => $"{Application.productName}.msetting.{Name}";

            [System.Serializable]
            public enum ValueType
            {
                Float = 0,
                String = 1,
                Bool = 2,
                Integer = 3,
            }
        }

    #if UNITY_EDITOR
        [CustomPropertyDrawer(typeof(SettingValue))]
        public class SettingValueDrawer : PropertyDrawer
        {
            public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
            {
                EditorGUI.BeginProperty(position, label, property);
                Rect r = position;
                r.height = EditorGUIUtility.singleLineHeight;
                property.isExpanded = EditorGUI.Foldout(r, property.isExpanded, label);
                r.y += EditorGUIUtility.singleLineHeight + 2;

                if (property.isExpanded)
                {
                    EditorGUI.PropertyField(r, property.FindPropertyRelative("Name"), new GUIContent("Name"));
                    r.y += EditorGUIUtility.singleLineHeight + 2;
                    EditorGUI.PropertyField(r, property.FindPropertyRelative("valueType"), new GUIContent("Value Type"));
                    r.y += EditorGUIUtility.singleLineHeight + 2;
                    var value = property.FindPropertyRelative("Value");
                    if (property.FindPropertyRelative("valueType").intValue == 2)
                    {
                        bool bv = value.stringValue == "1" ? true : false;
                        bv = EditorGUI.ToggleLeft(r, "Value", bv, EditorStyles.toolbar);
                        value.stringValue = bv == true ? "1" : "0";
                    }
                    else
                        EditorGUI.PropertyField(r, value, new GUIContent("Value"));
                }

                EditorGUI.EndProperty();
            }

            public override float GetPropertyHeight(SerializedProperty property, GUIContent label)
            {
                if (property.isExpanded)
                {
                    return EditorGUI.GetPropertyHeight(property);
                }
                else return EditorGUIUtility.singleLineHeight;
            }
        }
    #endif
    }
}
