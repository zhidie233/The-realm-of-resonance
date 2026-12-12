using System.Collections.Generic;
using Fusion;
using Resonance.Anomaly;
using Resonance.Domain.Anomaly;
using UnityEngine;

namespace Resonance.Multiplayer.Fusion
{
    public sealed partial class FusionSandboxArena
    {
        private const int MeteoriteCapacity = 16;
        private const float MeteoriteCooldownSeconds = 1f;

        private struct MeteoriteFlight : INetworkStruct
        {
            public int Serial;
            public NetworkId Shooter;
            public NetworkId TargetActor;
            public TickTimer Launch;
            public TickTimer HoldImpact;
            public TickTimer Marker;
            public int Damage;
            public Vector3 Position;
            public Vector3 Target;
            public Vector3 Direction;
            public Vector3 Velocity;
            public NetworkBool Flying;
        }

        private MeteoriteConfig meteoriteRules;
        private Rigidbody meteoriteBody;
        private float meteoriteRadius;
        [Networked, Capacity(MeteoriteCapacity)] private NetworkArray<MeteoriteFlight> Meteorites => default;
        private readonly Dictionary<FusionAnomalySurface, TickTimer> meteoriteCooldowns = new();
        private readonly List<FusionSandboxActor> meteoriteCandidates = new();
        private readonly GameObject[] meteoriteVisuals = new GameObject[MeteoriteCapacity];
        private readonly GameObject[] meteoriteMarkers = new GameObject[MeteoriteCapacity];
        private readonly int[] renderedMeteorite = new int[MeteoriteCapacity];
        private readonly int[] playedMeteoriteImpact = new int[MeteoriteCapacity];
        private int meteoriteSerial;

        internal bool IsMeteoriteIncoming
        {
            get
            {
                for (int i = 0; i < MeteoriteCapacity; i++)
                {
                    var flight = Meteorites[i];
                    if (flight.Launch.IsRunning || flight.Flying) return true;
                }
                return false;
            }
        }

        internal void HitAnomalySurface(FusionAnomalySurface surface, FusionSandboxActor shooter, int damage)
        {
            if (!HasStateAuthority || !CanFight || !ruleEngine.IsEnabled || !surface.isActiveAndEnabled ||
                damage <= 0 || surface.Trigger == ResonanceTrigger.None) return;
            ApplyResonance(surface.Trigger, damage);
            if (surface.Trigger != ResonanceTrigger.Meteorite ||
                (meteoriteCooldowns.TryGetValue(surface, out var cooldown) && !cooldown.Expired(Runner)) ||
                UnityEngine.Random.value > meteoriteRules.triggerProbability) return;

            int enemyTeam = shooter.Team == 1 ? 2 : 1;
            meteoriteCandidates.Clear();
            foreach (var actor in GetCombatants())
                if (actor.Team == enemyTeam && actor.Health > 0) meteoriteCandidates.Add(actor);
            if (meteoriteCandidates.Count == 0) return;

            var target = meteoriteCandidates[UnityEngine.Random.Range(0, meteoriteCandidates.Count)];
            for (int i = 0; i < MeteoriteCapacity; i++)
            {
                if (Meteorites[i].Serial != 0) continue;
                Meteorites.Set(i, new MeteoriteFlight
                {
                    Serial = ++meteoriteSerial,
                    Launch = TickTimer.CreateFromSeconds(Runner, meteoriteRules.meteoriteCountdown),
                    Marker = TickTimer.CreateFromSeconds(Runner, meteoriteRules.markerDisplayTime),
                    Shooter = shooter.Object.Id,
                    TargetActor = target.Object.Id
                });
                meteoriteCooldowns[surface] = TickTimer.CreateFromSeconds(Runner, MeteoriteCooldownSeconds);
                return;
            }
        }

        private void UpdateMeteorite()
        {
            if (!CanFight) return;
            var physics = Runner.GetPhysicsScene();
            for (int i = 0; i < MeteoriteCapacity; i++)
            {
                var flight = Meteorites[i];
                if (flight.Serial == 0) continue;
                if (flight.Launch.Expired(Runner))
                {
                    flight.Launch = TickTimer.None;
                    if (Runner.TryFindObject(flight.TargetActor, out var target))
                    {
                        var actor = target.GetComponent<FusionSandboxActor>();
                        flight.Position = SampleDropPosition(10f);
                        flight.Target = actor.transform.position - Vector3.up * actor.BodyHalfHeight;
                        flight.Direction = (flight.Target - flight.Position).normalized;
                        flight.Velocity = flight.Direction * (meteoriteRules.meteoriteFallSpeed / meteoriteBody.mass);
                        flight.Damage = Mathf.RoundToInt(meteoriteRules.baseDamage * meteoriteRules.damageCurve.Evaluate(Resonance));
                        flight.Flying = true;
                    }
                }
                else if (flight.Flying)
                {
                    float step = Runner.DeltaTime;
                    Vector3 steering = (flight.Target - flight.Position).normalized * (meteoriteRules.meteoriteFallSpeed * step);
                    if ((flight.Target - flight.Position - steering).sqrMagnitude < 1f)
                    {
                        flight.Position += steering;
                        ImpactMeteorite(ref flight);
                    }
                    else
                    {
                        if (meteoriteBody.useGravity) flight.Velocity += Physics.gravity * step;
                        Vector3 motion = steering + flight.Velocity * step;
                        if (physics.SphereCast(flight.Position, meteoriteRadius, motion.normalized, out var hit,
                            motion.magnitude, WorldCollision, QueryTriggerInteraction.Ignore))
                        {
                            flight.Position = hit.point;
                            ImpactMeteorite(ref flight);
                        }
                        else flight.Position += motion;
                    }
                }

                if (!flight.Launch.IsRunning && !flight.Flying && flight.Marker.Expired(Runner) &&
                    flight.HoldImpact.ExpiredOrNotRunning(Runner))
                    flight = default;
                Meteorites.Set(i, flight);
            }
        }

