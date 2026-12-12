using System;

namespace Resonance.Combat
{
    internal interface ITriggerModule
    {
        bool Accepts(bool held, float time);
    }

    internal sealed class WeaponTriggerModule : ITriggerModule
    {
        private readonly WeaponTrigger trigger;
        private float chargeStarted = -1;

        internal WeaponTriggerModule(WeaponTrigger trigger) => this.trigger = trigger;

        public bool Accepts(bool held, float time)
        {
            if (trigger == WeaponTrigger.Automatic) return held;
            if (trigger != WeaponTrigger.Charged) return !held;
            if (!held)
            {
                chargeStarted = time;
                return false;
            }
            if (chargeStarted < 0 || time - chargeStarted < 0.5f) return false;
            chargeStarted = -1;
            return true;
        }
    }

    internal interface IBallisticsModule
    {
        void Fire();
    }

    internal sealed class WeaponBallisticsModule : IBallisticsModule
    {
        private readonly Action fire;

        internal WeaponBallisticsModule(Action fire) => this.fire = fire;

        public void Fire() => fire();
    }
}
