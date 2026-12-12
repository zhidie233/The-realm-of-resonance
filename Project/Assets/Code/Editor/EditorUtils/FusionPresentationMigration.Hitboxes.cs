using System;
using System.Linq;
using Fusion;
using Resonance.Actors;
using Resonance.Core;
using Resonance.Multiplayer.Fusion;
using UnityEditor;
using UnityEngine;

namespace Resonance.Editor
{
    public static partial class FusionPresentationMigration
    {
        public static void BindBodyHitboxes(GameObject source, GameObject target)
        {
            var bones = source.GetComponentsInChildren<HitBox>(true)
                .OrderBy(hitbox => hitbox.hitBoxInfo.Bone).ToArray();
            var animator = bones[0].GetComponentInParent<Animator>(true);
            var model = GetOrAdd<FusionBodyHitboxes>(target);
            using var data = new SerializedObject(model);
            var regions = data.FindProperty("regions");
            regions.arraySize = bones.Length;
            for (int index = 0; index < bones.Length; index++)
            {
                var original = bones[index].hitBoxInfo;
                var bone = FindInPrefab(original.collider.transform, animator.transform, target.transform);
                var region = regions.GetArrayElementAtIndex(index);
                region.FindPropertyRelative("bone").intValue = (int)original.Bone;
                region.FindPropertyRelative("multiplier").floatValue = original.DamageMultiplier;
                region.FindPropertyRelative("collider").objectReferenceValue = bone.GetComponent(original.collider.GetType());
            }
            data.ApplyModifiedPropertiesWithoutUndo();
        }

        public static void BindActorHitboxes(GameObject actorPrefab)
        {
            var hitboxRoot = actorPrefab.GetComponent<HitboxRoot>();
            var bodyCapsule = actorPrefab.GetComponent<Hitbox>();
            var hitboxes = new System.Collections.Generic.List<Hitbox> { bodyCapsule };
            using var data = new SerializedObject(actorPrefab.GetComponent<FusionSandboxActor>());
            SetReference(data, "bodyCapsule", bodyCapsule);
            var player = (GameObject)ProjectConfigRoot.Instance.factions.Team1PlayerPrefab.editorAsset;
            var controller = player.GetComponent<CharacterController>();
            var contactCapsule = GetOrAdd<CapsuleCollider>(actorPrefab);
            contactCapsule.radius = controller.radius;
            contactCapsule.height = controller.height;
            contactCapsule.isTrigger = true;
            EditorUtility.SetDirty(contactCapsule);
            SetReference(data, "contactCapsule", contactCapsule);
            var models = data.FindProperty("boneHitboxes");
            models.arraySize = FusionMapMigration.ActorVisualPaths.Length;
            for (int modelIndex = 0; modelIndex < models.arraySize; modelIndex++)
            {
                var model = AssetDatabase.LoadAssetAtPath<GameObject>(FusionMapMigration.ActorVisualPaths[modelIndex]);
                var regions = model.GetComponent<FusionBodyHitboxes>().Regions;
                var entries = models.GetArrayElementAtIndex(modelIndex).FindPropertyRelative("bones");
                entries.arraySize = regions.Length;
                for (int index = 0; index < regions.Length; index++)
                {
                    var region = regions[index];
                    var entry = entries.GetArrayElementAtIndex(index);
                    var hitbox = (Hitbox)entry.objectReferenceValue;
                    if (hitbox == null)
                    {
                        var node = new GameObject($"{model.name} {region.bone}") { layer = actorPrefab.layer };
                        node.transform.SetParent(actorPrefab.transform, false);
                        hitbox = node.AddComponent<Hitbox>();
                        entry.objectReferenceValue = hitbox;
                    }
                    SetHitboxGeometry(hitbox, region.collider);
                    hitbox.Root = hitboxRoot;
                    hitboxes.Add(hitbox);
                    EditorUtility.SetDirty(hitbox);
                }
            }
            hitboxRoot.Hitboxes = hitboxes.ToArray();
            EditorUtility.SetDirty(hitboxRoot);
            data.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetHitboxGeometry(Hitbox hitbox, Collider source)
        {
            var scale = source.transform.lossyScale;
            scale = new Vector3(Mathf.Abs(scale.x), Mathf.Abs(scale.y), Mathf.Abs(scale.z));
            switch (source)
            {
                case BoxCollider box:
                    hitbox.Type = HitboxTypes.Box;
                    hitbox.BoxExtents = Vector3.Scale(box.size, scale) * 0.5f;
                    break;
                case SphereCollider sphere:
                    hitbox.Type = HitboxTypes.Sphere;
                    hitbox.SphereRadius = sphere.radius * Mathf.Max(scale.x, Mathf.Max(scale.y, scale.z));
                    break;
                case CapsuleCollider capsule:
                    hitbox.Type = HitboxTypes.Capsule;
                    float cross = Mathf.Max(scale[(capsule.direction + 1) % 3], scale[(capsule.direction + 2) % 3]);
                    hitbox.CapsuleRadius = capsule.radius * cross;
                    hitbox.CapsuleExtents = Mathf.Max(0, capsule.height * scale[capsule.direction] * 0.5f - hitbox.CapsuleRadius);
                    break;
                default:
                    throw new ArgumentException(nameof(source));
            }
        }
    }
}
