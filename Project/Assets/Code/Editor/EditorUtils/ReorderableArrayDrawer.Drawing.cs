using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Callbacks;
using UnityEditorInternal;
using UnityEngine;
using Object = UnityEngine.Object;
using Resonance.Foundation;
namespace Resonance.Editor
{

    public partial class ReorderableArrayInspector
    {
        private void CreateListData(SerializedProperty property)
        {
            string parent = GetGrandParentPath(property);
            SortableListData data = listIndex.Find(listData => listData.Parent.Equals(parent));
            if (data == null)
            {
                data = new SortableListData(parent);
                listIndex.Add(data);
            }
            data.AddProperty(property);
            object[] attr = property.GetAttributes<ReorderableAttribute>();
            if (attr != null && attr.Length == 1)
            {
                ReorderableAttribute arrayAttr = (ReorderableAttribute)attr[0];
                if (arrayAttr != null)
                {
                    HandleReorderableOptions(arrayAttr, property, data);
                }
            }
        }
        private void HandleReorderableOptions(ReorderableAttribute arrayAttr, SerializedProperty property, SortableListData data)
        {
            if (string.IsNullOrEmpty(arrayAttr.ElementHeader) == false)
            {
                data.ElementHeaderCallback = i => string.Format("{0} {1}", arrayAttr.ElementHeader, (arrayAttr.HeaderZeroIndex ? i : i + 1));
            }
            if (arrayAttr.ElementSingleLine)
            {
                var list = data.GetPropertyList(property);
                list.elementHeightCallback = index => EditorGUIUtility.singleLineHeight + 6;
                list.drawElementBackgroundCallback = (rect, index, active, focused) =>
                {
                    if (focused == false)
                        return;
                    if (styleHighlight == null)
                        styleHighlight = GUI.skin.FindStyle("MeTransitionSelectHead");
                    GUI.Box(rect, GUIContent.none, styleHighlight);
                };
                list.drawElementCallback = (rect, index, active, focused) =>
                {
                    var element = property.GetArrayElementAtIndex(index);
                    element.isExpanded = false;
                    int childCount = data.GetElementCount(property);
                    if (childCount < 1)
                        return;
                    rect.y += 3;
                    rect.height -= 6;
                    if (element.NextVisible(true))
                    {
                        float restoreWidth = EditorGUIUtility.labelWidth;
                        EditorGUIUtility.labelWidth /= childCount;
                        float padding = 5f;
                        float width = rect.width - padding * (childCount - 1);
                        width /= childCount;
                        Rect childRect = new Rect(rect) { width = width };
                        int depth = element.Copy().depth;
                        do
                        {
                            if (element.depth != depth)
                                break;
                            if (childCount <= 2)
                                EditorGUI.PropertyField(childRect, element, false);
                            else
                                EditorGUI.PropertyField(childRect, element, GUIContent.none, false);
                            childRect.x += width + padding;
                        } while (element.NextVisible(false));
                        EditorGUIUtility.labelWidth = restoreWidth;
                    }
                };
            }
        }
        protected ReorderableList GetSortableList(SerializedProperty property)
        {
            if (listIndex.Count == 0)
                return null;
            string parent = GetGrandParentPath(property);
            SortableListData data = listIndex.Find(listData => listData.Parent.Equals(parent));
            if (data == null)
                return null;
            return data.GetPropertyList(property);
        }
        protected bool SetDragDropHandler(SerializedProperty property, Action<SerializedProperty, Object[]> handler)
        {
            if (listIndex.Count == 0)
                return false;
            string parent = GetGrandParentPath(property);
            SortableListData data = listIndex.Find(listData => listData.Parent.Equals(parent));
            if (data == null)
                return false;
            data.SetDropHandler(property, handler);
            return true;
        }
        protected bool InspectorGUIStart(bool force = false)
        {
            if (hasSortableArrays && listIndex.Count == 0)
                InitInspector();
            if (hasEditable && editableIndex.Count == 0)
                InitInspector();
            bool cannotDrawOrderable = (hasSortableArrays == false || listIndex.Count == 0);
            bool cannotDrawEditable = (hasEditable == false || editableIndex.Count == 0);
            if (cannotDrawOrderable && cannotDrawEditable && force == false)
            {
                if (isSubEditor)
                    DrawPropertiesExcluding(serializedObject, "m_Script");
                else
                    base.OnInspectorGUI();
                return false;
            }
            serializedObject.Update();
            return true;
        }
        protected virtual void DrawInspector()
        {
            DrawPropertiesAll();
        }
        public override void OnInspectorGUI()
        {
            if (InspectorGUIStart(alwaysDrawInspector) == false)
                return;
            EditorGUI.BeginChangeCheck();
            DrawInspector();
            if (EditorGUI.EndChangeCheck())
            {
                serializedObject.ApplyModifiedProperties();
                InitInspector(true);
            }
        }
        protected enum IterControl
        {
            Draw,
            Continue,
            Break
        }
        protected void IterateDrawProperty(SerializedProperty property, Func<IterControl> filter = null)
        {
            if (property.NextVisible(true))
            {
                int depth = property.Copy().depth;
                do
                {
                    if (property.depth != depth)
                        break;
                    if (isSubEditor && property.name.Equals("m_Script"))
                        continue;
                    if (filter != null)
                    {
                        var filterResult = filter();
                        if (filterResult == IterControl.Break)
                            break;
                        if (filterResult == IterControl.Continue)
                            continue;
                    }
                    DrawPropertySortableArray(property);
                } while (property.NextVisible(false));
            }
        }
        protected void DrawPropertySortableArray(SerializedProperty property)
        {
            SortableListData listData = null;
            if (listIndex.Count > 0)
                listData = listIndex.Find(data => property.propertyPath.StartsWith(data.Parent));
            if (listData != null)
            {
                if (listData.DoLayoutProperty(property) == false)
                {
                    EditorGUILayout.PropertyField(property, false);
                    if (property.isExpanded)
                    {
                        EditorGUI.indentLevel++;
                        SerializedProperty targetProp = serializedObject.FindProperty(property.propertyPath);
                        IterateDrawProperty(targetProp);
                        EditorGUI.indentLevel--;
                    }
                }
            }
            else
            {
                SerializedProperty targetProp = serializedObject.FindProperty(property.propertyPath);
                bool isStartProp = targetProp.propertyPath.StartsWith("m_");
                using (new EditorGUI.DisabledScope(isStartProp))
                {
                    EditorGUILayout.PropertyField(targetProp, true);
                }
            }
        }
        public void DrawPropertiesAll()
        {
            SerializedProperty iterProp = serializedObject.GetIterator();
            IterateDrawProperty(iterProp);
        }
        public void DrawPropertiesExcept(params string[] propertyNames)
        {
            SerializedProperty iterProp = serializedObject.GetIterator();
            IterateDrawProperty(iterProp,
                filter: () =>
                {
                    if (propertyNames.Contains(iterProp.name))
                        return IterControl.Continue;
                    return IterControl.Draw;
                });
        }
        public void DrawPropertiesFrom(string propertyStart)
        {
            bool canDraw = false;
            SerializedProperty iterProp = serializedObject.GetIterator();
            IterateDrawProperty(iterProp,
                filter: () =>
                {
                    if (iterProp.name.Equals(propertyStart))
                        canDraw = true;
                    if (canDraw)
                        return IterControl.Draw;
                    return IterControl.Continue;
                });
        }
        public void DrawPropertiesUpTo(string propertyStop)
        {
            SerializedProperty iterProp = serializedObject.GetIterator();
            IterateDrawProperty(iterProp,
                filter: () =>
                {
                    if (iterProp.name.Equals(propertyStop))
                        return IterControl.Break;
                    return IterControl.Draw;
                });
        }
        public void DrawPropertiesFromUpTo(string propertyStart, string propertyStop)
        {
            bool canDraw = false;
            SerializedProperty iterProp = serializedObject.GetIterator();
            IterateDrawProperty(iterProp,
                filter: () =>
                {
                    if (iterProp.name.Equals(propertyStop))
                        return IterControl.Break;
                    if (iterProp.name.Equals(propertyStart))
                        canDraw = true;
                    if (canDraw == false)
                        return IterControl.Continue;
                    return IterControl.Draw;
                });
        }
    }
}
