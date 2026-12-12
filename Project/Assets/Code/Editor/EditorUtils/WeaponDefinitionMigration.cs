using System.Collections.Generic;
using System.Linq;
using Resonance.Combat;
using Resonance.Core;
using UnityEditor;
using UnityEngine;

namespace Resonance.Editor
{
    public static class WeaponDefinitionMigration
    {
        private const string DefinitionFolder = "Assets/Config/WeaponBehaviors";

        [MenuItem("项目工具/迁移武器行为定义")]
        public static void Apply()
        {
            var root = ProjectConfigRoot.Instance;
            if (root == null || root.weapons == null)
            {
                Debug.LogError("找不到武器目录配置。");
                return;
            }

            if (!AssetDatabase.IsValidFolder(DefinitionFolder))
                AssetDatabase.CreateFolder("Assets/Config", "WeaponBehaviors");
            Undo.RecordObject(root.weapons, "迁移武器行为定义");
            var actor = root.factions.Team1PlayerPrefab.editorAsset as GameObject;
            var legacyWeapons = actor != null ? actor.GetComponentsInChildren<FirearmController>(true)
                : System.Array.Empty<FirearmController>();
            var assigned = new HashSet<WeaponDefinition>();
            int migrated = 0;
            for (int index = 0; index < root.weapons.WeaponTable.Count; index++)
            {
                var weapon = root.weapons.WeaponTable[index];
                if (weapon == null) continue;

                var definition = weapon.Definition;
                if (definition == null)
                    definition = AssetDatabase.LoadAssetAtPath<WeaponDefinition>($"{DefinitionFolder}/{weapon.Type}.asset");

                if (definition == null || assigned.Contains(definition))
                {
                    var path = $"{DefinitionFolder}/Weapon-{index}.asset";
                    definition = AssetDatabase.LoadAssetAtPath<WeaponDefinition>(path);
                    if (definition == null)
                    {
                        definition = ScriptableObject.CreateInstance<WeaponDefinition>();
                        var (trigger, ballistics) = WeaponDefinition.LegacyBehavior(weapon.Type);
                        var initial = new SerializedObject(definition);
                        initial.FindProperty("trigger").intValue = (int)trigger;
                        initial.FindProperty("ballistics").intValue = (int)ballistics;
                        initial.ApplyModifiedPropertiesWithoutUndo();
                        AssetDatabase.CreateAsset(definition, path);
                    }
                }

                var legacy = legacyWeapons.FirstOrDefault(item => item.WeaponID == index);
                int capacity = legacy != null ? Mathf.Max(1, legacy.BulletsPerMagazine) : 30;
                var data = new SerializedObject(definition);
                data.FindProperty("damage").intValue = Mathf.Max(1, weapon.Damage);
                data.FindProperty("range").intValue = Mathf.Max(1, weapon.Range);
                data.FindProperty("fireInterval").floatValue = Mathf.Max(0.01f, weapon.FireRate);
                data.FindProperty("reloadSeconds").floatValue = Mathf.Max(0.01f, weapon.ReloadTime);
                data.FindProperty("magazineCapacity").intValue = capacity;
                data.FindProperty("reserveAmmunition").intValue = capacity * 3;
                data.FindProperty("pellets").intValue = legacy != null ? Mathf.Max(1, legacy.pelletsPerShot) : 10;
                data.FindProperty("fireAudio").objectReferenceValue = legacy?.FireSound;
                data.FindProperty("presentationId").intValue = index;
                var bodyAnimation = data.FindProperty("bodyAnimationId");
                if (bodyAnimation.intValue == -1)
                    bodyAnimation.intValue = (int)weapon.Type;
                data.FindProperty("recoil").floatValue = legacy != null ? Mathf.Max(0, legacy.RecoilAmount) : 0;
                float projectileSpeed = legacy?.BulletSettings?.Speed ?? 0;
                data.FindProperty("projectileSpeed").floatValue = projectileSpeed > 0 ? projectileSpeed : 20f;
                var visual = data.FindProperty("projectileVisual").FindPropertyRelative("m_AssetGUID");
                if (weapon.WorldPrefabReference != null &&
                    (string.IsNullOrEmpty(visual.stringValue) || visual.stringValue == weapon.WorldPrefabReference.AssetGUID))
                {
                    var pickupPath = AssetDatabase.GUIDToAssetPath(weapon.WorldPrefabReference.AssetGUID);
                    var fileName = System.IO.Path.GetFileName(pickupPath);
                    visual.stringValue = AssetDatabase.AssetPathToGUID($"Assets/Prefabs/Weapons/Fusion/{fileName}");
                }
                data.ApplyModifiedPropertiesWithoutUndo();
                weapon.Definition = definition;
                assigned.Add(definition);
                migrated++;
            }

            EditorUtility.SetDirty(root.weapons);
            AssetDatabase.SaveAssets();
            Debug.Log($"已迁移 {migrated} 个武器目录条目。");
        }
    }
}
