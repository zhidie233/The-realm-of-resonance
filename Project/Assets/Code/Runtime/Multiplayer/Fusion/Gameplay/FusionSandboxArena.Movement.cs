using System;
using Fusion;
using UnityEngine;

namespace Resonance.Multiplayer.Fusion
{
    public sealed partial class FusionSandboxArena
    {
        [Serializable]
        internal sealed class MovementProfile
        {
            public float walk = 4.5f;
            public float sprint = 8;
            public float stealth = 1;
            public bool canStealth = true;
            public float crouch = 2;
            public float slide = 10;
            public float climb = 1;
            public float stepOffset = 0.4f;
            public float airControl = 0.8f;
            public float jumpMomentum = 2f;
            public float momentumDecay = 5f;
            public float sprintFov = 8f;
            public float standingHeight = 0.9f;
            public float crouchHeight = 0.65f;
            public bool canSlide = true;
            public float slideTime = 0.75f;
            public float slideCooldown = 1.2f;
            public bool fallDamage;
            public float safeFallDistance = 3f;
            public float deathFallDistance = 15f;
        }

        [Serializable]
        internal sealed class LadderRoute
        {
            public BoxCollider bottom;
            public BoxCollider top;
            public Vector3 offset;
            public bool hideWeapons = true;
            public Vector3 facing;
        }

        [Serializable]
        private struct SpawnSettings
        {
            public int team;
            public bool dome;
            public float spread;
            public float groundSnap;
            public bool randomRotation;
        }

        [SerializeField] private SpawnSettings[] spawnSettings = Array.Empty<SpawnSettings>();
        [SerializeField] private bool sequentialSpawns;
        private int nextSpawnPoint;
        private readonly System.Collections.Generic.List<int> spawnCandidates = new System.Collections.Generic.List<int>();

        [SerializeField] private MovementProfile movement = new MovementProfile();
        [SerializeField] private LadderRoute[] ladders = Array.Empty<LadderRoute>();
        internal MovementProfile Movement => movement;
        internal bool FallDamageEnabled => movement.fallDamage && matchRuntime.FallDamageEnabled;

        private Pose ChooseAuthoredSpawn(int team)
        {
            int faction = team == 1 || team == 2 ? team : 3;
            spawnCandidates.Clear();
            for (int i = 0; i < spawnPoints.Length; i++)
            {
                if (i < spawnSettings.Length && spawnSettings[i].team == faction) spawnCandidates.Add(i);
            }
            if (spawnCandidates.Count == 0)
            {
                for (int i = 0; i < spawnPoints.Length; i++)
                    if (i >= spawnSettings.Length || spawnSettings[i].team == 3) spawnCandidates.Add(i);
            }
            if (spawnCandidates.Count == 0)
                for (int i = 0; i < spawnPoints.Length; i++) spawnCandidates.Add(i);

            int choice = sequentialSpawns ? nextSpawnPoint++ % spawnCandidates.Count : UnityEngine.Random.Range(0, spawnCandidates.Count);
            int index = spawnCandidates[choice];
            var point = spawnPoints[index];
            if (index >= spawnSettings.Length)
                return new Pose(point.position + Vector3.up * movement.standingHeight, point.rotation);

            var settings = spawnSettings[index];
            Vector3 offset;
            if (settings.dome)
            {
                var sample = UnityEngine.Random.insideUnitSphere * settings.spread;
                offset = new Vector3(sample.x, 0.01f, sample.z);
            }
            else
            {
                var extent = point.InverseTransformDirection(point.localScale * 0.45f);
                offset = new Vector3(UnityEngine.Random.Range(-Mathf.Abs(extent.x), Mathf.Abs(extent.x)), 0f,
                    UnityEngine.Random.Range(-Mathf.Abs(extent.z), Mathf.Abs(extent.z)));
            }
            var position = point.position + offset;
            if (Runner.GetPhysicsScene().SphereCast(position + Vector3.up * settings.groundSnap, 0.1f,
                Vector3.down, out var ground, settings.groundSnap * 2f, WorldCollision, QueryTriggerInteraction.Ignore))
                position.y = ground.point.y + 0.01f;
            var rotation = settings.randomRotation ? Quaternion.Euler(0, UnityEngine.Random.Range(0, 360), 0) : point.rotation;
            return new Pose(position + Vector3.up * movement.standingHeight, rotation);
        }

        internal LadderRoute GetLadder(int index) => ladders[index];

        internal bool TryFindLadder(Vector3 point, out int index)
        {
            for (index = 0; index < ladders.Length; index++)
            {
                var route = ladders[index];
                if (Near(route.bottom, point) || Near(route.top, point)) return true;
            }
            return false;
        }

        private static bool Near(BoxCollider collider, Vector3 point) =>
            collider != null && collider.enabled && collider.gameObject.activeInHierarchy &&
            (collider.ClosestPoint(point) - point).sqrMagnitude <= 0.36f;
    }
}