        private void ImpactMeteorite(ref MeteoriteFlight flight)
        {
            flight.Flying = false;
            flight.HoldImpact = TickTimer.CreateFromSeconds(Runner, meteoriteRules.impactVisualSeconds);
            Runner.TryFindObject(flight.Shooter, out var owner);
            var shooter = owner != null ? owner.GetComponent<FusionSandboxActor>() : null;
            BlastActors(Runner.GetPhysicsScene(), flight.Position, meteoriteRules.blastRadius, flight.Damage, shooter, -1);
        }

        private void BindMeteorite()
        {
            meteoriteBody = meteoriteRules.launchVisual.GetComponent<Rigidbody>();
            var sphere = meteoriteRules.launchVisual.GetComponent<SphereCollider>();
            var scale = sphere.transform.lossyScale;
            meteoriteRadius = sphere.radius * Mathf.Max(scale.x, Mathf.Max(scale.y, scale.z));
        }

        private void ResetMeteorites()
        {
            for (int i = 0; i < MeteoriteCapacity; i++) Meteorites.Set(i, default);
            meteoriteCooldowns.Clear();
        }

        private void RestoreMeteorites(Dictionary<NetworkId, NetworkId> actorIds)
        {
            for (int i = 0; i < MeteoriteCapacity; i++)
            {
                var flight = Meteorites[i];
                if (flight.Serial == 0) continue;
                meteoriteSerial = Mathf.Max(meteoriteSerial, flight.Serial);
                flight.Shooter = actorIds.GetValueOrDefault(flight.Shooter);
                flight.TargetActor = actorIds.GetValueOrDefault(flight.TargetActor);
                flight.HoldImpact = TickTimer.None;
                Meteorites.Set(i, flight);
            }
        }

        private void RenderMeteorite()
        {
            if (!UsesMap || Runner.GameMode == GameMode.Server) return;
            for (int i = 0; i < MeteoriteCapacity; i++)
            {
                var flight = Meteorites[i];
                if (renderedMeteorite[i] != flight.Serial)
                {
                    ClearMeteoriteVisual(ref meteoriteVisuals[i]);
                    ClearMeteoriteVisual(ref meteoriteMarkers[i]);
                    renderedMeteorite[i] = flight.Serial;
                }
                if (flight.Serial == 0) continue;
                RenderMeteoriteMarker(i, flight);

                if (flight.Flying)
                {
                    var visual = meteoriteVisuals[i];
                    if (visual == null)
                    {
                        visual = CreateVisualOnly(meteoriteRules.launchVisual, flight.Position, transform);
                        meteoriteVisuals[i] = visual;
                    }
                    visual.transform.SetPositionAndRotation(flight.Position, Quaternion.LookRotation(flight.Direction));
                }
                else
                {
                    ClearMeteoriteVisual(ref meteoriteVisuals[i]);
                    if (!flight.HoldImpact.ExpiredOrNotRunning(Runner) && playedMeteoriteImpact[i] != flight.Serial)
                    {
                        playedMeteoriteImpact[i] = flight.Serial;
                        var explosion = CreateVisualOnly(meteoriteRules.impactVisual, flight.Position, transform);
                        Destroy(explosion, meteoriteRules.impactVisualSeconds);
                    }
                }
            }
        }

        private void RenderMeteoriteMarker(int index, in MeteoriteFlight flight)
        {
            if (flight.Marker.Expired(Runner) || !Runner.TryFindObject(flight.Shooter, out var owner) ||
                !owner.HasInputAuthority || owner.GetComponent<FusionSandboxActor>().IsBot)
            {
                ClearMeteoriteVisual(ref meteoriteMarkers[index]);
                return;
            }

            var actor = owner.GetComponent<FusionSandboxActor>();
            Vector3 position = actor.transform.position + Vector3.up * (3f - actor.BodyHalfHeight);
            if (meteoriteMarkers[index] == null)
            {
                var prefab = matchRuntime.FindPrefab(meteoriteRules.arrowMarkerPrefabReference.AssetGUID);
                meteoriteMarkers[index] = CreateVisualOnly(prefab, position, transform);
            }
            var marker = meteoriteMarkers[index].transform;
            marker.position = position;
            marker.rotation = Quaternion.LookRotation(position - arenaCamera.transform.position);
        }

        private void ClearMeteoriteVisual(ref GameObject visual)
        {
            if (visual != null) Destroy(visual);
            visual = null;
        }
    }
}
