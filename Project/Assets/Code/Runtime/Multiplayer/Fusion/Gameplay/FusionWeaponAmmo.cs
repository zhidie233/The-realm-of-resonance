using Fusion;
using Resonance.Domain.Combat;

namespace Resonance.Multiplayer.Fusion
{
    internal sealed class FusionWeaponAmmo
    {
        private readonly IAmmoModule module = new AmmoInventoryModel();

        internal (int Magazine, int Reserve, TickTimer Timer) StepReload(
            NetworkRunner runner, AmmoStorageMode mode, int magazine, int reserve, int capacity, TickTimer timer,
            bool reloadHeld, float reloadSeconds)
        {
            module.Configure(mode, capacity, 0, true);
            module.CurrentMagazine = magazine;
            module.ReserveCount = reserve;
            if (timer.Expired(runner))
            {
                module.FillMagazine(capacity);
                timer = TickTimer.None;
            }

            if (reloadHeld && module.CanReload(capacity, false, timer.IsRunning, false, false))
            {
                module.ConsumeClipOnReloadStart();
                timer = TickTimer.CreateFromSeconds(runner, reloadSeconds);
            }

            return (module.CurrentMagazine, module.ReserveCount, timer);
        }

        internal static bool TrySpendRound(int magazine, bool usesAmmunition, out int remaining)
        {
            remaining = magazine;
            if (!usesAmmunition) return true;
            if (magazine <= 0) return false;
            remaining--;
            return true;
        }
    }
}
