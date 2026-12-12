using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using DG.Tweening;
using Fusion;
using Resonance.Combat;
using UnityEngine;

namespace Resonance.Multiplayer.Fusion
{
    public sealed partial class FusionSandboxArena
    {
        private const int ProjectileCapacity = 16;
        private const float ExplosionAudibleDistance = 150f;

        private struct RoundFlight
        {
            public BallisticShot Shot;
            public NetworkId Shooter;
            public Vector3 Position;
            public Vector3 LastProbe;
            public Vector3 Velocity;
            public Vector3 Gravity;
            public TickTimer Lifetime;
            public int LaunchTick;
            public int Tracer;
            public float PendingTime;
            public float Distance;
            public int Step;
            public int SnapshotIndex;
        }

        private readonly List<RoundFlight> rounds = new();

        internal struct RoundSnapshot : INetworkStruct
        {
            public int Weapon;
            public int LaunchTick;
            public TickTimer Lifetime;
            public Vector3 Origin;
            public Vector3 Velocity;
            public Vector3 Gravity;
            public float Range;
            public int Damage;
            public int LayerMask;
            public int Options;
        }

        internal void LaunchRound(in BallisticShot shot, Vector3 velocity)
        {
            float drop = shot.Shooter.IsBot ? 0f : shot.Weapon.BulletDropFactor;
            var gravity = matchRuntime.SimulatedBallistics ? Physics.gravity * drop : Vector3.zero;
            var lifetime = TickTimer.CreateFromSeconds(Runner, 5f);
            rounds.Add(new RoundFlight
            {
                Shot = shot,
                Shooter = shot.Shooter.Object.Id,
                Position = shot.Origin,
                LastProbe = shot.Origin,
                Velocity = velocity,
                Gravity = gravity,
                Lifetime = lifetime,
                LaunchTick = Runner.Tick.Raw,
                Tracer = LaunchTracer(shot.Origin, velocity, gravity, lifetime),
                SnapshotIndex = StoreRoundSnapshot(shot, velocity, gravity, lifetime)
            });
        }

        private int StoreRoundSnapshot(in BallisticShot shot, Vector3 velocity, Vector3 gravity, TickTimer lifetime)
        {
            if (Runner.GameMode != GameMode.Host) return -1;
            var snapshots = shot.Shooter.RoundSnapshots;
            for (int index = 0; index < snapshots.Length; index++)
            {
                if (snapshots[index].Lifetime.IsRunning) continue;
                snapshots.Set(index, new RoundSnapshot
                {
                    Weapon = shot.Weapon.PresentationId,
                    LaunchTick = Runner.Tick.Raw,
                    Lifetime = lifetime,
                    Origin = shot.Origin,
                    Velocity = velocity,
                    Gravity = gravity,
                    Range = shot.Range,
                    Damage = shot.Damage,
                    LayerMask = shot.LayerMask,
                    Options = (int)shot.Options
                });
                return index;
            }
            return -1;
        }

        private void RestoreRounds(FusionSandboxActor shooter)
        {
            float step = Time.fixedDeltaTime;
            int interval = matchRuntime.HitTestFrameStep;
            var snapshots = shooter.RoundSnapshots;
            for (int index = 0; index < snapshots.Length; index++)
            {
                var snapshot = snapshots[index];
                if (!snapshot.Lifetime.IsRunning) continue;
                if (snapshot.Lifetime.Expired(Runner))
                {
                    snapshots.Set(index, default);
                    continue;
                }

                var shot = new BallisticShot(shooter, this,
                    matchRuntime.Weapon(snapshot.Weapon), snapshot.Origin, snapshot.Velocity.normalized,
                    snapshot.Range, snapshot.Damage, snapshot.LayerMask, (HitOptions)snapshot.Options);
                var round = new RoundFlight
                {
                    Shot = shot,
                    Shooter = shooter.Object.Id,
                    Position = snapshot.Origin,
                    LastProbe = snapshot.Origin,
                    Velocity = snapshot.Velocity,
                    Gravity = snapshot.Gravity,
                    Lifetime = snapshot.Lifetime,
                    LaunchTick = Runner.Tick.Raw,
                    SnapshotIndex = index
                };
                bool active = true;
                for (int tick = snapshot.LaunchTick; active && tick < Runner.Tick.Raw; tick++)
                    active = AdvanceRound(ref round, step, interval, resolveHits: false);
                if (!active)
                {
                    snapshots.Set(index, default);
                    continue;
                }

                round.Tracer = LaunchTracer(round.Position, round.Velocity, round.Gravity, round.Lifetime);
                rounds.Add(round);
            }
        }

