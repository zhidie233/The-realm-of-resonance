using Resonance.Domain.Actors;
using Resonance.Foundation;

using Resonance.Multiplayer;
namespace Resonance.Actors
{
    public partial class PlayerLocomotionController
    {
        private static readonly ILocomotionState[] states =
        {
            new Grounded(), new Airborne(), new Crouch(), new Slide(), new Ladder(), new LowGravity(),
            new Dive(), new Glide()
        };

        private float EffectiveGravity => Attributes.Evaluate(GameplayAttribute.Gravity, m_GravityMultiplier);

        private void StepLocomotion()
        {
            var current = State;
            var mode = LocomotionStateSelector.Select(
                isClimbing && _ladder != null, _characterController.isGrounded,
                current == PlayerState.Crouching, current == PlayerState.Sliding,
                current == PlayerState.Dropping, current == PlayerState.Gliding,
                Attributes.HasTag(GameplayTag.LowGravity));
            states[(int)mode].Step(this);
        }

        private interface ILocomotionState
        {
            void Step(PlayerLocomotionController actor);
        }

        private sealed class Grounded : ILocomotionState
        {
            public void Step(PlayerLocomotionController actor) => actor.MoveGrounded();
        }

        private sealed class Airborne : ILocomotionState
        {
            public void Step(PlayerLocomotionController actor) => actor.OnAir(actor.EffectiveGravity);
        }

        private sealed class Crouch : ILocomotionState
        {
            public void Step(PlayerLocomotionController actor) => actor.MoveGrounded();
        }

        private sealed class Slide : ILocomotionState
        {
            public void Step(PlayerLocomotionController actor) => actor.MoveGrounded();
        }

        private sealed class Ladder : ILocomotionState
        {
            public void Step(PlayerLocomotionController actor) => actor.OnClimbing();
        }

        private sealed class LowGravity : ILocomotionState
        {
            public void Step(PlayerLocomotionController actor) => actor.OnAir(actor.EffectiveGravity);
        }

        private sealed class Dive : ILocomotionState
        {
            public void Step(PlayerLocomotionController actor) => actor.OnDropping();
        }

        private sealed class Glide : ILocomotionState
        {
            public void Step(PlayerLocomotionController actor) => actor.OnGliding();
        }
    }
}
