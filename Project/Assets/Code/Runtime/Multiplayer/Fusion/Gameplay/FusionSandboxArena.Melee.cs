using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Resonance.Multiplayer.Fusion
{
    public sealed partial class FusionSandboxArena
    {
        private const float MeleeRadius = 0.2f;

        private sealed class MeleeBody
        {
            public GameObject Root;
            public FusionBodyHitboxes.Region[] Regions;
            public Collider[] Colliders;
        }

        private Scene meleeScene;
        private readonly Dictionary<FusionSandboxActor, MeleeBody> meleeBodies = new();
        private readonly Dictionary<Collider, (FusionSandboxActor Actor, FusionBodyHitboxes.Region Region)> meleeBones = new();
        private RaycastHit[] meleeHits = new RaycastHit[32];

        private void CreateMeleeScene()
        {
            meleeScene = SceneManager.CreateScene("Melee " + Runner.GetInstanceID(),
                new CreateSceneParameters(LocalPhysicsMode.Physics3D));
        }

        internal void BindMeleeBones(FusionSandboxActor actor, FusionBodyHitboxes.Region[] regions)
        {
            RemoveMeleeBones(actor);
            var root = new GameObject(actor.name);
            SceneManager.MoveGameObjectToScene(root, meleeScene);
            var colliders = new Collider[regions.Length];
            for (int i = 0; i < regions.Length; i++)
            {
                var region = regions[i];
                var node = new GameObject(region.bone.ToString());
                node.transform.SetParent(root.transform, false);
                var collider = CopyMeleeShape(region.collider, node);
                colliders[i] = collider;
                meleeBones.Add(collider, (actor, region));
            }
            meleeBodies.Add(actor, new MeleeBody { Root = root, Regions = regions, Colliders = colliders });
        }

        internal void RemoveMeleeBones(FusionSandboxActor actor)
        {
            if (!meleeBodies.Remove(actor, out var body)) return;
            body.Root.SetActive(false);
            foreach (var collider in body.Colliders) meleeBones.Remove(collider);
            Destroy(body.Root);
        }

        private void ReleaseMeleeScene()
        {
            if (!meleeScene.IsValid()) return;
            meleeBodies.Clear();
            meleeBones.Clear();
            SceneManager.UnloadSceneAsync(meleeScene);
        }

        private static Collider CopyMeleeShape(Collider source, GameObject node)
        {
            switch (source)
            {
                case BoxCollider box:
                    var copyBox = node.AddComponent<BoxCollider>();
                    copyBox.center = box.center;
                    copyBox.size = box.size;
                    return copyBox;
                case SphereCollider sphere:
                    var copySphere = node.AddComponent<SphereCollider>();
                    copySphere.center = sphere.center;
                    copySphere.radius = sphere.radius;
                    return copySphere;
                case CapsuleCollider capsule:
                    var copyCapsule = node.AddComponent<CapsuleCollider>();
                    copyCapsule.center = capsule.center;
                    copyCapsule.radius = capsule.radius;
                    copyCapsule.height = capsule.height;
                    copyCapsule.direction = capsule.direction;
                    return copyCapsule;
                default:
                    throw new System.ArgumentException(nameof(source));
            }
        }

        internal void Strike(in BallisticShot shot)
        {
            var world = Runner.GetPhysicsScene();
            int count = SweepMelee(world, shot);
            RaycastHit obstacle = default;
            float distance = float.PositiveInfinity;
            for (int i = 0; i < count; i++)
            {
                var hit = meleeHits[i];
                if (hit.distance >= distance || hit.collider.isTrigger) continue;
                var actor = hit.collider.GetComponentInParent<FusionSandboxActor>();
                if (actor != null && (actor == shot.Shooter || actor.Health > 0)) continue;
                obstacle = hit;
                distance = hit.distance;
            }

            foreach (var pair in meleeBodies)
            {
                var body = pair.Value;
                body.Root.SetActive(pair.Key != shot.Shooter && pair.Key.Health > 0);
                if (!body.Root.activeSelf) continue;
                for (int i = 0; i < body.Regions.Length; i++)
                {
                    var source = body.Regions[i].collider.transform;
                    var target = body.Colliders[i].transform;
                    target.SetPositionAndRotation(source.position, source.rotation);
                    target.localScale = source.lossyScale;
                }
            }

            Physics.SyncTransforms();
            var bones = meleeScene.GetPhysicsScene();
            if (bones.SphereCast(shot.Origin, MeleeRadius, shot.Direction, out var hitBone,
                    shot.Range, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) && hitBone.distance < distance)
            {
                var (victim, region) = meleeBones[hitBone.collider];
                victim.TakeWeaponDamage(shot.Damage, shot.Shooter, shot.Origin, shot.Weapon.PresentationId, region.multiplier,
                    region.bone == HumanBodyBones.Head);
                PublishMeleeBlood(hitBone, shot.Shooter);
            }
            else if (obstacle.collider != null && obstacle.collider.TryGetComponent<FusionAnomalySurface>(out var surface))
                HitAnomalySurface(surface, shot.Shooter, shot.Damage);
        }

        private int SweepMelee(PhysicsScene physics, in BallisticShot shot)
        {
            int count = physics.SphereCast(shot.Origin, MeleeRadius, shot.Direction, meleeHits,
                shot.Range, shot.LayerMask, QueryTriggerInteraction.Ignore);
            while (count == meleeHits.Length)
            {
                System.Array.Resize(ref meleeHits, meleeHits.Length * 2);
                count = physics.SphereCast(shot.Origin, MeleeRadius, shot.Direction, meleeHits,
                    shot.Range, shot.LayerMask, QueryTriggerInteraction.Ignore);
            }
            return count;
        }
    }
}