        private void UpdateRounds()
        {
            if (rounds.Count == 0) return;
            float step = Time.fixedDeltaTime;
            int interval = matchRuntime.HitTestFrameStep;
            int active = 0;
            for (int i = 0; i < rounds.Count; i++)
            {
                var round = rounds[i];
                bool shooterPresent = Runner.TryFindObject(round.Shooter, out _);
                if (round.Lifetime.Expired(Runner) || !shooterPresent ||
                    (round.LaunchTick != Runner.Tick.Raw && !AdvanceRound(ref round, step, interval)))
                {
                    StopTracer(round.Tracer);
                    if (round.SnapshotIndex >= 0 && shooterPresent)
                        round.Shot.Shooter.RoundSnapshots.Set(round.SnapshotIndex, default);
                    continue;
                }
                rounds[active++] = round;
            }
            rounds.RemoveRange(active, rounds.Count - active);
        }

        private bool AdvanceRound(ref RoundFlight round, float step, int interval, bool resolveHits = true)
        {
            round.PendingTime += Runner.DeltaTime;
            while (round.PendingTime >= step)
            {
                round.PendingTime -= step;
                round.Position += round.Velocity * step + round.Gravity * (0.5f * step * step);
                round.Velocity += round.Gravity * step;
                if (round.Step++ % interval != 0) continue;
                Vector3 path = round.Position - round.LastProbe;
                float distance = path.magnitude;
                if (resolveHits && FusionWeaponBallistics.RayDamage(round.Shot, round.LastProbe, path / distance, distance,
                    isRound: true))
                    return false;
                round.Distance += distance;
                if (round.Shot.Range > 0 && round.Distance > round.Shot.Range) return false;
                round.LastProbe = round.Position;
            }
            return true;
        }

        public struct ProjectileState : INetworkStruct
        {
            public TickTimer Lifetime;
            public NetworkId Shooter;
            public Vector3 Position;
            public Quaternion Rotation;
            public Vector3 Velocity;
            public int Damage;
            public int Weapon;
            public int Serial;
            public NetworkBool Active;
            public NetworkBool UsesGravity;
            public TickTimer TrailDelay;
        }

        private struct ProjectileImpact : INetworkStruct
        {
            public TickTimer Lifetime;
            public NetworkId Shooter;
            public Vector3 Position;
            public Quaternion Rotation;
            public int Serial;
            public int Weapon;
        }

        [Networked, Capacity(ProjectileCapacity)] public NetworkArray<ProjectileState> Projectiles => default;
        [Networked, Capacity(ProjectileCapacity)] private NetworkArray<ProjectileImpact> ProjectileImpacts => default;
        private int nextProjectileSerial;
        private Vector3 blastCameraAngles;
        private readonly int[] renderedProjectile = new int[ProjectileCapacity];
        private readonly int[] renderedProjectileImpact = new int[ProjectileCapacity];
        private readonly FusionProjectileBody[] projectileBodies = new FusionProjectileBody[ProjectileCapacity];
        private readonly GameObject[] projectileVisuals = new GameObject[ProjectileCapacity];
        private readonly GameObject[] projectileEffects = new GameObject[ProjectileCapacity];
        private readonly bool[] projectileTrailEnabled = new bool[ProjectileCapacity];
        private readonly Dictionary<NetworkId, TickTimer>[] fireContacts = new Dictionary<NetworkId, TickTimer>[ProjectileCapacity];

