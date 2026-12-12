using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEngine;

namespace Resonance.Editor
{
    public partial class ConfigCenterWindow : EditorWindow
    {
        private readonly List<ManagerPanel> managerPanels = new List<ManagerPanel>
        {
            new ManagerPanel("游戏数据", "project"),
            new ManagerPanel("输入管理器", "input"),
            new ManagerPanel("共振参数", "resonance"),
        };

        private void OnEnable()
        {
            titleContent = new GUIContent("配置中心", GetUnityIcon("AudioMixerController Icon"));
            minSize = new Vector2(720, 500);

            foreach (var type in TypeCache.GetTypesWithAttribute<ConfigCenterTab>())
            {
                if (type.IsAbstract || !typeof(ConfigCenterTabData).IsAssignableFrom(type)) continue;
                var attribute = type.GetCustomAttribute<ConfigCenterTab>();
                if (managerPanels.Exists(panel => panel.Label == attribute.name)) continue;
                var tab = (ConfigCenterTabData)Activator.CreateInstance(type);
                var draw = tab.GetData().BodyDrawFunc;
                if (draw != null) managerPanels.Add(new ManagerPanel(attribute.name, null, draw));
            }
        }

        [MenuItem("项目工具/配置中心")]
        private static void Open() => GetWindow<ConfigCenterWindow>("配置中心");

        public void DrawTitleText(string title) => EditorGUILayout.LabelField(title, EditorStyles.boldLabel);
        public void DrawText(string text, params GUILayoutOption[] options) => EditorGUILayout.LabelField(text, options);

        public void DrawEditorOf(ScriptableObject asset)
        {
            if (asset == null) return;
            var serialized = new SerializedObject(asset);
            serialized.Update();
            var property = serialized.GetIterator();
            bool children = true;
            while (property.NextVisible(children))
            {
                children = false;
                if (property.propertyPath != "m_Script") EditorGUILayout.PropertyField(property, true);
            }
            serialized.ApplyModifiedProperties();
        }

        public static Texture2D GetUnityIcon(string iconName) => EditorGUIUtility.IconContent(iconName)?.image as Texture2D;

        public static Color GetHexColor(string hex)
        {
            return ColorUtility.TryParseHtmlString(hex, out var color) ? color : Color.white;
        }

        private sealed class ManagerPanel
        {
            internal readonly string Label;
            internal readonly string Page;
            internal readonly MethodInfo CustomDrawer;

            internal ManagerPanel(string label, string page, MethodInfo customDrawer = null)
            {
                Label = label;
                Page = page;
                CustomDrawer = customDrawer;
            }
        }
    }

    public abstract class ConfigCenterTabData
    {
        public struct Data
        {
            public string Title;
            public string BodyFuncName;
            public MethodInfo BodyDrawFunc;
        }

        public abstract Data GetData();

        public virtual MethodInfo GetMethodInfoOf(string staticMethodName) =>
            GetType().GetMethod(staticMethodName, BindingFlags.NonPublic | BindingFlags.Public |
                BindingFlags.Static | BindingFlags.FlattenHierarchy);
    }

    [AttributeUsage(AttributeTargets.Class)]
    public class ConfigCenterTab : Attribute
    {
        public string name;

        public ConfigCenterTab(string name) => this.name = name;
    }
}
