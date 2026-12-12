using UnityEngine;
using UnityEditor;
using Photon.Pun;
using Resonance.Foundation;
using Resonance.Combat;
using Resonance.Multiplayer;
namespace Resonance.Editor
{

    public partial class PlayerNetworkHandlerEditor
    {
        private void SetupSerializedProperties()
        {
            this.m_SynchronizePositionProperty = serializedObject.FindProperty("m_PositionModel.SynchronizeEnabled");
            this.m_SynchronizeRotationProperty = serializedObject.FindProperty("m_RotationModel.SynchronizeEnabled");
            this.m_SynchronizeScaleProperty = serializedObject.FindProperty("m_ScaleModel.SynchronizeEnabled");
            this.gunListProp = serializedObject.FindProperty("NetworkGuns");
        }

        private void DrawSynchronizePositionHeader()
        {
            DrawHeader("同步位置", this.m_SynchronizePositionProperty);
        }

        private void DrawSynchronizePositionData()
        {
            if (this.m_SynchronizePositionProperty == null || this.m_SynchronizePositionProperty.boolValue == false)
            {
                return;
            }

            SerializedProperty interpolatePositionProperty = serializedObject.FindProperty("m_PositionModel.InterpolateOption");
            PhotonTransformViewPositionModel.InterpolateOptions interpolateOption = (PhotonTransformViewPositionModel.InterpolateOptions)interpolatePositionProperty.enumValueIndex;

            SerializedProperty extrapolatePositionProperty = serializedObject.FindProperty("m_PositionModel.ExtrapolateOption");
            PhotonTransformViewPositionModel.ExtrapolateOptions extrapolateOption = (PhotonTransformViewPositionModel.ExtrapolateOptions)extrapolatePositionProperty.enumValueIndex;

            float containerHeight = 155;

            switch (interpolateOption)
            {
                case PhotonTransformViewPositionModel.InterpolateOptions.FixedSpeed:
                case PhotonTransformViewPositionModel.InterpolateOptions.Lerp:
                    containerHeight += EDITOR_LINE_HEIGHT;
                    break;
            }

            if (extrapolateOption != PhotonTransformViewPositionModel.ExtrapolateOptions.Disabled)
            {
                containerHeight += EDITOR_LINE_HEIGHT;
            }

            switch (extrapolateOption)
            {
                case PhotonTransformViewPositionModel.ExtrapolateOptions.FixedSpeed:
                    containerHeight += EDITOR_LINE_HEIGHT;
                    break;
            }

            if (this.m_InterpolateHelpOpen == true)
            {
                containerHeight += GetInterpolateHelpBoxHeight();
            }

            if (this.m_ExtrapolateHelpOpen == true)
            {
                containerHeight += GetExtrapolateHelpBoxHeight();
            }

            containerHeight -= EDITOR_LINE_HEIGHT * 2;

            Rect rect = PhotonGUI.ContainerBody(containerHeight);

            Rect propertyRect = new Rect(rect.xMin + 5, rect.yMin + 2, rect.width - 10, EditorGUIUtility.singleLineHeight);

            DrawTeleport(ref propertyRect);
            DrawSplitter(ref propertyRect);

            DrawSynchronizePositionDataInterpolation(ref propertyRect, interpolatePositionProperty, interpolateOption);
            DrawSplitter(ref propertyRect);

            DrawSynchronizePositionDataExtrapolation(ref propertyRect, extrapolatePositionProperty, extrapolateOption);
            DrawSplitter(ref propertyRect);

            DrawSynchronizePositionDataGizmos(ref propertyRect);
        }

        private float GetInterpolateHelpBoxHeight()
        {
            return PhotonGUI.RichLabel.CalcHeight(new GUIContent(INTERPOLATE_HELP), Screen.width - 54) + 35;
        }

        private float GetExtrapolateHelpBoxHeight()
        {
            return PhotonGUI.RichLabel.CalcHeight(new GUIContent(EXTRAPOLATE_HELP), Screen.width - 54) + 35;
        }

        private void DrawSplitter(ref Rect propertyRect)
        {
            Rect splitterRect = new Rect(propertyRect.xMin - 3, propertyRect.yMin, propertyRect.width + 6, 1);
            PhotonGUI.DrawSplitter(splitterRect);

            propertyRect.y += 5;
        }

        private void DrawSynchronizePositionDataGizmos(ref Rect propertyRect)
        {
            GUI.enabled = true;

        }

        private void DrawHelpBox(ref Rect propertyRect, bool isOpen, float height, string helpText)
        {
            if (isOpen == true)
            {
                Rect helpRect = new Rect(propertyRect.xMin, propertyRect.yMin, propertyRect.width, height - 5);
                GUI.BeginGroup(helpRect, GUI.skin.box);
                GUI.Label(new Rect(5, 5, propertyRect.width - 10, height - 10), helpText, PhotonGUI.RichLabel);
                GUI.EndGroup();

                propertyRect.y += height;
            }
        }