        internal void LaunchProjectile(FusionSandboxActor shooter, WeaponDefinition weapon, Vector3 origin, Vector3 direction)
        {
            for (int index = 0; index < ProjectileCapacity; index++)
            {
                if (Projectiles[index].Active || ProjectileImpacts[index].Lifetime.IsRunning) continue;
                var settings = weapon.Projectile;
                bool thrown = weapon.Ballistics == WeaponBallistics.Throwable;
                var rotation = Quaternion.LookRotation(direction);
                Vector3 impulse = thrown
                    ? direction * (weapon.BulletSpeed * 22f) + rotation * Vector3.up * (weapon.BulletDropFactor * 33f)
                    : direction * weapon.BulletSpeed;
                var prefab = matchRuntime.FindPrefab(weapon.ProjectileVisual.AssetGUID);
                var rigidbody = prefab.GetComponent<Rigidbody>();
                var shot = new ProjectileState
                {
                    Active = true,
                    Lifetime = settings.fuse > 0 ? TickTimer.CreateFromSeconds(Runner, settings.fuse) : TickTimer.None,
                    TrailDelay = TickTimer.CreateFromSeconds(Runner, settings.trailDelay),
                    Shooter = shooter.Object.Id,
                    Position = origin,
                    Rotation = rotation,
                    Velocity = impulse / rigidbody.mass,
                    Damage = weapon.Damage,
                    Weapon = weapon.PresentationId,
                    Serial = ++nextProjectileSerial,
                    UsesGravity = rigidbody.useGravity
                };
                CreateProjectileBody(index, shot, weapon, prefab, shooter.ProjectileContact);
                Projectiles.Set(index, shot);
                return;
            }
        }

        private void CreateProjectileBody(int index, in ProjectileState shot, WeaponDefinition weapon,
            GameObject prefab, Collider owner)
        {
            var holder = new GameObject(prefab.name + " Projectile");
            holder.SetActive(false);
            holder.transform.SetParent(transform, false);
            var instance = Instantiate(prefab, shot.Position, shot.Rotation, holder.transform);
            foreach (var behaviour in instance.GetComponentsInChildren<MonoBehaviour>(true))
                Destroy(behaviour);
            var body = instance.AddComponent<FusionProjectileBody>();
            var rigidbody = instance.GetComponent<Rigidbody>();
            rigidbody.useGravity = shot.UsesGravity;
            body.Bind(rigidbody, shot.Velocity, owner, weapon.Projectile.fuse <= 0,
                weapon.Ballistics == WeaponBallistics.Throwable);
            projectileBodies[index] = body;
            projectileTrailEnabled[index] = matchRuntime.ProjectileTrailsEnabled && shot.TrailDelay.ExpiredOrNotRunning(Runner);
            SetProjectileTrail(instance, projectileTrailEnabled[index]);
            ActivateVisualAsync(holder, destroyCancellationToken).Forget();
        }

        private void RestoreProjectiles(Dictionary<NetworkId, NetworkId> actorIds)
        {
            ResetRoundVisuals();
            for (int index = 0; index < ProjectileCapacity; index++)
            {
                var impact = ProjectileImpacts[index];
                var shot = Projectiles[index];
                nextProjectileSerial = Mathf.Max(nextProjectileSerial, Mathf.Max(shot.Serial, impact.Serial));
                if (impact.Lifetime.IsRunning)
                {
                    var settings = matchRuntime.Weapon(impact.Weapon).Projectile;
                    if (settings.fireDamage == 0)
                        ProjectileImpacts.Set(index, default);
                    else
                    {
                        impact.Shooter = actorIds.GetValueOrDefault(impact.Shooter);
                        ProjectileImpacts.Set(index, impact);
                    }
                }
                if (!shot.Active) continue;
                shot.Shooter = actorIds.GetValueOrDefault(shot.Shooter);
                Projectiles.Set(index, shot);
                Runner.TryFindObject(shot.Shooter, out var owner);
                var weapon = matchRuntime.Weapon(shot.Weapon);
                CreateProjectileBody(index, shot, weapon, matchRuntime.FindPrefab(weapon.ProjectileVisual.AssetGUID),
                    owner != null ? owner.GetComponent<FusionSandboxActor>().ProjectileContact : null);
            }
        }

