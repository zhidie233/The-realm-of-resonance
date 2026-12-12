using System.Collections.Generic;
using Fusion;
using Resonance.Combat;
using Resonance.Foundation;
using UnityEngine;

namespace Resonance.Multiplayer.Fusion
{
    internal interface IBallisticsModule
    {
        bool UsesAmmunition { get; }
        void Fire(in BallisticShot shot);
    }

    internal readonly struct BallisticShot
    {
        internal readonly FusionSandboxActor Shooter;
        internal readonly FusionSandboxArena Arena;
        internal readonly WeaponDefinition Weapon;
        internal readonly Vector3 Origin;
        internal readonly Vector3 Direction;
        internal readonly float Range;
        internal readonly int Damage;
        internal readonly int LayerMask;
        internal readonly HitOptions Options;

        internal BallisticShot(FusionSandboxActor shooter, FusionSandboxArena arena, WeaponDefinition weapon,
            Vector3 origin, Vector3 direction, float range, int damage, int layerMask, HitOptions options)
        {
            Shooter = shooter;
            Arena = arena;
            Weapon = weapon;
            Origin = origin;
            Direction = direction;
            Range = range;
            Damage = damage;
            LayerMask = layerMask;
            Options = options;
        }
    }

    internal static class FusionWeaponBallistics
    {
        private static readonly IBallisticsModule Round = new RayBallistics();
        private static readonly Dictionary<WeaponBallistics, IBallisticsModule> Modules =
            new Dictionary<WeaponBallistics, IBallisticsModule>
            {
                [WeaponBallistics.StandardRound] = Round,
                [WeaponBallistics.PrecisionRound] = Round,
                [WeaponBallistics.Pellets] = new PelletBallistics(),
                [WeaponBallistics.Throwable] = new ProjectileBallistics(),
                [WeaponBallistics.Melee] = new MeleeBallistics(),
                [WeaponBallistics.Custom] = new ProjectileBallistics()
            };

        internal static IBallisticsModule For(WeaponBallistics mode) => Modules[mode];

        internal static void Fire(IBallisticsModule module, FusionSandboxActor shooter, FusionSandboxArena arena,
            WeaponDefinition weapon, Vector3 origin, Vector3 direction, float range, int damage)
        {
            var options = HitOptions.IgnoreInputAuthority | HitOptions.SubtickAccuracy;
            int mask = -1;
            if (arena.UsesMap)
            {
                options |= HitOptions.IncludePhysX;
                mask = arena.WorldCollision | (1 << shooter.gameObject.layer);
                if (!shooter.IsBot)
                    AimFromWeapon(shooter, arena, weapon, direction, out origin, out direction);
            }

            module.Fire(new BallisticShot(shooter, arena, weapon, origin, direction, range, damage, mask, options));
        }

        private static void AimFromWeapon(FusionSandboxActor shooter, FusionSandboxArena arena,
            WeaponDefinition weapon, Vector3 cameraForward, out Vector3 origin, out Vector3 direction)
        {
            float height = shooter.IsCrouched ? weapon.CrouchedShotHeight : weapon.StandingShotHeight;
            var camera = shooter.transform.position + Vector3.up * (height - shooter.BodyHalfHeight);
            origin = camera;
            direction = cameraForward;
            if (weapon.Ballistics == WeaponBallistics.Melee) return;

            var physics = shooter.Runner.GetPhysicsScene();
            int mask = arena.WorldCollision;
            var offset = shooter.IsAiming ? weapon.AimedMuzzlePosition : weapon.MuzzlePosition;
            var muzzle = camera + Quaternion.LookRotation(cameraForward) * offset;
            if (weapon.Ballistics == WeaponBallistics.Throwable || weapon.Ballistics == WeaponBallistics.Custom)
            {
                origin = muzzle;
                return;
            }

            var toMuzzle = muzzle - camera;
            origin = physics.Raycast(camera, toMuzzle.normalized, toMuzzle.magnitude, mask,
                QueryTriggerInteraction.Ignore) ? camera : muzzle;
            if (physics.Raycast(origin, cameraForward, 5f, mask, QueryTriggerInteraction.Ignore))
            {
                origin = camera;
            }
            else if (shooter.IsAiming)
            {
                if (weapon.Ballistics == WeaponBallistics.PrecisionRound)
                    origin = camera;
                else
                {
                    var point = physics.Raycast(camera, cameraForward, out var hit, 500f, mask,
                        QueryTriggerInteraction.Ignore) ? hit.point : camera + cameraForward * 100f;
                    direction = (point - muzzle).normalized;
                }
            }
        }

        private sealed class RayBallistics : IBallisticsModule
        {
            public bool UsesAmmunition => true;

            public void Fire(in BallisticShot shot)
            {
                if (shot.Arena.UsesMap)
                {
                    var random = ShotRandom(shot.Shooter);
                    var (limit, speed) = GetInaccuracy(shot);
                    shot.Arena.LaunchRound(shot, RoundVelocity(shot.Direction, NextSpread(ref random, limit), speed));
                    return;
                }
                RayDamage(shot, shot.Origin, shot.Direction, shot.Range);
            }
        }

