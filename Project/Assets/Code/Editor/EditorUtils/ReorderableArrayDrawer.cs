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

    [CustomEditor(typeof(Object), true, isFallback = true)]
    [CanEditMultipleObjects]
    public partial class ReorderableArrayInspector : UnityEditor.Editor
    {
        protected static string GetGrandParentPath(SerializedProperty property)
        {
            string parent = property.propertyPath;
            int firstDot = property.propertyPath.IndexOf('.');
            if (firstDot > 0)
            {
                parent = property.propertyPath.Substring(0, firstDot);
            }
            return parent;
        }

        protected static bool FORCE_INIT = false;
        [DidReloadScripts]
        private static void HandleScriptReload()
        {
            FORCE_INIT = true;

            EditorApplication.delayCall += () => { EditorApplication.delayCall += () => { FORCE_INIT = false; }; };
        }

        private static GUIStyle styleHighlight;
        protected class SortableListData
        {
            public string Parent { get; private set; }
            public Func<int, string> ElementHeaderCallback = null;

            private readonly Dictionary<string, ReorderableList> propIndex = new Dictionary<string, ReorderableList>();
            private readonly Dictionary<string, Action<SerializedProperty, Object[]>> propDropHandlers = new Dictionary<string, Action<SerializedProperty, Object[]>>();
            private readonly Dictionary<string, int> countIndex = new Dictionary<string, int>();

            public SortableListData(string parent)
            {
                Parent = parent;
            }

            public void AddProperty(SerializedProperty property)
            {
                if (GetGrandParentPath(property).Equals(Parent) == false)
                    return;

                ReorderableList propList = new ReorderableList(
                    property.serializedObject, property,
                    draggable: true, displayHeader: false,
                    displayAddButton: true, displayRemoveButton: true)
                {
                    headerHeight = 5
                };

                propList.drawElementCallback = delegate (Rect rect, int index, bool active, bool focused)
                {
                    SerializedProperty targetElement = property.GetArrayElementAtIndex(index);

                    bool isExpanded = targetElement.isExpanded;
                    rect.height = EditorGUI.GetPropertyHeight(targetElement, GUIContent.none, isExpanded);

                    if (targetElement.hasVisibleChildren)
                        rect.xMin += 10;

                    GUIContent propHeader = new GUIContent(targetElement.displayName);
                    if (ElementHeaderCallback != null)
                        propHeader.text = ElementHeaderCallback(index);
                    EditorGUI.PropertyField(rect, targetElement, propHeader, isExpanded);
                };

                propList.elementHeightCallback = index => ElementHeightCallback(property, index);

                propList.drawElementBackgroundCallback = (rect, index, active, focused) =>
                {
                    if (styleHighlight == null)
                        styleHighlight = GUI.skin.FindStyle("MeTransitionSelectHead");
                    if (focused == false)
                        return;
                    rect.height = ElementHeightCallback(property, index);
                    GUI.Box(rect, GUIContent.none, styleHighlight);
                };
                propIndex.Add(property.propertyPath, propList);
            }

            private float ElementHeightCallback(SerializedProperty property, int index)
            {
                SerializedProperty arrayElement = property.GetArrayElementAtIndex(index);
                float calculatedHeight = EditorGUI.GetPropertyHeight(arrayElement,
                                                                    GUIContent.none,
                                                                    arrayElement.isExpanded);
                calculatedHeight += 3;
                return calculatedHeight;
            }

            public bool DoLayoutProperty(SerializedProperty property)
            {
                if (propIndex.ContainsKey(property.propertyPath) == false)
                    return false;

                string headerText = string.Format("{0} [{1}]", property.displayName, property.arraySize);
                EditorGUILayout.PropertyField(property, new GUIContent(headerText), false);

                Rect dropRect = GUILayoutUtility.GetLastRect();

                if (property.isExpanded)
                {
                    int newArraySize = EditorGUILayout.IntField("Size", property.arraySize);
                    if (newArraySize != property.arraySize)
                        property.arraySize = newArraySize;
                    propIndex[property.propertyPath].DoLayoutList();
                }

                Event evt = Event.current;
                if (evt == null)
                    return true;

                if (evt.type == EventType.DragUpdated || evt.type == EventType.DragPerform)
                {
                    if (dropRect.Contains(evt.mousePosition) == false)
                        return true;

                    DragAndDrop.visualMode = DragAndDropVisualMode.Copy;
                    if (evt.type == EventType.DragPerform)
                    {
                        DragAndDrop.AcceptDrag();
                        Action<SerializedProperty, Object[]> handler = null;
                        if (propDropHandlers.TryGetValue(property.propertyPath, out handler))
                        {
                            if (handler != null)
                                handler(property, DragAndDrop.objectReferences);
                        }
                        else
                        {
                            foreach (Object dragged_object in DragAndDrop.objectReferences)
                            {
                                if (dragged_object.GetType() != property.GetType())
                                    continue;

                                int newIndex = property.arraySize;
                                property.arraySize++;

                                SerializedProperty target = property.GetArrayElementAtIndex(newIndex);
                                target.objectReferenceInstanceIDValue = dragged_object.GetInstanceID();
                            }
                        }
                        evt.Use();
                    }
                }
                return true;
            }

            public int GetElementCount(SerializedProperty property)
            {
                if (property.arraySize <= 0)
                    return 0;

                int count;
                if (countIndex.TryGetValue(property.propertyPath, out count))
                    return count;

                var element = property.GetArrayElementAtIndex(0);
                var countElement = element.Copy();
                int childCount = 0;
                if (countElement.NextVisible(true))
                {
                    int depth = countElement.Copy().depth;
                    do
                    {
                        if (countElement.depth != depth)
                            break;
                        childCount++;
                    } while (countElement.NextVisible(false));
                }

                countIndex.Add(property.propertyPath, childCount);
                return childCount;
            }

            public ReorderableList GetPropertyList(SerializedProperty property)
            {
                if (propIndex.ContainsKey(property.propertyPath))
                    return propIndex[property.propertyPath];
                return null;
            }

            public void SetDropHandler(SerializedProperty property, Action<SerializedProperty, Object[]> handler)
            {
                string path = property.propertyPath;
                if (propDropHandlers.ContainsKey(path))
                    propDropHandlers[path] = handler;
                else
                    propDropHandlers.Add(path, handler);
            }
        }
        public bool isSubEditor;
        private readonly List<SortableListData> listIndex = new List<SortableListData>();
        private readonly Dictionary<string, UnityEditor.Editor> editableIndex = new Dictionary<string, UnityEditor.Editor>();
        protected bool alwaysDrawInspector = false;
        protected bool isInitialized = false;
        protected bool hasSortableArrays = false;
        protected bool hasEditable = false;
        ~ReorderableArrayInspector()
        {
            listIndex.Clear();
            editableIndex.Clear();
            isInitialized = false;
        }
        private void OnEnable()
        {
            InitInspector();
        }
        protected virtual void InitInspector(bool force)
        {
            if (force)
                isInitialized = false;
            InitInspector();
        }
        protected virtual void InitInspector()
        {
            if (isInitialized && FORCE_INIT == false)
                return;
            FindTargetProperties();
        }
        protected void FindTargetProperties()
        {
            listIndex.Clear();
            editableIndex.Clear();
            Type typeScriptable = typeof(ScriptableObject);
            SerializedProperty iterProp = serializedObject.GetIterator();
            if (iterProp.NextVisible(true))
            {
                do
                {
                    if (iterProp.isArray && iterProp.propertyType != SerializedPropertyType.String)
                    {
                        bool canTurnToList = false;
                        if (canTurnToList)
                        {
                            hasSortableArrays = true;
                            CreateListData(serializedObject.FindProperty(iterProp.propertyPath));
                        }
                    }
                    if (iterProp.propertyType == SerializedPropertyType.ObjectReference)
                    {
                        Type propType = iterProp.GetTypeReflection();
                        if (propType == null)
                            continue;
                        bool isScriptable = propType.IsSubclassOf(typeScriptable);
                        if (isScriptable)
                        {
                            bool makeEditable = true;
                            if (makeEditable)
                            {
                                UnityEditor.Editor scriptableEditor = null;
                                if (iterProp.objectReferenceValue != null)
                                {
                                    CreateCachedEditorWithContext(iterProp.objectReferenceValue,
                                                                serializedObject.targetObject, null,
                                                                ref scriptableEditor);
                                    var reorderable = scriptableEditor as ReorderableArrayInspector;
                                    if (reorderable != null)
                                        reorderable.isSubEditor = true;
                                }
                                editableIndex.Add(iterProp.propertyPath, scriptableEditor);
                                hasEditable = true;
                            }
                        }
                    }
                } while (iterProp.NextVisible(true));
            }
            isInitialized = true;
            if (hasSortableArrays == false)
            {
                listIndex.Clear();
            }
        }
    }
}
