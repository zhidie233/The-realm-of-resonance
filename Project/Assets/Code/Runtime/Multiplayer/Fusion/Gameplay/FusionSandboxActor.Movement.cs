using Fusion;
using Resonance.Domain.Actors;
using UnityEngine;

namespace Resonance.Multiplayer.Fusion
{
    public sealed partial class FusionSandboxActor
    {
        private const float BodyCollisionRadius = 0.35f;
        private const float GroundProbeLift = 0.45f;
        private const float GroundSnapDistance = 0.14f;

        [Networked] public LocomotionMode MovementMode { get; private set; }
        [Networked] public int Landings { get; private set; }
        [Networked] private NetworkBool CrouchedBody { get; set; }
        public bool IsCrouched => CrouchedBody;
        [Networked] internal NetworkBool IsStealth { get; private set; }
        private bool sprinting;
        internal bool IsSprinting => sprinting;
        internal bool OnLadder => LadderNumber > 0;
        internal bool WeaponsHiddenOnLadder => OnLadder && Arena.GetLadder(LadderNumber - 1).hideWeapons;
        internal float BodyHalfHeight => CrouchedBody ? Arena.Movement.crouchHeight : Arena.Movement.standingHeight;
        [Networked] private NetworkBool CrouchHeld { get; set; }
        [Networked] private TickTimer SlideTimer { get; set; }
        [Networked] private TickTimer SlideCooldown { get; set; }
        [Networked] private Vector2 SlideDirection { get; set; }
        [Networked] private int LadderNumber { get; set; }
        [Networked] private TickTimer LadderCooldown { get; set; }
        [Networked] private Vector3 LadderExitVelocity { get; set; }
        [Networked] private Vector3 JumpMomentum { get; set; }
        [Networked] private NetworkBool TouchedGround { get; set; }
        [Networked] private float AirbornePeak { get; set; }
        [Networked] private float LastLandingTime { get; set; }

        private float EyeOffset => CrouchedBody ? 0.43f : 0.67f;
        public float EyeHeightFromFeet => BodyHalfHeight + EyeOffset;
        internal Vector3 EyePosition => transform.position + Vector3.up * EyeOffset;

        private bool MoveActor(Vector2 move, bool jump = false, bool sprint = false, bool crouch = false, float climb = 0,
            bool stealth = false)
        {
            if (Arena.UsesMap && LadderState.Move(this, climb, jump))
            {
                IsStealth = false;
                sprinting = false;
                if (HasStateAuthority) ResetFall(transform.position.y - Arena.Movement.standingHeight);
                return true;
            }
            var position = transform.position;

            bool onGround = MovementMode is LocomotionMode.Grounded or LocomotionMode.Crouch or LocomotionMode.Slide;
            var heading = transform.forward;
            var movement = Arena.Movement;
            sprint = sprint && (IsBot || onGround && Vector2.Dot(move, new Vector2(heading.x, heading.z)) > 0.1f);
            bool sliding = SlideState.Update(this, move, sprint, crouch);
            bool lowStance = Arena.UsesMap && (crouch || sliding);
            float standingHeight = Arena.UsesMap ? Arena.Movement.standingHeight : 0.9f;
            if (Arena.UsesMap && CrouchedBody && !lowStance)
                lowStance = CrouchState.CannotStand(this, position, standingHeight);

            var previousHeight = CrouchedBody ? Arena.Movement.crouchHeight : standingHeight;
            float height = lowStance ? Arena.Movement.crouchHeight : standingHeight;
            CrouchedBody = lowStance;
            sprinting = sprint && !lowStance;
            if (Arena.UsesMap) contactCapsule.height = height * 2;
            var stance = GroundedState.Select(lowStance, sliding);
            IsStealth = Arena.UsesMap && Arena.Movement.canStealth && stealth && !sprint && !lowStance && onGround;
            float speed = attributes.Evaluate(GameplayAttribute.MovementSpeed,
                IsStealth ? Arena.Movement.stealth : stance.Speed(this, sprint));
            move = stance.Direction(this, move);
            var direction = new Vector3(move.x, 0, move.y);
            var steering = direction;
            if (Arena.UsesMap && !IsBot && !onGround)
            {
                steering -= heading * Mathf.Min(0, Vector3.Dot(steering, heading));
                steering = (steering + JumpMomentum) * movement.airControl;
            }
            var step = steering * (speed * Runner.DeltaTime);
            step += LadderExitVelocity * Runner.DeltaTime;
            var stancePosition = position + Vector3.up * (height - previousHeight);
            var next = stancePosition + step;
            if (!Arena.UsesMap)
            {
                next.x = Mathf.Clamp(next.x, -12, 12);
                next.z = Mathf.Clamp(next.z, -12, 12);
                transform.position = next;
                return true;
            }

            var physics = Runner.GetPhysicsScene();
            int mask = Arena.WorldCollision;
            var capsuleExtent = Vector3.up * Mathf.Max(0, height - 0.46f);
            bool blocked = step.sqrMagnitude > 0 && physics.CapsuleCast(stancePosition - capsuleExtent,
                stancePosition + capsuleExtent, BodyCollisionRadius, step.normalized, out _, step.magnitude,
                mask, QueryTriggerInteraction.Ignore);
            bool steppedUp = false;
            if (blocked)
            {
                if (onGround && TryStepUp(physics, stancePosition, capsuleExtent, step, height, mask, out var stepped))
                {
                    next = stepped;
                    blocked = false;
                    steppedUp = true;
                }
                else next = stancePosition;
            }

            var airborne = AirborneState.Select(attributes.HasTag(GameplayTag.LowGravity));
            float nextVerticalSpeed = airborne.GetVerticalSpeed(this);
            float groundReach = Mathf.Max(GroundSnapDistance, -nextVerticalSpeed * Runner.DeltaTime);
            float groundY = next.y - height;
            bool grounded = VerticalSpeed <= 0 && (steppedUp ||
                TryFindWalkableGround(physics, next, height, groundReach, mask, out groundY));
            if (grounded)
            {
                LadderExitVelocity = Vector3.zero;
                if (HasStateAuthority) ApplyLanding(groundY);
                next.y = groundY + height;
                VerticalSpeed = stance.TakeoffSpeed(this, jump);
                JumpMomentum = VerticalSpeed > 0 ? direction * movement.jumpMomentum : Vector3.zero;
                MovementMode = VerticalSpeed <= 0 ? stance.Mode : airborne.Mode;
                if (VerticalSpeed > 0) sprinting = false;
            }
            else
            {
                sprinting = false;
                IsStealth = false;
                float decay = Runner.DeltaTime * movement.momentumDecay;
                LadderExitVelocity = Vector3.Lerp(LadderExitVelocity, Vector3.zero, decay);
                JumpMomentum = Vector3.Lerp(JumpMomentum, Vector3.zero, decay);
                if (HasStateAuthority) AirbornePeak = Mathf.Max(AirbornePeak, stancePosition.y - height);
                VerticalSpeed = nextVerticalSpeed;
                MovementMode = airborne.Mode;
            }

            if (VerticalSpeed > 0 && physics.Raycast(next + Vector3.up * (height - 0.06f), Vector3.up, out _,
                VerticalSpeed * Runner.DeltaTime, mask, QueryTriggerInteraction.Ignore))
                VerticalSpeed = 0;

            next.y += VerticalSpeed * Runner.DeltaTime;
            transform.position = next;
            if (HasStateAuthority && next.y < -100f)
                FlagDeath(null);
            return !blocked;
        }

