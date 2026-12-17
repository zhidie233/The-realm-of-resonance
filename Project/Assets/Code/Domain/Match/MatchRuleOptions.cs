using System;

namespace Resonance.Domain.Match
{
    [Serializable, Flags]
    public enum SwapOnPickup
    {
        Always = 0,
        OnlyOnEmptySlots = 1,
        OnlyOnReplacements = 2,
        Never = 3,
    }

    public enum DeathCamType
    {
        OrbitTarget = 0,
        WatchBody = 1,
    }

    [Serializable]
    public enum LeaveSpectatorModeAction
    {
        AllowSelectTeam = 0,
        ReturnToLobby = 1,
    }

    public enum KillReportWeaponShowMode
    {
        WeaponName = 0,
        WeaponIcon = 1,
    }

    [Serializable]
    public enum KillNoticeMode
    {
        Queue = 0,
        List = 1,
        Custom = 2,
    }
}
