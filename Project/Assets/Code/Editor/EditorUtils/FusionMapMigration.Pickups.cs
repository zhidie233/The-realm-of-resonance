using System;
using System.Linq;
using Resonance.Core;
using Resonance.Multiplayer;
using Resonance.Multiplayer.Fusion;
using Resonance.World;
using UnityEditor;
using UnityEngine;

namespace Resonance.Editor
{
    public static partial class FusionMapMigration
    {
        private static void ConfigureNativePickups(FusionSandboxArena arena, GameObject[] roots)
        {
            var items = roots.SelectMany(root => root.GetComponentsInChildren<NetworkedItem>(true))
                .Where(item => item is MedicalKit || item is AmmoBox).Where(item => item.gameObject.activeInHierarchy).ToArray();
            if (items.Length == 0) return;
            using var arenaData = new SerializedObject(arena);
            var pickups = arenaData.FindProperty("scenePickups");
            if (pickups.arraySize > 0) return;
            if (items.Length > 64) throw new InvalidOperationException("Expected at most 64 authored pickups.");
            pickups.arraySize = items.Length;
            var spawner = roots.SelectMany(root => root.GetComponentsInChildren<PickupSpawner>(true)).FirstOrDefault();
            for (int i = 0; i < items.Length; i++)
            {
                var source = items[i];
                var clone = UnityEngine.Object.Instantiate(source.gameObject, arena.transform);
                clone.name = source.name;
                clone.transform.SetPositionAndRotation(source.transform.position, source.transform.rotation);
                clone.transform.localScale = source.transform.lossyScale;
                var legacy = clone.GetComponent<NetworkedItem>();
                UnityEngine.Object.DestroyImmediate(legacy);
                var trigger = clone.GetComponents<Collider>().FirstOrDefault(c => c.isTrigger) ?? clone.GetComponent<Collider>();
                var pickup = pickups.GetArrayElementAtIndex(i);
                pickup.FindPropertyRelative("trigger").objectReferenceValue = trigger;
                pickup.FindPropertyRelative("weaponId").intValue = -1;
                bool respawns = false;
                if (source is MedicalKit medical)
                {
                    pickup.FindPropertyRelative("health").intValue = medical.health;
                    respawns = medical.autoRespawn;
                }
                if (source is AmmoBox ammo)
                {
                    pickup.FindPropertyRelative("bullets").intValue = ammo.Bullets;
                    pickup.FindPropertyRelative("projectiles").intValue = ammo.Projectiles;
                    pickup.FindPropertyRelative("weaponId").intValue = ammo.isGlobal ? -1 : ammo.ForGun;
                    respawns = ammo.autoRespawn;
                }
                pickup.FindPropertyRelative("respawnAfter").floatValue = respawns ? spawner?.respawnItemsAfter ?? 12f : 0f;
                source.gameObject.SetActive(false);
            }
            arenaData.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
