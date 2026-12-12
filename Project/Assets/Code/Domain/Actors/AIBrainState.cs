namespace Resonance.Foundation
{
    public enum AIBrainState
    {
        Idle = 0,
        Patrolling = 1,
        Following = 2,
        Covering = 3,
        Looking = 4,
        Searching = 5,
        HoldingPosition = 6,
    }
    public enum AIBrainAction
    {
        Aggressive = 0,
        Passive = 1,
        Protective = 2,
    }
    public enum AICoverZone
    {
        ToPoint = 0,
        ToTarget = 1,
        ToRandomPoint = 2,
    }
    public enum AIOutOfRangeAction
    {
        SearchNewNearestTarget,
        KeepFollowingBasedOnState,
    }

    public enum AIBotWeaponSpread
    {
        Pro,
        Casual,
        Novice,
    }

    public enum AIGaze
    {
        Target,
        Path,
        HitDirection,
        PathToTarget,
    }

    public enum AIRemoteCallKind : byte
    {
        DestroyBot = 0,
        SyncTarget = 1,
        CrouchState = 2,
        Respawn = 3,
    }

    public enum BotKillPolicy
    {
        SameAsRealPlayers,
        OnlyAffectMatchScoreboard,
        DoNotCountAtAll,
    }
}
