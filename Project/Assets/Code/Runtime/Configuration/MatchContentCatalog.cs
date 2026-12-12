using System;
using System.Collections.Generic;
using Resonance.Foundation;
using UnityEngine;
using UnityEngine.AddressableAssets;

namespace Resonance.Core
{
    [CreateAssetMenu(fileName = "MatchContent", menuName = "项目/Config/对局预加载")]
    public sealed class MatchContentCatalog : ScriptableObject
    {
        [Serializable]
        private sealed class Entry
        {
            public AssetReferenceGameObject prefab;
            public string scene;
            public GameMode[] modes;
        }

        [Serializable]
        public struct ImpactEffect
        {
            public AssetReferenceGameObject prefab;
            public int capacity;
        }

        [Serializable]
        public sealed class RoundEffects
        {
            public AssetReferenceGameObject tracer;
            public ImpactEffect[] impacts;
            public AssetReferenceGameObject mark;
            public AssetReferenceT<ScriptableObject> marksBySurface;
            public int markCapacity;
        }

        [Serializable]
        public struct WeaponPickups
        {
            public float throwForce;
            public float lifetime;
            public LayerMask layers;
            public float range;
            public Vector3 halfExtents;
            public int scanFrames;
            public float switchDelay;
            public Vector3 teamOneDropOffset;
            public Vector3 teamTwoDropOffset;
        }

        [SerializeField] private Entry[] entries = Array.Empty<Entry>();
        [SerializeField] private AssetReferenceT<ScriptableObject>[] configurations =
            Array.Empty<AssetReferenceT<ScriptableObject>>();
        [SerializeField] private AssetReferenceGameObject hudPrefab;
        [SerializeField] private RoundEffects roundEffects;
        [SerializeField] private WeaponPickups weaponPickups;
#if UNITY_EDITOR
        [SerializeField] private AssetReferenceGameObject[] legacyEffects = Array.Empty<AssetReferenceGameObject>();
        public IReadOnlyList<AssetReferenceGameObject> LegacyEffects => legacyEffects;
        public void SetRoundEffects(RoundEffects value) => roundEffects = value;
#endif

        public IReadOnlyList<AssetReferenceT<ScriptableObject>> Configurations => configurations;
        public AssetReferenceGameObject HudPrefab => hudPrefab;
        public RoundEffects RoundVisuals => roundEffects;
        public WeaponPickups WeaponPickupRules => weaponPickups;

        public IEnumerable<AssetReferenceGameObject> Select(string scene, GameMode? mode)
        {
            foreach (var entry in entries)
            {
                if (entry?.prefab == null) continue;
                if (!string.IsNullOrEmpty(scene) && !string.IsNullOrEmpty(entry.scene) && scene != entry.scene)
                    continue;
                if (mode.HasValue && entry.modes != null && entry.modes.Length > 0 &&
                    Array.IndexOf(entry.modes, mode.Value) < 0)
                    continue;
                yield return entry.prefab;
            }
        }
    }
}
