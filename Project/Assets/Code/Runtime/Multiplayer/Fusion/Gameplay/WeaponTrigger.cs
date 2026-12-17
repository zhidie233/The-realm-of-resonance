using System.Collections.Generic;
using Fusion;
using Resonance.Combat;

namespace Resonance.Multiplayer.Fusion
{
    internal struct TriggerState
    {
        internal int BurstRemaining;
        internal TickTimer Charge;
        internal bool ChargeReleased;
    }

    internal interface ITriggerModule
    {
        bool WantsShot(WeaponDefinition weapon, bool held, bool pressed, NetworkRunner runner,
            ref TriggerState state);

        void CommitShot(ref TriggerState state);
    }

    internal static class WeaponTrigger
    {
        private static readonly Dictionary<WeaponTriggerType, ITriggerModule> Modules =
            new Dictionary<WeaponTriggerType, ITriggerModule>
            {
                [WeaponTriggerType.Single] = new ImmediateTrigger(repeat: false),
                [WeaponTriggerType.Automatic] = new ImmediateTrigger(repeat: true),
                [WeaponTriggerType.Burst] = new BurstTrigger(),
                [WeaponTriggerType.Charged] = new ChargedTrigger()
            };

        internal static ITriggerModule For(WeaponTriggerType mode) => Modules[mode];

        internal static float GetShotInterval(float baseInterval, float fireRateMultiplier) =>
            baseInterval / System.Math.Max(0.01f, fireRateMultiplier);

        private sealed class ImmediateTrigger : ITriggerModule
        {
            private readonly bool repeat;

            internal ImmediateTrigger(bool repeat) => this.repeat = repeat;

            public bool WantsShot(WeaponDefinition weapon, bool held, bool pressed, NetworkRunner runner,
                ref TriggerState state) => repeat ? held : pressed;

            public void CommitShot(ref TriggerState state) { }
        }

        private sealed class BurstTrigger : ITriggerModule
        {
            public bool WantsShot(WeaponDefinition weapon, bool held, bool pressed, NetworkRunner runner,
                ref TriggerState state)
            {
                if (pressed && state.BurstRemaining == 0)
                    state.BurstRemaining = weapon.BurstShotCount;
                return state.BurstRemaining > 0;
            }

            public void CommitShot(ref TriggerState state) => state.BurstRemaining--;
        }

        private sealed class ChargedTrigger : ITriggerModule
        {
            public bool WantsShot(WeaponDefinition weapon, bool held, bool pressed, NetworkRunner runner,
                ref TriggerState state)
            {
                if (!held)
                {
                    state.Charge = TickTimer.None;
                    state.ChargeReleased = false;
                    return false;
                }

                if (pressed) state.Charge = TickTimer.CreateFromSeconds(runner, weapon.ChargeSeconds);
                return !state.ChargeReleased && state.Charge.Expired(runner);
            }

            public void CommitShot(ref TriggerState state) => state.ChargeReleased = true;
        }
    }
}
