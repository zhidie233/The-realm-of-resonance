using NUnit.Framework;
using Resonance.Domain.Actors;

namespace Resonance.Tests.EditMode
{
    public class LocomotionModeTests
    {
        [TestCase(true, false, false, false, 1f, LocomotionMode.Grounded)]
        [TestCase(false, false, false, false, 1f, LocomotionMode.Airborne)]
        [TestCase(true, true, false, false, 1f, LocomotionMode.Crouch)]
        [TestCase(true, true, true, false, 1f, LocomotionMode.Slide)]
        [TestCase(false, true, true, true, 0.4f, LocomotionMode.Ladder)]
        [TestCase(false, true, true, false, 0.4f, LocomotionMode.LowGravity)]
        public void ResolvesStanceAndTraversal(bool grounded, bool crouching, bool sliding,
            bool onLadder, float gravityScale, LocomotionMode expected)
        {
            Assert.That(LocomotionStateSelector.Select(onLadder, grounded, crouching, sliding, false, false, gravityScale < 1),
                Is.EqualTo(expected));
        }

        [TestCase(true, true, LocomotionMode.Dive)]
        [TestCase(false, true, LocomotionMode.Glide)]
        public void AirborneTraversalTakesPrecedenceOverLowGravity(bool diving, bool gliding, LocomotionMode expected)
        {
            Assert.That(LocomotionStateSelector.Select(false, false, false, false, diving, gliding, true),
                Is.EqualTo(expected));
        }
    }
}
