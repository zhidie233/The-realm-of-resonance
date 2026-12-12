using Fusion;
using Resonance.Domain.Actors;
using UnityEngine;

namespace Resonance.Multiplayer.Fusion
{
    public sealed partial class FusionSandboxActor
    {
        private class GroundedState
        {
            private static readonly GroundedState Standing = new();
            private static readonly CrouchState Crouching = new();
            private static readonly SlideState Sliding = new();

            internal static GroundedState Select(bool crouching, bool sliding) =>
                LocomotionStateSelector.Select(onLadder: false, grounded: true, crouching, sliding,
                    diving: false, gliding: false, lowGravity: false) switch
                {
                    LocomotionMode.Slide => Sliding,
                    LocomotionMode.Crouch => Crouching,
                    _ => Standing,
                };

            internal virtual LocomotionMode Mode => LocomotionMode.Grounded;

            internal virtual float Speed(FusionSandboxActor actor, bool sprint) =>
                actor.Arena.UsesMap
                    ? actor.IsBot ? (sprint ? actor.Arena.BotRules.botRunSpeed : actor.Arena.BotRules.botWalkSpeed)
                        : (sprint ? actor.Arena.Movement.sprint : actor.Arena.Movement.walk)
                    : 5f;

            internal virtual Vector2 Direction(FusionSandboxActor actor, Vector2 input) => input;

            internal virtual float TakeoffSpeed(FusionSandboxActor actor, bool jump) =>
                jump ? Mathf.Max(0, actor.attributes.Evaluate(GameplayAttribute.JumpSpeed, actor.Arena.JumpSpeed)) : 0;
        }

        private class CrouchState : GroundedState
        {
            internal override LocomotionMode Mode => LocomotionMode.Crouch;

            internal override float Speed(FusionSandboxActor actor, bool sprint) =>
                actor.IsBot ? actor.Arena.BotRules.botCrouchSpeed : actor.Arena.Movement.crouch;

            internal override float TakeoffSpeed(FusionSandboxActor actor, bool jump) => 0;

            internal static bool CannotStand(FusionSandboxActor actor, Vector3 position, float standingHeight)
            {
                var arena = actor.Arena;
                float rise = standingHeight - arena.Movement.crouchHeight;
                var crown = position + Vector3.up * Mathf.Max(0, arena.Movement.crouchHeight - 0.35f);
                return rise > 0 && actor.Runner.GetPhysicsScene().SphereCast(crown, 0.34f, Vector3.up,
                    out _, rise * 2, arena.WorldCollision, QueryTriggerInteraction.Ignore);
            }
        }

        private sealed class SlideState : CrouchState
        {
            internal override LocomotionMode Mode => LocomotionMode.Slide;

            internal override float Speed(FusionSandboxActor actor, bool sprint) => actor.Arena.Movement.slide;

            internal override Vector2 Direction(FusionSandboxActor actor, Vector2 input) => actor.SlideDirection;

            internal static bool Update(FusionSandboxActor actor, Vector2 move, bool sprint, bool crouch)
            {
                var arena = actor.Arena;
                var runner = actor.Runner;
                bool crouchPressed = crouch && !actor.CrouchHeld;
                actor.CrouchHeld = crouch;
                if (arena.UsesMap && arena.Movement.canSlide && sprint && crouchPressed && move.sqrMagnitude > 0.05f &&
                    actor.VerticalSpeed == 0 && actor.SlideCooldown.ExpiredOrNotRunning(runner))
                {
                    actor.SlideDirection = move.normalized;
                    actor.SlideTimer = TickTimer.CreateFromSeconds(runner, arena.Movement.slideTime);
                    actor.SlideCooldown = TickTimer.CreateFromSeconds(runner, arena.Movement.slideCooldown);
                }

                return actor.SlideTimer.IsRunning && !actor.SlideTimer.Expired(runner);
            }
        }

        private class AirborneState
        {
            private static readonly AirborneState InAir = new();
            private static readonly LowGravityState InLowGravity = new();

            internal static AirborneState Select(bool lowGravity) => lowGravity ? InLowGravity : InAir;

            internal virtual LocomotionMode Mode => LocomotionMode.Airborne;

            internal float GetVerticalSpeed(FusionSandboxActor actor) =>
                actor.VerticalSpeed - 18f * actor.attributes.Evaluate(GameplayAttribute.Gravity, 1f) *
                    actor.Runner.DeltaTime;
        }

        private sealed class LowGravityState : AirborneState
        {
            internal override LocomotionMode Mode => LocomotionMode.LowGravity;
        }

        private static class LadderState
        {
            internal static bool Move(FusionSandboxActor actor, float climb, bool jump)
            {
                var arena = actor.Arena;
                var runner = actor.Runner;
                var body = actor.transform;
                climb = float.IsFinite(climb) ? Mathf.Clamp(climb, -1f, 1f) : 0;
                if (actor.LadderNumber == 0)
                {
                    if (!actor.LadderCooldown.ExpiredOrNotRunning(runner) || Mathf.Abs(climb) < 0.2f ||
                        !arena.TryFindLadder(body.position, out var index)) return false;
                    actor.LadderNumber = index + 1;
                }

                var ladder = arena.GetLadder(actor.LadderNumber - 1);
                float height = arena.Movement.standingHeight;
                Vector3 bottom = ladder.bottom.transform.position + Vector3.up * height;
                Vector3 top = ladder.top.transform.position + Vector3.up * height;
                var axis = top - bottom;
                if (axis.sqrMagnitude < 0.01f)
                {
                    actor.LadderNumber = 0;
                    return false;
                }

                float fraction = Mathf.Clamp01(Vector3.Dot(body.position - ladder.offset - bottom, axis) / axis.sqrMagnitude);
                float next = fraction + climb * arena.Movement.climb * runner.DeltaTime / axis.magnitude;
                if (jump || next > 1 || next < 0)
                {
                    actor.LadderNumber = 0;
                    actor.LadderCooldown = TickTimer.CreateFromSeconds(runner, 1.5f);
                    if (jump)
                    {
                        actor.LadderExitVelocity = -body.forward * 20f;
                        actor.VerticalSpeed = GroundedState.Select(false, false).TakeoffSpeed(actor, true);
                    }
                    else
                    {
                        body.position = next > 1 ? top : bottom;
                        actor.VerticalSpeed = 0;
                    }
                    return false;
                }

                body.position = Vector3.Lerp(bottom, top, next) + ladder.offset;
                actor.JumpMomentum = Vector3.zero;
                var facing = ladder.facing;
                facing.y = 0;
                if (facing.sqrMagnitude > 0)
                    body.rotation = Quaternion.Slerp(body.rotation, Quaternion.LookRotation(facing), runner.DeltaTime * 5f);
                actor.LadderExitVelocity = Vector3.zero;
                actor.VerticalSpeed = 0;
                actor.CrouchedBody = false;
                actor.MovementMode = LocomotionMode.Ladder;
                return true;
            }
        }
    }
}