        private void FixedUpdate()
        {
            if (!IsSpawned || !HasStateAuthority || !UsesMap) return;
            var physics = Runner.GetPhysicsScene();
            if (!physics.Equals(Physics.defaultPhysicsScene)) physics.Simulate(Time.fixedDeltaTime);
        }

        private void UpdateProjectiles()
        {
            UpdateRounds();
            for (int index = 0; index < ProjectileCapacity; index++)
            {
                var shot = Projectiles[index];
                if (!shot.Active)
                {
                    UpdateProjectileImpact(index);
                    continue;
                }
                var body = projectileBodies[index];
                if (!body.Launched) continue;

                shot.Position = body.Body.position;
                shot.Rotation = body.Body.rotation;
                shot.Velocity = body.Body.velocity;
                if (shot.Lifetime.Expired(Runner) || body.HasContact)
                    FinishProjectile(index, shot, body);
                else
                    Projectiles.Set(index, shot);
            }
        }

        private void FinishProjectile(int index, in ProjectileState shot, FusionProjectileBody body)
        {
            var weapon = matchRuntime.Weapon(shot.Weapon);
            var settings = weapon.Projectile;
            var point = body.HasContact ? body.Contact.point : shot.Position;
            if (settings.fireDamage == 0)
                BlastProjectile(point, shot, weapon);

            ProjectileImpacts.Set(index, new ProjectileImpact
            {
                Lifetime = TickTimer.CreateFromSeconds(Runner, settings.effectDuration),
                Position = point,
                Rotation = settings.fireDamage > 0 ? Quaternion.FromToRotation(Vector3.forward, body.Contact.normal) : Quaternion.identity,
                Shooter = shot.Shooter,
                Serial = shot.Serial,
                Weapon = weapon.PresentationId
            });
            Destroy(body.transform.parent.gameObject);
            projectileBodies[index] = null;
            Projectiles.Set(index, default);
        }

        private void BlastProjectile(Vector3 position, in ProjectileState shot, WeaponDefinition weapon)
        {
            Runner.TryFindObject(shot.Shooter, out var owner);
            var shooter = owner != null ? owner.GetComponent<FusionSandboxActor>() : null;
            var physics = Runner.GetPhysicsScene();
            float radius = weapon.Projectile.blastRadius;
            BlastActors(physics, position, radius, shot.Damage, shooter, weapon.PresentationId);
            if (shooter != null)
                BlastFacilities(physics, position, radius, weapon.Projectile.blastLayers, shot.Damage, shooter);
        }

        private void BlastActors(PhysicsScene physics, Vector3 position, float radius, int baseDamage,
            FusionSandboxActor shooter, int weaponId)
        {
            foreach (var target in GetCombatants())
            {
                if (target.Health <= 0 || (target == shooter && !matchRuntime.SelfExplosionDamage)) continue;
                Vector3 feet = target.transform.position - Vector3.up * target.BodyHalfHeight;
                float distance = Vector3.Distance(feet, position);
                if (distance > radius) continue;
                Vector3 destination = target.IsBot ? feet : feet + Vector3.up;
                if (BlastBlocked(physics, position, destination, 0.6f) &&
                    BlastBlocked(physics, position, destination, 0.15f)) continue;
                int damage = (int)(baseDamage * (radius - distance) / radius);
                target.TakeProjectileDamage(damage, target == shooter ? null : shooter, position, weaponId, true);
            }
        }