        private void DrawPropertyWithHelpIcon(ref Rect propertyRect, ref bool isHelpOpen, SerializedProperty property, string tooltip)
        {
            Rect propertyFieldRect = new Rect(propertyRect.xMin, propertyRect.yMin, propertyRect.width - 20, propertyRect.height);
            string propertyName = ObjectNames.NicifyVariableName(property.name);
            EditorGUI.PropertyField(propertyFieldRect, property, new GUIContent(propertyName, tooltip));

            Rect helpIconRect = new Rect(propertyFieldRect.xMax + 5, propertyFieldRect.yMin, 20, propertyFieldRect.height);
            isHelpOpen = GUI.Toggle(helpIconRect, isHelpOpen, PhotonGUI.HelpIcon, GUIStyle.none);

            propertyRect.y += EDITOR_LINE_HEIGHT;
        }

        private void DrawSynchronizePositionDataExtrapolation(ref Rect propertyRect, SerializedProperty extrapolatePositionProperty, PhotonTransformViewPositionModel.ExtrapolateOptions extrapolateOption)
        {
            DrawPropertyWithHelpIcon(ref propertyRect, ref this.m_ExtrapolateHelpOpen, extrapolatePositionProperty, EXTRAPOLATE_TOOLTIP);
            DrawHelpBox(ref propertyRect, this.m_ExtrapolateHelpOpen, GetExtrapolateHelpBoxHeight(), EXTRAPOLATE_HELP);

            if (extrapolateOption != PhotonTransformViewPositionModel.ExtrapolateOptions.Disabled)
            {
                EditorGUI.PropertyField(propertyRect, serializedObject.FindProperty("m_PositionModel.ExtrapolateIncludingRoundTripTime"));
                propertyRect.y += EDITOR_LINE_HEIGHT;
            }

            switch (extrapolateOption)
            {
                case PhotonTransformViewPositionModel.ExtrapolateOptions.FixedSpeed:
                    EditorGUI.PropertyField(propertyRect, serializedObject.FindProperty("m_PositionModel.ExtrapolateSpeed"));
                    propertyRect.y += EDITOR_LINE_HEIGHT;
                    break;
            }
        }

        private void DrawTeleport(ref Rect propertyRect)
        {
            EditorGUI.PropertyField(propertyRect, serializedObject.FindProperty("m_PositionModel.TeleportEnabled"),
                new GUIContent("允许长距离传送"));
            propertyRect.y += EDITOR_LINE_HEIGHT;

            EditorGUI.PropertyField(propertyRect, serializedObject.FindProperty("m_PositionModel.TeleportIfDistanceGreaterThan"),
                new GUIContent("距离超过该值时传送"));
            propertyRect.y += EDITOR_LINE_HEIGHT;
        }

        private void DrawSynchronizePositionDataInterpolation(ref Rect propertyRect, SerializedProperty interpolatePositionProperty,
            PhotonTransformViewPositionModel.InterpolateOptions interpolateOption)
        {
            DrawPropertyWithHelpIcon(ref propertyRect, ref this.m_InterpolateHelpOpen, interpolatePositionProperty, INTERPOLATE_TOOLTIP);
            DrawHelpBox(ref propertyRect, this.m_InterpolateHelpOpen, GetInterpolateHelpBoxHeight(), INTERPOLATE_HELP);

            switch (interpolateOption)
            {
                case PhotonTransformViewPositionModel.InterpolateOptions.FixedSpeed:
                    EditorGUI.PropertyField(propertyRect, serializedObject.FindProperty("m_PositionModel.InterpolateMoveTowardsSpeed"),
                        new GUIContent("MoveTowards 速度"));
                    propertyRect.y += EDITOR_LINE_HEIGHT;
                    break;

                case PhotonTransformViewPositionModel.InterpolateOptions.Lerp:
                    EditorGUI.PropertyField(propertyRect, serializedObject.FindProperty("m_PositionModel.InterpolateLerpSpeed"), new GUIContent("Lerp 速度"));
                    propertyRect.y += EDITOR_LINE_HEIGHT;
                    break;

            }
        }

        private void DrawSynchronizeRotationHeader()
        {
            DrawHeader("同步旋转", this.m_SynchronizeRotationProperty);
        }

