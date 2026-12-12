namespace Resonance.Domain.Actors
{
    public enum LocomotionMode
    {
        Grounded,
        Airborne,
        Crouch,
        Slide,
        Ladder,
        LowGravity,
        Dive,
        Glide,
    }

    public static class LocomotionStateSelector
    {
        public static LocomotionMode Select(bool onLadder, bool grounded, bool crouching, bool sliding,
            bool diving, bool gliding, bool lowGravity)
        {
            if (onLadder) return LocomotionMode.Ladder;
            if (grounded)
            {
                if (sliding) return LocomotionMode.Slide;
                if (crouching) return LocomotionMode.Crouch;
                return LocomotionMode.Grounded;
            }
            if (diving) return LocomotionMode.Dive;
            if (gliding) return LocomotionMode.Glide;
            return lowGravity ? LocomotionMode.LowGravity : LocomotionMode.Airborne;
        }
    }
}