        private sealed class MeleeBallistics : IBallisticsModule
        {
            public bool UsesAmmunition => false;

            public void Fire(in BallisticShot shot) => shot.Arena.Strike(shot);
        }

        private sealed class PelletBallistics : IBallisticsModule
        {
            public bool UsesAmmunition => true;

            public void Fire(in BallisticShot shot)
            {
                int count = shot.Shooter.IsBot ? shot.Shooter.BotWeapon.pellets : shot.Weapon.Pellets;
                if (count <= 0) return;
                var random = ShotRandom(shot.Shooter);
                var (limit, speed) = GetInaccuracy(shot);
                for (int index = 0; index < count; index++)
                {
                    var velocity = RoundVelocity(shot.Direction, NextSpread(ref random, limit), speed);
                    shot.Arena.LaunchRound(shot, velocity);
                }
            }
        }

        private sealed class ProjectileBallistics : IBallisticsModule
        {
            public bool UsesAmmunition => true;

            public void Fire(in BallisticShot shot) =>
                shot.Arena.LaunchProjectile(shot.Shooter, shot.Weapon, shot.Origin, shot.Direction);
        }

        private static NetworkRNG ShotRandom(FusionSandboxActor shooter) =>
            new NetworkRNG(unchecked(shooter.Runner.Tick.Raw * 397 ^ (int)shooter.Object.Id.Raw));

        private static (float limit, float speed) GetInaccuracy(in BallisticShot shot)
        {
            if (!shot.Shooter.IsBot) return (shot.Shooter.ShotSpread(shot.Weapon), shot.Weapon.BulletSpeed);
            return shot.Arena.BotRules.weaponAccuracy switch
            {
                AIBotWeaponSpread.Pro => (2 * 3, 300),
                AIBotWeaponSpread.Casual => (3 * 6, 300),
                _ => (5 * 10, 300)
            };
        }

        internal static Vector2 NextSpread(ref NetworkRNG random, float limit) =>
            new Vector2(Mathf.Lerp(-limit, limit, random.NextSingle()), Mathf.Lerp(-limit, limit, random.NextSingle()));

        private static Vector3 RoundVelocity(Vector3 forward, Vector2 offset, float speed) =>
            Quaternion.LookRotation(forward) * new Vector3(offset.x, offset.y, speed + 1);

        internal static bool RayDamage(in BallisticShot shot, Vector3 origin, Vector3 direction, float range,
            bool isRound = false)
        {
            var shooter = shot.Shooter;
            var hits = shot.Arena.BallisticHits;
            shooter.Runner.LagCompensation.RaycastAll(origin, direction, range, shooter.Object.InputAuthority,
                hits, shot.LayerMask, options: shot.Options);
            float nearest = float.PositiveInfinity;
            FusionSandboxActor victim = null;
            Collider terrain = null;
            LagCompensatedHit selected = default;
            float multiplier = 1;
            bool headshot = false;
            foreach (var hit in hits)
            {
                if (hit.Distance >= nearest) continue;
                if (isRound && hit.Collider != null && hit.Collider.CompareTag("BallisticIgnore")) continue;
                var target = hit.Hitbox?.Root?.GetComponent<FusionSandboxActor>();
                if (target != null)
                {
                    if (target == shooter || !target.TryGetHitRegion(hit.Hitbox, shooter.IsBot,
                        out float candidateMultiplier, out bool candidateHeadshot)) continue;
                    multiplier = candidateMultiplier;
                    headshot = candidateHeadshot;
                }
                else if (hit.Collider != null && hit.Collider.GetComponentInParent<FusionSandboxActor>() != null)
                {
                    continue;
                }
                nearest = hit.Distance;
                victim = target;
                terrain = hit.Collider;
                selected = hit;
            }

            if (victim != null)
            {
                if (isRound && (victim.IsBot || (!shooter.IsBot && shot.Arena.ShowGore)))
                    shot.Arena.PublishRoundImpact(RoundImpactKind.Blood, selected, victim);
                if (victim.Health > 0 && shot.Arena.CanFight)
                    victim.TakeWeaponDamage(shot.Damage, shooter, shot.Origin, shot.Weapon?.PresentationId ?? -1,
                        multiplier, headshot);
            }
            else if (terrain != null)
            {
                if (isRound && !terrain.CompareTag("Projectile"))
                    shot.Arena.PublishRoundImpact(terrain.tag switch
                    {
                        "SurfaceConcrete" => RoundImpactKind.Concrete,
                        "SurfaceTimber" => RoundImpactKind.Wood,
                        "SurfaceMetal" => RoundImpactKind.Metal,
                        "SurfaceSoil" => RoundImpactKind.Sand,
                        "SurfaceLiquid" => RoundImpactKind.Water,
                        _ => RoundImpactKind.Generic
                    }, selected, null);
                var surface = terrain.GetComponentInParent<FusionAnomalySurface>();
                if (surface != null) shot.Arena.HitAnomalySurface(surface, shooter, shot.Damage);
            }
            return !float.IsPositiveInfinity(nearest);
        }
    }
}
