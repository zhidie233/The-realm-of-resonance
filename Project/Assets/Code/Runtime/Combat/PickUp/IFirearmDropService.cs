using UnityEngine;

namespace Resonance.Combat
{
    internal interface IFirearmDropService
    {
        void ThrowGun(FirearmDrop drop);
    }

    internal struct FirearmDrop
    {
        internal int WeaponID;
        internal Vector3 Origin;
        internal Vector3 Direction;
        internal int Clips;
        internal int Bullets;
        internal bool AutoDestroy;
    }
}
