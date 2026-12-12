namespace Resonance.Domain.Match
{
    public enum FlagLocation
    {
        Home,
        Carried,
        Dropped,
    }

    public enum FlagInteraction
    {
        None,
        PickUp,
        Return,
    }

    public static class CaptureFlagRules
    {
        public static FlagInteraction Touch(FlagLocation location, bool ownTeam, bool alreadyCarrying)
        {
            if (location == FlagLocation.Carried) return FlagInteraction.None;
            if (ownTeam) return location == FlagLocation.Dropped ? FlagInteraction.Return : FlagInteraction.None;
            return alreadyCarrying ? FlagInteraction.None : FlagInteraction.PickUp;
        }

        public static bool CanCapture(FlagLocation ownFlagLocation, bool inOwnBase) =>
            ownFlagLocation == FlagLocation.Home && inOwnBase;
    }
}