        private void DrawSynchronizeRotationData()
        {
            if (this.m_SynchronizeRotationProperty == null || this.m_SynchronizeRotationProperty.boolValue == false)
            {
                return;
            }

            SerializedProperty interpolateRotationProperty = serializedObject.FindProperty("m_RotationModel.InterpolateOption");
            PhotonTransformViewRotationModel.InterpolateOptions interpolateOption =
                (PhotonTransformViewRotationModel.InterpolateOptions)interpolateRotationProperty.enumValueIndex;

            float containerHeight = 20;

            switch (interpolateOption)
            {
                case PhotonTransformViewRotationModel.InterpolateOptions.RotateTowards:
                case PhotonTransformViewRotationModel.InterpolateOptions.Lerp:
                    containerHeight += EDITOR_LINE_HEIGHT;
                    break;
            }

            if (this.m_InterpolateRotationHelpOpen == true)
            {
                containerHeight += GetInterpolateHelpBoxHeight();
            }

            Rect rect = PhotonGUI.ContainerBody(containerHeight);
            Rect propertyRect = new Rect(rect.xMin + 5, rect.yMin + 2, rect.width - 10, EditorGUIUtility.singleLineHeight);

            DrawPropertyWithHelpIcon(ref propertyRect, ref this.m_InterpolateRotationHelpOpen, interpolateRotationProperty, INTERPOLATE_TOOLTIP);
            DrawHelpBox(ref propertyRect, this.m_InterpolateRotationHelpOpen, GetInterpolateHelpBoxHeight(), INTERPOLATE_HELP);

            switch (interpolateOption)
            {
                case PhotonTransformViewRotationModel.InterpolateOptions.RotateTowards:
                    EditorGUI.PropertyField(propertyRect, serializedObject.FindProperty("m_RotationModel.InterpolateRotateTowardsSpeed"),
                        new GUIContent("RotateTowards 速度"));
                    break;
                case PhotonTransformViewRotationModel.InterpolateOptions.Lerp:
                    EditorGUI.PropertyField(propertyRect, serializedObject.FindProperty("m_RotationModel.InterpolateLerpSpeed"), new GUIContent("Lerp 速度"));
                    break;
            }
        }

        private void DrawSynchronizeScaleHeader()
        {
            DrawHeader("同步缩放", this.m_SynchronizeScaleProperty);
        }

        private void DrawSynchronizeScaleData()
        {
            if (this.m_SynchronizeScaleProperty == null || this.m_SynchronizeScaleProperty.boolValue == false)
            {
                return;
            }

            SerializedProperty interpolateScaleProperty = serializedObject.FindProperty("m_ScaleModel.InterpolateOption");
            PhotonTransformViewScaleModel.InterpolateOptions interpolateOption = (PhotonTransformViewScaleModel.InterpolateOptions)interpolateScaleProperty.enumValueIndex;

            float containerHeight = EDITOR_LINE_HEIGHT;

            switch (interpolateOption)
            {
                case PhotonTransformViewScaleModel.InterpolateOptions.MoveTowards:
                case PhotonTransformViewScaleModel.InterpolateOptions.Lerp:
                    containerHeight += EDITOR_LINE_HEIGHT;
                    break;
            }

            if (this.m_InterpolateScaleHelpOpen == true)
            {
                containerHeight += GetInterpolateHelpBoxHeight();
            }

            Rect rect = PhotonGUI.ContainerBody(containerHeight);
            Rect propertyRect = new Rect(rect.xMin + 5, rect.yMin + 2, rect.width - 10, EditorGUIUtility.singleLineHeight);

            DrawPropertyWithHelpIcon(ref propertyRect, ref this.m_InterpolateScaleHelpOpen, interpolateScaleProperty, INTERPOLATE_TOOLTIP);
            DrawHelpBox(ref propertyRect, this.m_InterpolateScaleHelpOpen, GetInterpolateHelpBoxHeight(), INTERPOLATE_HELP);

            switch (interpolateOption)
            {
                case PhotonTransformViewScaleModel.InterpolateOptions.MoveTowards:
                    EditorGUI.PropertyField(propertyRect, serializedObject.FindProperty("m_ScaleModel.InterpolateMoveTowardsSpeed"),
                        new GUIContent("MoveTowards 速度"));
                    break;
                case PhotonTransformViewScaleModel.InterpolateOptions.Lerp:
                    EditorGUI.PropertyField(propertyRect, serializedObject.FindProperty("m_ScaleModel.InterpolateLerpSpeed"), new GUIContent("Lerp 速度"));
                    break;
            }
        }

        private void DrawHeader(string label, SerializedProperty property)
        {
            if (property == null)
            {
                return;
            }

            bool newValue = PhotonGUI.ContainerHeaderToggle(label, property.boolValue);

            if (newValue != property.boolValue)
            {
                Undo.RecordObject(this.m_Target, "Change " + label);
                property.boolValue = newValue;
                EditorUtility.SetDirty(this.m_Target);
            }
        }
    }
}
