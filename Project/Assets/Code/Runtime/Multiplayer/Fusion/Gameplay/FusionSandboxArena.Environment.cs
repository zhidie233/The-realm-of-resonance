using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using Resonance.Anomaly;
using Resonance.Domain.Anomaly;
using UnityEngine;

namespace Resonance.Multiplayer.Fusion
{
    public sealed partial class FusionSandboxArena
    {
        private GroundFireConfig groundFireRules;
        private RobotConfig robotRules;
        private readonly ThresholdIntervalTracker robotThreshold = new ThresholdIntervalTracker();
        private readonly List<global::Fusion.NetworkObject> neutralRobots =
            new List<global::Fusion.NetworkObject>();
        [global::Fusion.Networked] public int RobotCount { get; private set; }
        [SerializeField] private BoxCollider[] groundFireZones = Array.Empty<BoxCollider>();
        private readonly List<Transform> groundFireVisuals = new List<Transform>();

        private void SpawnResonanceRobots()
        {
            if (robotRules == null || !UsesMap || !CanFight || !ruleEngine.IsEnabled ||
                !robotThreshold.TryConsumeNextMilestone(Resonance, robotRules.robotSpawnInterval))
                return;

            int index = (RobotCount + spawnPoints.Length - 1) % spawnPoints.Length;
            var point = spawnPoints[index];
            var pose = new Pose(point.position + Vector3.up * movement.standingHeight, point.rotation);
            neutralRobots.Add(SpawnActor(global::Fusion.PlayerRef.None, pose, true, 3));
            RobotCount++;
        }

        private void ResetResonanceRobots()
        {
            foreach (var robot in neutralRobots)
            {
                if (robot != null && robot.IsValid) Runner.Despawn(robot);
            }
            neutralRobots.Clear();
            robotThreshold.Reset();
            RobotCount = 0;
        }

        private float GroundFireScale()
        {
            if (groundFireRules == null || !ruleEngine.IsEnabled) return 0;
            var decision = GroundFireRule.Evaluate(Resonance, groundFireRules.activationThreshold,
                groundFireRules.effectScaleMultiplier, false);
            return decision.IsActive ? decision.VerticalScale : 0;
        }

        internal int GroundFireDamage(Vector3 position)
        {
            if (!CanFight || GroundFireScale() <= 0) return 0;
            foreach (var zone in groundFireZones)
            {
                var local = zone.transform.InverseTransformPoint(position) - zone.center;
                var half = zone.size * 0.5f;
                if (Mathf.Abs(local.x) <= half.x && Mathf.Abs(local.y) <= half.y && Mathf.Abs(local.z) <= half.z)
                    return Mathf.Max(0, (int)groundFireRules.fireDamageCurve.Evaluate(Resonance));
            }
            return 0;
        }

        internal int FindGroundFire(FusionSandboxActor actor, out int damage)
        {
            damage = 0;
            if (actor.IsBot || !CanFight || GroundFireScale() <= 0) return 0;
            for (int i = 0; i < groundFireZones.Length; i++)
            {
                if (!Touches(groundFireZones[i], actor)) continue;
                damage = (int)groundFireRules.fireDamageCurve.Evaluate(Resonance);
                return i + 1;
            }
            return 0;
        }

        private void UpdateGroundFireZones()
        {
            float scale = GroundFireScale();
            var size = new Vector3(1, scale, 1);
            foreach (var zone in groundFireZones)
            {
                bool active = scale > 0;
                if (zone.enabled != active) zone.enabled = active;
                if (active && zone.transform.localScale != size) zone.transform.localScale = size;
            }
        }

        private void RenderGroundFire()
        {
            if (groundFireZones.Length == 0 || Runner.GameMode == global::Fusion.GameMode.Server) return;
            float scale = GroundFireScale();
            if (scale <= 0)
            {
                foreach (var visual in groundFireVisuals) if (visual != null) Destroy(visual.gameObject);
                groundFireVisuals.Clear();
                return;
            }
            if (groundFireVisuals.Count == 0) CreateGroundFireVisuals();
            foreach (var visual in groundFireVisuals)
                visual.localScale = new Vector3(1, scale, 1);
        }

        private void CreateGroundFireVisuals()
        {
            var reference = groundFireRules.fireVisualReference;
            var runtime = Runner.GetComponent<FusionRunnerMatchRules>()?.Runtime;
            var prefab = reference != null && reference.RuntimeKeyIsValid()
                ? runtime?.FindPrefab(reference.AssetGUID)
                : null;
            if (prefab == null) return;

            foreach (var zone in groundFireZones)
            {
                var visual = Instantiate(prefab, zone.transform.position, zone.transform.rotation, zone.transform.parent);
                groundFireVisuals.Add(visual.transform);
            }
        }
        private GameObject CreateVisualOnly(GameObject prefab, Vector3 position, Transform parent, bool keepTriggers = false)
        {
            var holder = new GameObject(prefab.name + " Visual");
            holder.SetActive(false);
            holder.transform.SetParent(parent, false);
            holder.transform.position = position;
            var visual = Instantiate(prefab, position, Quaternion.identity, holder.transform);
            foreach (var behaviour in visual.GetComponentsInChildren<MonoBehaviour>(true))
                Destroy(behaviour);
            foreach (var collider in visual.GetComponentsInChildren<Collider>(true))
                if (!keepTriggers || !collider.isTrigger) Destroy(collider);
            foreach (var body in visual.GetComponentsInChildren<Rigidbody>(true))
                Destroy(body);
            ActivateVisualAsync(holder, destroyCancellationToken).Forget();
            return holder;
        }

        private static async UniTask ActivateVisualAsync(GameObject holder, CancellationToken cancellationToken)
        {
            await UniTask.NextFrame(cancellationToken: cancellationToken);
            if (holder != null) holder.SetActive(true);
        }
    }
}
