namespace Resonance.Domain.Combat
{
    public interface IAmmoModule
    {
        int CurrentMagazine { get; set; }
        int ReserveCount { get; set; }
        bool HasInfiniteAmmo { get; }
        void Configure(AmmoStorageMode mode, int magazineCapacity, int initialClips, bool isInitialSetup);
        void SetInfiniteAmmo(bool infinite, int magazineCapacity);
        void FillMagazine(int magazineCapacity);
        void ConsumeClipOnReloadStart();
        void AddSingleRound(int count);
        int CalculateSplitReloadRounds(int magazineCapacity);
        AmmoPickupResult TryPickUpAmmo(int bullets, int projectiles, int suppliedWeaponId, int currentWeaponId,
            bool isKnife, bool isGrenade, int magazineCapacity, int maxClips);
        bool CanReload(int magazineCapacity, bool isRunning, bool isReloading, bool isKnife, bool fireRatePassed);
        bool CanBeTaken(bool allowWhenEmpty);
        bool IsOutOfAmmo();
        int GetCompactClips(int magazineCapacity);
    }
}