        private void BlastFacilities(PhysicsScene physics, Vector3 position, float radius, LayerMask layers,
            int damage, FusionSandboxActor shooter)
        {
            Vector3 start = position + Vector3.up * 0.1f;
            foreach (var root in gameObject.scene.GetRootGameObjects())
            foreach (var facility in root.GetComponentsInChildren<FusionAnomalySurface>())
            {
                float distance = Vector3.Distance(position, facility.transform.position);
                if (distance > radius) continue;
                var direction = (facility.transform.position - position).normalized;
                if (!physics.Raycast(start, direction, out var hit, radius, Physics.DefaultRaycastLayers,
                        QueryTriggerInteraction.Ignore) ||
                    (layers.value & (1 << hit.collider.gameObject.layer)) == 0 ||
                    hit.collider.GetComponentInParent<FusionAnomalySurface>() != facility) continue;
                HitAnomalySurface(facility, shooter, (int)(damage * (radius - distance) / radius));
            }
        }

        private bool BlastBlocked(PhysicsScene physics, Vector3 position, Vector3 destination, float height)
        {
            Vector3 offset = destination - position;
            return physics.Raycast(position + Vector3.up * height, offset.normalized, offset.magnitude,
                WorldCollision, QueryTriggerInteraction.Ignore);
        }

        private void UpdateProjectileImpact(int index)
        {
            var impact = ProjectileImpacts[index];
            if (!impact.Lifetime.IsRunning) return;
            if (impact.Lifetime.Expired(Runner))
            {
                ProjectileImpacts.Set(index, default);
                ClearProjectileEffect(index);
                return;
            }

            var settings = matchRuntime.Weapon(impact.Weapon).Projectile;
            if (settings.fireDamage == 0) return;
            var effect = GetProjectileEffect(index, impact, settings);
            if (!effect.activeInHierarchy) return;
            var trigger = effect.GetComponentInChildren<SphereCollider>();
            var contacts = fireContacts[index] ??= new Dictionary<NetworkId, TickTimer>();
            Runner.TryFindObject(impact.Shooter, out var owner);
            var shooter = owner != null ? owner.GetComponent<FusionSandboxActor>() : null;
            foreach (var target in GetCombatants())
            {
                var id = target.Object.Id;
                if (target.Health <= 0 || !Touches(trigger, target))
                {
                    contacts.Remove(id);
                    continue;
                }
                if (contacts.TryGetValue(id, out var timer) && !timer.Expired(Runner)) continue;
                contacts[id] = TickTimer.CreateFromSeconds(Runner, 1);
                target.TakeProjectileDamage(settings.fireDamage, target == shooter ? null : shooter,
                    impact.Position, impact.Weapon, false);
            }
        }

        private GameObject GetProjectileEffect(int index, in ProjectileImpact impact, WeaponDefinition.ThrowSettings settings)
        {
            if (renderedProjectileImpact[index] == impact.Serial) return projectileEffects[index];
            ClearProjectileEffect(index);
            var effect = CreateVisualOnly(settings.effect, impact.Position, transform,
                keepTriggers: HasStateAuthority && settings.fireDamage > 0);
            effect.transform.rotation = impact.Rotation;
            projectileEffects[index] = effect;
            renderedProjectileImpact[index] = impact.Serial;
            if (settings.fireDamage > 0 && Runner.GameMode != GameMode.Server)
                FadeProjectileFire(effect, settings, impact.Lifetime.RemainingTime(Runner).Value);
            else if (settings.fireDamage == 0)
            {
                var audio = effect.GetComponentInChildren<AudioSource>(true);
                audio.spatialBlend = 1;
                audio.maxDistance = ExplosionAudibleDistance;
                audio.minDistance = ExplosionAudibleDistance * 0.09f;
                audio.rolloffMode = AudioRolloffMode.Linear;
                audio.spatialize = true;
                if (TryGetLocalCombatState(out var actor) && actor.Object.Id == impact.Shooter &&
                    Vector3.Distance(actor.transform.position - Vector3.up * actor.BodyHalfHeight, impact.Position) <= settings.blastRadius)
                    matchRuntime.PlayExplosionShake(settings.blastShake, gameObject, angles => blastCameraAngles = angles);
            }
            return effect;
        }