        private static bool TryFindWalkableGround(PhysicsScene physics, Vector3 position, float height,
            float reach, int mask, out float groundY)
        {
            var feet = position - Vector3.up * height;
            var footProbe = feet + Vector3.up * (BodyCollisionRadius + GroundProbeLift);
            if (physics.SphereCast(footProbe, BodyCollisionRadius, Vector3.down, out var ground,
                GroundProbeLift + reach, mask, QueryTriggerInteraction.Ignore) && ground.normal.y > 0.5f)
            {
                groundY = ground.point.y;
                return true;
            }

            bool found = physics.Raycast(position + Vector3.up * GroundProbeLift, Vector3.down, out ground,
                height + GroundProbeLift + reach, mask, QueryTriggerInteraction.Ignore) && ground.normal.y > 0.5f;
            groundY = ground.point.y;
            return found;
        }

        private bool TryStepUp(PhysicsScene physics, Vector3 origin, Vector3 extent, Vector3 step,
            float height, int mask, out Vector3 next)
        {
            next = origin;
            float maxRise = Arena.Movement.stepOffset;
            if (maxRise <= 0 || physics.CapsuleCast(origin - extent, origin + extent, BodyCollisionRadius,
                    Vector3.up, out _, maxRise, mask, QueryTriggerInteraction.Ignore)) return false;
            var raised = origin + Vector3.up * maxRise;
            if (physics.CapsuleCast(raised - extent, raised + extent, BodyCollisionRadius, step.normalized,
                    out _, step.magnitude, mask, QueryTriggerInteraction.Ignore)) return false;
            var destination = raised + step;
            if (!physics.Raycast(destination + step.normalized * 0.35f, Vector3.down, out var floor, height + maxRise,
                    mask, QueryTriggerInteraction.Ignore) || floor.normal.y <= 0.5f) return false;
            float y = floor.point.y + height;
            float rise = y - origin.y;
            if (rise <= 0 || rise > maxRise) return false;
            destination.y = y;
            next = destination;
            return true;
        }

        private void ApplyLanding(float groundY)
        {
            bool landed = MovementMode is LocomotionMode.Airborne or LocomotionMode.LowGravity;
            float now = (float)Runner.SimulationTime;
            var profile = Arena.Movement;
            var input = new FallEvaluationInput(groundY, AirbornePeak, AirbornePeak, 1,
                Arena.FallDamageEnabled && Arena.CanFight, TouchedGround, landed, false, now, LastLandingTime,
                profile.safeFallDistance, profile.deathFallDistance);
            var result = FallDamageCalculator.Evaluate(input);
            if (landed && result.FallDistance > 0.05f) Landings++;
            if (result.ShouldApplyDamage)
            {
                ApplyDamage(result.Damage, directionOrigin: transform.position - transform.TransformVector(new Vector3(0, 5, 1)),
                    fall: true);
                if (Health == 0) Arena.PublishNotice(MatchNotice.Fall, this);
            }
            if (result.ShouldUpdateFallingTime) LastLandingTime = now;
            TouchedGround = true;
            AirbornePeak = groundY;
        }

        private void ResetFall(float groundY)
        {
            TouchedGround = false;
            AirbornePeak = groundY;
            LastLandingTime = float.NegativeInfinity;
        }
    }
}
