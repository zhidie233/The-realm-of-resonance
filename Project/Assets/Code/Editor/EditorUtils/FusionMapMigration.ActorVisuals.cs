using Resonance.Multiplayer.Fusion;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace Resonance.Editor
{
    public static partial class FusionMapMigration
    {
        internal static readonly string[] ActorVisualPaths =
        {
            "Assets/Prefabs/Network/Actors/Presentation/Team A Body.prefab",
            "Assets/Prefabs/Network/Actors/Presentation/Team B Body.prefab",
            "Assets/Prefabs/Network/Actors/Presentation/Neutral Robot Body.prefab",
        };

        internal static readonly string[] FirstPersonVisualPaths =
        {
            "Assets/Prefabs/Network/Actors/Presentation/Team A Weapon Camera.prefab",
            "Assets/Prefabs/Network/Actors/Presentation/Team B Weapon Camera.prefab",
        };

        private static void ConfigureActorVisuals(FusionSandboxArena arena)
        {
            using var data = new SerializedObject(arena);
            SetVisualReferences(data.FindProperty("actorVisuals"), ActorVisualPaths);
            SetVisualReferences(data.FindProperty("firstPersonVisuals"), FirstPersonVisualPaths);

            var camera = (Camera)data.FindProperty("arenaCamera").objectReferenceValue;
            var weaponCamera = AssetDatabase.LoadAssetAtPath<GameObject>(FirstPersonVisualPaths[0]).GetComponent<Camera>();
            camera.cullingMask &= ~weaponCamera.cullingMask;
            if (!camera.TryGetComponent<UniversalAdditionalCameraData>(out _))
                camera.gameObject.AddComponent<UniversalAdditionalCameraData>();

            data.FindProperty("playerAnimator").objectReferenceValue =
                AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(
                    "Assets/Art/Animations/Player/Controllers/Player Animations [Override].overrideController");
            data.FindProperty("botAnimator").objectReferenceValue =
                AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(
                    "Assets/Art/Animations/Player/Controllers/AI Animations [Override].overrideController");
            data.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetVisualReferences(SerializedProperty property, string[] paths)
        {
            property.arraySize = paths.Length;
            for (int index = 0; index < paths.Length; index++)
            {
                var reference = property.GetArrayElementAtIndex(index);
                reference.FindPropertyRelative("m_AssetGUID").stringValue = AssetDatabase.AssetPathToGUID(paths[index]);
            }
        }
    }
}
