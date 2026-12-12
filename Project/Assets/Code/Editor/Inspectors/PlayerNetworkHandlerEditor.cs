using UnityEngine;
using UnityEditor;
using Photon.Pun;
using Resonance.Foundation;
using Resonance.Combat;
using Resonance.Multiplayer;
namespace Resonance.Editor
{

    [CustomEditor(typeof(PlayerNetworkHandler))]
    public partial class PlayerNetworkHandlerEditor : UnityEditor.Editor
    {

        PlayerNetworkHandler m_Target;
        private SerializedProperty m_SynchronizePositionProperty;
        private SerializedProperty m_SynchronizeRotationProperty;
        private SerializedProperty m_SynchronizeScaleProperty;

        private bool m_InterpolateHelpOpen;
        private bool m_ExtrapolateHelpOpen;
        private bool m_InterpolateRotationHelpOpen;
        private bool m_InterpolateScaleHelpOpen;

        private const int EDITOR_LINE_HEIGHT = 20;

        private const string INTERPOLATE_TOOLTIP =
            "可选择直接同步数值 即禁用插值，或将其平滑过渡到最新数据。";

        private const string INTERPOLATE_HELP =
            "可以使用插值把 GameObject 平滑移动到网络收到的新位置。"
            + "这有助于减轻因网络每秒仅更新 10 次而产生的移动卡顿。\n"
            + "副作用是 GameObject 总会略微滞后于真实位置，这可以通过外推来改善。";

        private const string EXTRAPOLATE_TOOLTIP = "外推用于预测 GameObject 的真实位置";

        private const string EXTRAPOLATE_HELP =
            "处理网络数值时，收到的所有数据都略微滞后，因为这些数据需要时间 "
            + "才能到达你这里。可以基于已收到的移动数据，用外推来预测玩家的真实位置。\n"
            +
            "为保证预测效果最优，需针对每个具体游戏仔细调校。有时状态很容易外推，因为 "
            +
            "GameObject 的行为高度可预测，例如载具。有时则很难，因为用户输入会直接作用于游戏，"
            + "你无法真正预测用户接下来的操作，例如格斗游戏。";

        private SerializedProperty gunListProp;

        public void OnEnable()
        {
            SetupSerializedProperties();
        }

        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            m_Target = (PlayerNetworkHandler)this.target;
            bool isProjectPrefab = EditorUtility.IsPersistent(m_Target.gameObject);
            bool allowSceneObjects = !EditorUtility.IsPersistent(m_Target);

            GUI.enabled = false;
            GUILayout.BeginVertical("box");
            m_Target.FPState = (PlayerFPState)EditorGUILayout.EnumPopup("第一人称状态", m_Target.FPState, EditorStyles.toolbarDropDown);
            GUILayout.EndVertical();
            GUI.enabled = true;
            if (m_Target.NetworkGuns == null)
            {
                m_Target.NetworkGuns = new System.Collections.Generic.List<NetworkFirearm>();
            }

            if (m_Target.NetworkGuns.Count == 0)
            {
                m_Target.NetworkGuns.Add(null);
            }

            DrawIsPlayingWarning();
            GUI.enabled = !Application.isPlaying;

            DrawSynchronizePositionHeader();
            DrawSynchronizePositionData();

            GUI.enabled = !Application.isPlaying;
            DrawSynchronizeRotationHeader();
            DrawSynchronizeRotationData();

            GUI.enabled = !Application.isPlaying;
            DrawSynchronizeScaleHeader();
            DrawSynchronizeScaleData();

            serializedObject.ApplyModifiedProperties();

            GUI.enabled = true;
            DrawNetworkGunsList();
            EditorGUILayout.BeginVertical("box");
            m_Target.HeadTarget = EditorGUILayout.ObjectField("头部目标", m_Target.HeadTarget, typeof(Transform), isProjectPrefab) as Transform;

