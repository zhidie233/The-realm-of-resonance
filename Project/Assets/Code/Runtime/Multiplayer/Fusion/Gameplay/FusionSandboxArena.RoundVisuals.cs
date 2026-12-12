using Fusion;
using UnityEngine;

namespace Resonance.Multiplayer.Fusion
{
    public sealed partial class FusionSandboxArena
    {
        private const int TracerCapacity = 100;
        private const int RoundImpactCapacity = 128;

        private struct Tracer : INetworkStruct
        {
            public int Serial;
            public int LaunchTick;
            public TickTimer Lifetime;
            public Vector3 Origin;
            public Vector3 Velocity;
            public Vector3 Gravity;
        }

        private struct RoundImpact : INetworkStruct
        {
            public int Serial;
            public TickTimer Lifetime;
            public RoundImpactKind Kind;
            public Vector3 Point;
            public Vector3 Normal;
            public NetworkId Target;
            public NetworkId Viewer;
            public int Bone;
        }

        internal void PublishMeleeBlood(in RaycastHit hit, FusionSandboxActor attacker)
        {
            int serial = ++roundImpactSerial;
            RoundImpacts.Set((serial - 1) % RoundImpactCapacity, new RoundImpact
            {
                Serial = serial, Lifetime = TickTimer.CreateFromSeconds(Runner, 0.5f),
                Kind = RoundImpactKind.Blood, Point = hit.point, Normal = hit.normal, Viewer = attacker.Object.Id
            });
        }

        [Networked, Capacity(TracerCapacity)] private NetworkArray<Tracer> Tracers => default;
        [Networked, Capacity(RoundImpactCapacity)] private NetworkArray<RoundImpact> RoundImpacts => default;
        private readonly GameObject[] tracerVisuals = new GameObject[TracerCapacity];
        private readonly int[] renderedTracers = new int[TracerCapacity];
        private readonly int[] renderedRoundImpacts = new int[RoundImpactCapacity];
        private int tracerSerial;
        private int roundImpactSerial;
        internal bool ShowGore => matchRuntime.ShowGore;

        private int LaunchTracer(Vector3 origin, Vector3 velocity, Vector3 gravity, TickTimer lifetime)
        {
            if (!matchRuntime.TracerRoundsVisual) return 0;
            int serial = ++tracerSerial;
            Tracers.Set((serial - 1) % TracerCapacity, new Tracer
            {
                Serial = serial, LaunchTick = Runner.Tick.Raw, Lifetime = lifetime,
                Origin = origin, Velocity = velocity, Gravity = gravity
            });
            return serial;
        }

        private void StopTracer(int serial)
        {
            if (serial == 0) return;
            int index = (serial - 1) % TracerCapacity;
            if (Tracers[index].Serial == serial) Tracers.Set(index, default);
        }

        internal void PublishRoundImpact(RoundImpactKind kind, in LagCompensatedHit hit, FusionSandboxActor victim)
        {
            int serial = ++roundImpactSerial;
            var impact = new RoundImpact
            {
                Serial = serial, Lifetime = TickTimer.CreateFromSeconds(Runner, 0.5f),
                Kind = kind, Point = hit.Point, Normal = hit.Normal
            };
            if (victim != null)
            {
                impact.Target = victim.Object.Id;
                impact.Bone = victim.ImpactBone(hit.Hitbox);
                var inverse = Quaternion.Inverse(hit.HitboxColliderRotation);
                impact.Point = inverse * (hit.Point - hit.HitboxColliderPosition);
                impact.Normal = inverse * hit.Normal;
            }
            RoundImpacts.Set((serial - 1) % RoundImpactCapacity, impact);
        }

        private void RenderRoundVisuals()
        {
            if (!UsesMap || Runner.GameMode == GameMode.Server) return;
            for (int i = 0; i < TracerCapacity; i++)
            {
                var tracer = Tracers[i];
                bool visible = !tracer.Lifetime.ExpiredOrNotRunning(Runner);
                if (tracerVisuals[i] != null && (!visible || renderedTracers[i] != tracer.Serial))
                {
                    Destroy(tracerVisuals[i]);
                    tracerVisuals[i] = null;
                }
                if (!visible) continue;
                float time = Mathf.Max(0f, (Runner.Tick.Raw - tracer.LaunchTick) * Runner.DeltaTime);
                Vector3 position = tracer.Origin + tracer.Velocity * time + tracer.Gravity * (0.5f * time * time);
                var visual = tracerVisuals[i];
                if (visual == null)
                {
                    visual = CreateVisualOnly(matchRuntime.RoundTracerPrefab, position, transform);
                    tracerVisuals[i] = visual;
                    renderedTracers[i] = tracer.Serial;
                }
                visual.transform.position = position;
            }

            var physics = Runner.GetPhysicsScene();
            for (int i = 0; i < RoundImpactCapacity; i++)
            {
                var impact = RoundImpacts[i];
                if (impact.Serial == renderedRoundImpacts[i] || impact.Lifetime.ExpiredOrNotRunning(Runner)) continue;
                renderedRoundImpacts[i] = impact.Serial;
                if (impact.Viewer != default &&
                    (!TryGetLocalCombatState(out var viewer) || viewer.Object.Id != impact.Viewer)) continue;
                Transform surface = transform;
                if (impact.Target != default)
                {
                    if (!Runner.TryFindObject(impact.Target, out var target)) continue;
                    var (pose, parent) = target.GetComponent<FusionSandboxActor>().ImpactAnchor(impact.Bone);
                    impact.Point = pose.position + pose.rotation * impact.Point;
                    impact.Normal = pose.rotation * impact.Normal;
                    surface = parent;
                }
                else if (impact.Kind != RoundImpactKind.Blood &&
                    physics.Raycast(impact.Point + impact.Normal * 0.05f, -impact.Normal, out var hit,
                        0.1f, WorldCollision, QueryTriggerInteraction.Ignore))
                    surface = hit.transform;
                matchRuntime.ShowRoundImpact(impact.Kind, impact.Point, impact.Normal, surface, transform);
            }
        }

        private void ResetRoundVisuals()
        {
            for (int i = 0; i < TracerCapacity; i++) Tracers.Set(i, default);
            for (int i = 0; i < RoundImpactCapacity; i++) RoundImpacts.Set(i, default);
        }
    }
}
