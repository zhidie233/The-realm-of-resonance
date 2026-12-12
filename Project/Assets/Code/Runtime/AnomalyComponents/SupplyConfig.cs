using UnityEngine;
using UnityEngine.AddressableAssets;
namespace Resonance.Anomaly
{

    [CreateAssetMenu(fileName = "SupplyConfig", menuName = "项目/共振/SupplyConfig")]
    public class SupplyConfig : ScriptableObject
    {
        [System.Serializable]
        public struct Pack
        {
            public AssetReferenceGameObject prefab;
            public int health;
            public int ammunition;
            public int projectiles;
            public int weaponId;
        }

        public int supplyInterval = 50;
        [Header("掉落包裹")]
        [Tooltip("对应 LootDispatcher 中 AvailablePacks 的索引")]
        public int[] supplyPackIDs = new int[] { 0, 1 };
        public GameObject deliveryPrefab;
        public float deliverySeconds;
        public Pack[] packs;
    }
}
