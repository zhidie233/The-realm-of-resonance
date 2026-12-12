using Fusion;
using UnityEngine;

namespace Resonance.Multiplayer.Fusion
{
    public struct FusionSandboxInput : INetworkInput
    {
        public Vector2 Move;
        public Vector2 Aim;
        public float LookPitch;
        public NetworkBool Fire;
        public NetworkBool Suicide;
        public NetworkString<_32> PlayerName;
        public NetworkBool AimDownSights;
        public NetworkBool SwitchFireMode;
        public NetworkBool Jump;
        public NetworkBool Reload;
        public NetworkBool Sprint;
        public NetworkBool Crouch;
        public NetworkBool Stealth;
        public float Climb;
        public byte PlayerClass;
        public byte WeaponSlot;
        public sbyte WeaponCycle;
        public NetworkBool QuickMelee;
        public NetworkBool QuickThrow;
        public int WeaponPickupSerial;
    }
}
