using System.Linq;
using Resonance.Core;
using Resonance.Multiplayer.Fusion;
using UnityEditor;
using UnityEngine;

namespace Resonance.Editor
{
    public static partial class FusionMapMigration
    {
        private static void ConfigureRuleReferences(FusionSandboxArena arena, bool authoredMap)
        {
            var config = ProjectConfigRoot.Instance;
            var data = new SerializedObject(arena);
            SetAssetReference(data.FindProperty("resonanceRulesReference"), config.resonanceConfig);
            if (authoredMap)
            {
                SetAssetReference(data.FindProperty("gravityRulesReference"), config.gravityConfig);
                SetAssetReference(data.FindProperty("groundFireRulesReference"), config.groundFireConfig);
                SetAssetReference(data.FindProperty("robotRulesReference"), config.robotConfig);
                SetAssetReference(data.FindProperty("supplyRulesReference"), config.supplyConfig);
                SetAssetReference(data.FindProperty("meteoriteRulesReference"), config.meteoriteConfig);
                SetAssetReference(data.FindProperty("primaryWeaponReference"), config.WeaponTable.FirstOrDefault()?.Definition);
            }
            data.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetAssetReference(SerializedProperty reference, Object asset)
        {
            reference.FindPropertyRelative("m_AssetGUID").stringValue = asset == null ? "" :
                AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(asset));
        }
    }
}