        private static void FadeProjectileFire(GameObject effect, WeaponDefinition.ThrowSettings settings, float remaining)
        {
            var emission = effect.GetComponentInChildren<ParticleSystem>(true).emission;
            emission.rateOverTime = 0;
            float ramp = settings.fireEmission / 7f;
            var fade = DOTween.Sequence().SetLink(effect)
                .Append(DOVirtual.Float(0, settings.fireEmission, ramp, value => emission.rateOverTime = value).SetEase(Ease.Linear))
                .AppendInterval(settings.fadeAfter - ramp)
                .Append(DOVirtual.Float(settings.fireEmission, 0, ramp, value => emission.rateOverTime = value).SetEase(Ease.Linear));
            fade.Goto(settings.effectDuration - remaining, true);
        }

        private void ClearProjectileEffect(int index)
        {
            if (projectileEffects[index] != null) Destroy(projectileEffects[index]);
            projectileEffects[index] = null;
            renderedProjectileImpact[index] = 0;
            fireContacts[index]?.Clear();
        }

        private void ResetProjectiles()
        {
            foreach (var round in rounds)
                if (round.SnapshotIndex >= 0 && Runner.TryFindObject(round.Shooter, out _))
                    round.Shot.Shooter.RoundSnapshots.Set(round.SnapshotIndex, default);
            rounds.Clear();
            ResetRoundVisuals();
            for (int index = 0; index < ProjectileCapacity; index++)
            {
                var body = projectileBodies[index];
                if (body != null) Destroy(body.transform.parent.gameObject);
                projectileBodies[index] = null;
                Projectiles.Set(index, default);
                ProjectileImpacts.Set(index, default);
                ClearProjectileEffect(index);
            }
        }

        private void RenderProjectiles()
        {
            if (!UsesMap || Runner.GameMode == GameMode.Server) return;
            for (int index = 0; index < ProjectileCapacity; index++)
            {
                var impact = ProjectileImpacts[index];
                if (!impact.Lifetime.ExpiredOrNotRunning(Runner))
                    GetProjectileEffect(index, impact, matchRuntime.Weapon(impact.Weapon).Projectile);
                else if (renderedProjectileImpact[index] != 0)
                    ClearProjectileEffect(index);

                var shot = Projectiles[index];
                if (projectileVisuals[index] != null && (!shot.Active || renderedProjectile[index] != shot.Serial))
                {
                    Destroy(projectileVisuals[index]);
                    projectileVisuals[index] = null;
                }
                if (!shot.Active) continue;

                bool trail = matchRuntime.ProjectileTrailsEnabled && shot.TrailDelay.ExpiredOrNotRunning(Runner);
                if (HasStateAuthority)
                {
                    if (trail != projectileTrailEnabled[index])
                    {
                        projectileTrailEnabled[index] = trail;
                        SetProjectileTrail(projectileBodies[index].gameObject, trail);
                    }
                    continue;
                }
                var visual = projectileVisuals[index];
                if (visual == null)
                {
                    var reference = matchRuntime.Weapon(shot.Weapon).ProjectileVisual;
                    visual = CreateVisualOnly(matchRuntime.FindPrefab(reference.AssetGUID), shot.Position, transform);
                    projectileVisuals[index] = visual;
                    renderedProjectile[index] = shot.Serial;
                    projectileTrailEnabled[index] = trail;
                    SetProjectileTrail(visual, trail);
                }
                if (trail != projectileTrailEnabled[index])
                {
                    projectileTrailEnabled[index] = trail;
                    SetProjectileTrail(visual, trail);
                }
                visual.transform.SetPositionAndRotation(shot.Position, shot.Rotation);
            }
        }

        private static void SetProjectileTrail(GameObject root, bool enabled)
        {
            foreach (var trail in root.GetComponentsInChildren<TrailRenderer>(true))
                trail.enabled = enabled;
        }
    }
}
