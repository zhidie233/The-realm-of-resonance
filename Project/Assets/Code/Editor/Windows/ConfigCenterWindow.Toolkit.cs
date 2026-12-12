using System;
using System.Linq;
using Resonance.Actors;
using Resonance.Core;
using Resonance.Multiplayer;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace Resonance.Editor
{
    public partial class ConfigCenterWindow
    {
        private const string ViewAsset = "Assets/Code/Editor/Windows/ConfigCenterWindow.uxml";
        private const string StyleAsset = "Assets/Code/Editor/Windows/ConfigCenterWindow.uss";

        private ScrollView panelList;
        private ScrollView contentPanel;
        private Label contentTitle;
        private ToolbarSearchField searchField;
        private ManagerPanel selectedManager;
        private string currentPage;
        private string managerFilter = "";
        private string weaponFilter = "";

        public void CreateGUI()
        {
            var root = rootVisualElement;
            root.Clear();
            var layout = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(ViewAsset);
            var theme = AssetDatabase.LoadAssetAtPath<StyleSheet>(StyleAsset);
            if (layout == null || theme == null)
            {
                root.Add(new HelpBox("配置中心界面资源缺失。", HelpBoxMessageType.Error));
                return;
            }

            layout.CloneTree(root);
            root.styleSheets.Add(theme);

            panelList = root.Q<ScrollView>("panel-list");
            contentPanel = root.Q<ScrollView>("content-panel");
            contentTitle = root.Q<Label>("content-title");
            searchField = root.Q<ToolbarSearchField>("panel-search");
            searchField.RegisterValueChangedCallback(change =>
            {
                if (currentPage == "weapons")
                {
                    weaponFilter = change.newValue;
                    ShowWeapons();
                }
                else if (currentPage == "managers")
                {
                    managerFilter = change.newValue;
                    DrawManagerList();
                }
            });

            root.Q<Button>("managers").clicked += () => SelectPage("managers", "管理器");
            root.Q<Button>("weapons").clicked += () => SelectPage("weapons", "武器");
            root.Q<Button>("equipment").clicked += () => SelectPage("equipment", "装备配置");
            root.Q<Button>("game-modes").clicked += () => SelectPage("game-modes", "游戏模式");
            root.Q<Button>("validate").clicked += ShowValidation;
            SelectPage("managers", "管理器");
        }

        private void SelectPage(string page, string heading)
        {
            currentPage = page;
            contentTitle.text = heading;
            searchField.SetValueWithoutNotify(page == "weapons" ? weaponFilter : managerFilter);
            searchField.style.display = page == "managers" || page == "weapons"
                ? DisplayStyle.Flex : DisplayStyle.None;
            panelList.Clear();
            ClearContent();

            switch (page)
            {
                case "managers": SelectManager(selectedManager ?? managerPanels.First()); break;
                case "weapons": ShowWeapons(); break;
                case "equipment": ShowEquipment(); break;
                case "game-modes": ShowGameModes(); break;
            }
        }

        private void DrawManagerList()
        {
            panelList.Clear();
            foreach (var panel in managerPanels.Where(item => Matches(item.Label, managerFilter)))
            {
                var button = new Button(() => SelectManager(panel)) { text = panel.Label };
                button.AddToClassList("config-center__panel-button");
                button.EnableInClassList("config-center__panel-button--active", panel == selectedManager);
                panelList.Add(button);
            }
        }

        private void SelectManager(ManagerPanel panel)
        {
            selectedManager = panel;
            contentTitle.text = panel.Label;
            DrawManagerList();
            ClearContent();
            if (panel.CustomDrawer != null)
            {
                contentPanel.Add(new IMGUIContainer(() => panel.CustomDrawer.Invoke(null, new object[] { this })));
                return;
            }

            var configuration = ProjectConfigRoot.Instance;
            if (configuration == null)
            {
                ShowMissing("项目主配置");
                return;
            }

            switch (panel.Page)
            {
                case "project":
                    MountInspector("项目配置", configuration, true);
                    MountInspector("对局规则", configuration.rules);
                    MountInspector("地图与游戏模式", configuration.arenas);
                    MountInspector("阵营与角色", configuration.factions);
                    MountInspector("对局预加载", configuration.matchContent);
                    break;
                case "input":
                    MountInspector("输入绑定", configuration.InputBindings, true);
                    var keyboardMapping = configuration.InputBindings?.DefaultMapped;
                    if (keyboardMapping != null) MountInspector(keyboardMapping.name, keyboardMapping);
                    break;
                case "resonance":
                    MountInspector("共振规则", configuration.resonanceConfig, true);
                    MountInspector("重力", configuration.gravityConfig);
                    MountInspector("地火", configuration.groundFireConfig);
                    MountInspector("陨石", configuration.meteoriteConfig);
                    MountInspector("机器人", configuration.robotConfig);
                    MountInspector("空投", configuration.supplyConfig);
                    break;
            }
        }

        private void ShowWeapons()
        {
            ClearContent();
            var catalog = ProjectConfigRoot.Instance?.weapons;
            if (catalog == null)
            {
                ShowMissing("武器目录");
                return;
            }

            var data = new SerializedObject(catalog);
            var entries = data.FindProperty("WeaponTable");
            for (int index = 0; index < entries.arraySize; index++)
            {
                var element = entries.GetArrayElementAtIndex(index);
                var name = element.FindPropertyRelative("Name")?.stringValue ?? "未命名";
                if (!Matches(name, weaponFilter) && !Matches(index.ToString(), weaponFilter)) continue;
                AddProperty(element, $"编号 {index}  {name}");
            }
            if (contentPanel.childCount == 0)
                contentPanel.Add(new HelpBox("没有匹配的武器。", HelpBoxMessageType.Info));
            contentPanel.Bind(data);
        }

        private void ShowEquipment()
        {
            var configuration = ProjectConfigRoot.Instance;
            if (configuration == null)
            {
                ShowMissing("项目主配置");
                return;
            }
            MountEquipment(configuration.Team1Name, configuration.Team1PlayerPrefab?.GetComponent<PlayerNetworkHandler>()?.PlayerReferences);
            MountEquipment(configuration.Team2Name, configuration.Team2PlayerPrefab?.GetComponent<PlayerNetworkHandler>()?.PlayerReferences);
        }

        private void MountEquipment(string team, PlayerRig actor)
        {
            var inventory = actor != null ? actor.gunManager : null;
            if (inventory == null)
            {
                ShowMissing($"{team}的角色装备");
                return;
            }

            var roster = new SerializedObject(inventory);
            var teamFoldout = new Foldout { text = team, value = true };
            foreach (var field in new[] { "m_VanguardClass", "m_PathfinderClass", "m_GuardianClass", "m_ArtificerClass" })
            {
                var preset = roster.FindProperty(field);
                var row = new Foldout { text = field.Substring(2, field.Length - 7) };
                var assetField = new PropertyField(preset, "职业配置");
                var inspector = new VisualElement();
                void BindPreset()
                {
                    inspector.Clear();
                    if (preset.objectReferenceValue != null) inspector.Add(new InspectorElement(preset.objectReferenceValue));
                }

                assetField.RegisterValueChangeCallback(_ => BindPreset());
                row.Add(assetField);
                row.Add(inspector);
                row.Bind(roster);
                BindPreset();
                teamFoldout.Add(row);
            }
            contentPanel.Add(teamFoldout);
        }

        private void ShowGameModes()
        {
            var rules = ProjectConfigRoot.Instance?.arenas;
            if (rules == null)
            {
                ShowMissing("地图与游戏模式");
                return;
            }

            var data = new SerializedObject(rules);
            AddProperty(data.FindProperty("gameModeTable"), "模式规则");
            AddProperty(data.FindProperty("SceneTable"), "地图与适用模式");
            contentPanel.Bind(data);
        }

        private void AddProperty(SerializedProperty property, string label) =>
            contentPanel.Add(new PropertyField(property, label));

        private static bool Matches(string label, string filter) =>
            string.IsNullOrEmpty(filter) || label.IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0;

        private void ClearContent()
        {
            contentPanel.Unbind();
            contentPanel.Clear();
            contentPanel.scrollOffset = Vector2.zero;
        }

        private void ShowMissing(string label) =>
            contentPanel.Add(new HelpBox($"{label}缺少资产引用。", HelpBoxMessageType.Error));

        private void MountInspector(string label, ScriptableObject target, bool expanded = false)
        {
            var foldout = new Foldout { text = label, value = expanded };
            foldout.AddToClassList("config-center__inspector");
            if (target != null)
                foldout.Add(new InspectorElement(target));
            else
                foldout.Add(new HelpBox("资产引用缺失。", HelpBoxMessageType.Error));
            contentPanel.Add(foldout);
        }

        private void ShowValidation()
        {
            SelectPage("validate", "资产校验");
            var issues = ConfigCenterValidation.Scan();
            var summary = new HelpBox(issues.Count == 0 ? "资产校验通过。" : $"发现 {issues.Count} 项问题。",
                issues.Count == 0 ? HelpBoxMessageType.Info : HelpBoxMessageType.Warning)
            { focusable = true, tabIndex = 0 };
            contentPanel.Add(summary);
            foreach (var issue in issues)
            {
                var path = issue.Path;
                var button = new Button(() =>
                {
                    Selection.activeObject = AssetDatabase.LoadMainAssetAtPath(path);
                    if (Selection.activeObject != null) EditorGUIUtility.PingObject(Selection.activeObject);
                }) { text = issue.Message, tooltip = path };
                button.AddToClassList("config-center__issue");
                contentPanel.Add(button);
            }
            summary.Focus();
        }
    }
}
