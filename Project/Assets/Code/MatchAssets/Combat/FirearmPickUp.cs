using System;
using UnityEngine;
using Resonance.Core;

namespace Resonance.Combat
{
    public class FirearmPickUp : MonoBehaviour
    {
        [Serializable]
        public class AmmoInformation
        {
            public int Bullets = 0;
            public int Clips = 0;
        }

        [FirearmID] public int WeaponID = 0;
        public AmmoInformation Ammunition;
        public bool AutoDestroy = true;

        public DetectMode m_DetectMode = DetectMode.Raycast;
        [HideInInspector]
        public bool PickupOnCollide = true;
        public float DestroyIn = 15f;
        public UnityEngine.Events.UnityEvent onPickUp;

        [System.Serializable]
        public enum DetectMode
        {
            Raycast,
            Trigger,
        }
    }
}