            GUILayout.Space(10);
            if(GUILayout.Button("定位当前第一人称武器", EditorStyles.toolbarButton))
            {
                FirearmInventory gm = m_Target.transform.GetComponentInChildren<FirearmInventory>(true);
                if (Application.isPlaying)
                {
                    Selection.activeObject = gm.CurrentGun;
                    EditorGUIUtility.PingObject(gm.CurrentGun);
                }
                else
                {
                    Selection.activeObject = gm;
                    EditorGUIUtility.PingObject(gm);
                }
            }
            if (GUILayout.Button("定位当前第三人称武器", EditorStyles.toolbarButton))
            {

                if (Application.isPlaying)
                {
                    Selection.activeObject = m_Target.CurrentGun;
                    EditorGUIUtility.PingObject(m_Target.CurrentGun);
                }
                else
                {
                    var ng = m_Target.transform.GetComponentInChildren<NetworkFirearm>(true);
                    if (ng != null)
                    {
                        Selection.activeObject = ng.transform.parent;
                        EditorGUIUtility.PingObject(ng.transform.parent);
                    }
                }

            }
            EditorGUILayout.EndVertical();
        }

        int GetGunsCount()
        {
            int count = 0;

            for (int i = 0; i < m_Target.NetworkGuns.Count; ++i)
            {
                if (m_Target.NetworkGuns[i] != null)
                {
                    count++;
                }
            }

            return count;
        }

        void DrawNetworkGunsList()
        {
            GUILayout.Space(5);
            SerializedProperty listProperty = serializedObject.FindProperty("NetworkGuns");

            if (listProperty == null)
            {
                return;
            }

            float containerElementHeight = 22;
            float containerHeight = listProperty.arraySize * containerElementHeight;

            bool isOpen = ResonanceRealmEditorStyles.ContainerHeaderFoldout("网络武器 (" + GetGunsCount() + ")", gunListProp.isExpanded);
            gunListProp.isExpanded = isOpen;

            if (isOpen == false)
            {
                containerHeight = 0;
            }

            Rect containerRect = PhotonGUI.ContainerBody(containerHeight);
            if (isOpen == true)
            {
                for (int i = 0; i < listProperty.arraySize; ++i)
                {
                    Rect elementRect = new Rect(containerRect.xMin, containerRect.yMin + containerElementHeight * i, containerRect.width, containerElementHeight);
                    {
                        Rect texturePosition = new Rect(elementRect.xMin + 6, elementRect.yMin + elementRect.height / 2f - 1, 9, 5);

                        Rect propertyPosition = new Rect(elementRect.xMin + 20, elementRect.yMin + 3, elementRect.width - 45, 16);
                        EditorGUI.PropertyField(propertyPosition, listProperty.GetArrayElementAtIndex(i), new GUIContent());

                        Rect removeButtonRect = new Rect(elementRect.xMax - PhotonGUI.DefaultRemoveButtonStyle.fixedWidth,
                                                            elementRect.yMin + 2,
                                                            PhotonGUI.DefaultRemoveButtonStyle.fixedWidth,
                                                            PhotonGUI.DefaultRemoveButtonStyle.fixedHeight);

                        GUI.enabled = listProperty.arraySize > 1;
                        if (GUI.Button(removeButtonRect, new GUIContent(ResonanceRealmEditorUtils.texRemoveButton), PhotonGUI.DefaultRemoveButtonStyle))
                        {
                            listProperty.DeleteArrayElementAtIndex(i);
                        }
                        GUI.enabled = true;

                        if (i < listProperty.arraySize - 1)
                        {
                            texturePosition = new Rect(elementRect.xMin + 2, elementRect.yMax, elementRect.width - 4, 1);
                            PhotonGUI.DrawSplitter(texturePosition);
                        }
                    }
                }
            }

            if (PhotonGUI.AddButton())
            {
                listProperty.InsertArrayElementAtIndex(Mathf.Max(0, listProperty.arraySize - 1));
            }

            serializedObject.ApplyModifiedProperties();
        }
        private void DrawIsPlayingWarning()
        {
            if (Application.isPlaying == false)
            {
                return;
            }

            GUILayout.BeginVertical(GUI.skin.box);
            {
                GUILayout.Label("播放模式下禁用编辑，避免两个对象失去同步");
            }
            GUILayout.EndVertical();
        }
    }
}
