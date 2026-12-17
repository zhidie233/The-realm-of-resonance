using System;
using UnityEngine;

namespace Resonance.Multiplayer.Fusion
{
    public sealed class BodyHitboxes : MonoBehaviour
    {
        [Serializable]
        public struct Region
        {
            public HumanBodyBones bone;
            public Collider collider;
            public float multiplier;
        }

        [SerializeField] private Region[] regions;
        public Region[] Regions => regions;
    }
}
