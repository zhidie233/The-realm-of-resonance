using System;
using Fusion;
using UnityEngine;

namespace Resonance.Multiplayer.Fusion
{
    public sealed partial class FusionSandboxActor
    {
        [Serializable]
        private struct HitboxSet
        {
            public Hitbox[] bones;
        }

        [SerializeField] private Hitbox bodyCapsule;
        [SerializeField] private CapsuleCollider contactCapsule;
        [SerializeField] private HitboxSet[] boneHitboxes;
        private FusionBodyHitboxes.Region[] hitRegions;
        private Hitbox[] activeBoneHitboxes;
        internal Collider ProjectileContact => contactCapsule;

        private void InitializeBodyHitboxes()
        {
            GetComponent<HitboxRoot>().InitHitboxes();
            foreach (var set in boneHitboxes)
                foreach (var hitbox in set.bones)
                    hitbox.HitboxActive = false;
        }

        private void BindBodyHitboxes(GameObject body)
        {
            if (activeBoneHitboxes != null)
                foreach (var hitbox in activeBoneHitboxes) hitbox.HitboxActive = false;

            hitRegions = body.GetComponent<FusionBodyHitboxes>().Regions;
            if (HasStateAuthority) Arena.BindMeleeBones(this, hitRegions);
            activeBoneHitboxes = boneHitboxes[ActorBodyIndex].bones;
            foreach (var hitbox in activeBoneHitboxes) hitbox.HitboxActive = true;
            UpdateBodyHitboxes();
        }

        private void UpdateBodyHitboxes()
        {
            if (activeBoneHitboxes == null) return;
            for (int index = 0; index < activeBoneHitboxes.Length; index++)
            {
                var collider = hitRegions[index].collider;
                var bone = collider.transform;
                var rotation = bone.rotation;
                Vector3 center = collider switch
                {
                    SphereCollider sphere => sphere.center,
                    BoxCollider box => box.center,
                    CapsuleCollider capsule => capsule.center,
                    _ => throw new ArgumentException(nameof(collider))
                };
                if (collider is CapsuleCollider capsuleCollider)
                {
                    rotation *= capsuleCollider.direction switch
                    {
                        0 => Quaternion.AngleAxis(90, Vector3.back),
                        2 => Quaternion.AngleAxis(90, Vector3.right),
                        _ => Quaternion.identity
                    };
                }
                activeBoneHitboxes[index].transform.SetPositionAndRotation(bone.TransformPoint(center), rotation);
            }
        }

        internal bool TryGetHitRegion(Hitbox hitbox, bool firedByBot, out float multiplier, out bool headshot)
        {
            multiplier = 1;
            headshot = false;
            if (activeBoneHitboxes == null || (firedByBot && !IsBot))
                return hitbox == bodyCapsule;

            int index = Array.IndexOf(activeBoneHitboxes, hitbox);
            if (index < 0) return false;
            var region = hitRegions[index];
            multiplier = region.multiplier;
            headshot = region.bone == HumanBodyBones.Head;
            return true;
        }

        internal int ImpactBone(Hitbox hitbox) =>
            hitbox == bodyCapsule ? -1 : Array.IndexOf(activeBoneHitboxes, hitbox);

        internal (Transform Pose, Transform Parent) ImpactAnchor(int bone) => bone < 0
            ? (bodyCapsule.transform, transform)
            : (activeBoneHitboxes[bone].transform, hitRegions[bone].collider.transform);
    }
}
