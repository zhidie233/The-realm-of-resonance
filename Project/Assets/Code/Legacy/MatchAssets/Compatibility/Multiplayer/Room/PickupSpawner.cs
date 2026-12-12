using System.Collections.Generic;
using UnityEngine;
using Resonance.Core;
namespace Resonance.Multiplayer
{
    public class PickupSpawner : NetworkActorBehaviour
    {
        private static PickupSpawner _instance;
        public static PickupSpawner Instance
        {
            get
            {
                if (_instance == null) { _instance = FindObjectOfType<PickupSpawner>(); }
                return _instance;
            }
        }

        [Header("Network Prefabs")]
        public List<NetworkedItem> networkItemsPrefabs = new List<NetworkedItem>();

        [Header("Settings")]
        public float respawnItemsAfter = 12;
        private Dictionary<string, NetworkedItem> networkItemsPool = new Dictionary<string, NetworkedItem>();
        private List<RespawnItems> respawnItems = new List<RespawnItems>();

        protected virtual void OnEnable()
        {
            if (!NetworkWrapper.IsConnected) return;

            NetworkWrapper.Instance.AddCallback(NetProtocol.NetworkItemInstance, OnNetworkItemInstance);
            NetworkWrapper.Instance.AddCallback(NetProtocol.NetworkItemChange, OnNetworkItemChange);
        }

        protected virtual void OnDisable()
        {
            NetworkWrapper.Instance?.RemoveCallback(OnNetworkItemInstance);
            NetworkWrapper.Instance?.RemoveCallback(OnNetworkItemChange);
        }

        void OnNetworkItemInstance(ExitGames.Client.Photon.Hashtable data)
        {
            int actorID = (int)data["actorID"];
            if (NetworkWrapper.LocalPlayer.ActorNumber == actorID) return;

            string prefabName = (string)data["prefab"];
            NetworkedItem prefab = networkItemsPrefabs.Find(x =>
            {
                return (x != null && x.gameObject.name == prefabName);
            });

            if (prefab == null)
            {
                Debug.LogWarning($"网络预制体 {prefabName} 未登记在场景的 PickupSpawner 中。");
                return;
            }

            prefab = Instantiate(prefab.gameObject, (Vector3)data["position"], (Quaternion)data["rotation"]).GetComponent<NetworkedItem>();
            prefab.OnNetworkInstance(data);
            PoolItem(prefabName, prefab);
        }

        public void PoolItem(string itemName, NetworkedItem item)
        {
            if (networkItemsPool.ContainsKey(itemName)) return;
            networkItemsPool.Add(itemName, item);
        }
        void OnNetworkItemChange(ExitGames.Client.Photon.Hashtable data)
        {
            string itemName = (string)data["name"];

            if (!networkItemsPool.ContainsKey(itemName))
            {
                Debug.LogWarning($"未找到网络物品 {itemName}，可能在玩家进入房间前已生成。");
                return;
            }

            int state = (int)data["active"];
            if (state == -1)
            {
                if (networkItemsPool[itemName] != null) Destroy(networkItemsPool[itemName].gameObject);
                networkItemsPool.Remove(itemName);
            }
            else
            {
                networkItemsPool[itemName].gameObject.SetActive(state == 1 ? true : false);
            }
        }

        private float _slowTickTimer;
        private void Update()
        {
            if ((_slowTickTimer += Time.deltaTime) >= 0.5f) { _slowTickTimer = 0f; OnSlowUpdate(); }
        }

        private void OnSlowUpdate()
        {
            CheckTimers();
        }

        void CheckTimers()
        {
            if (respawnItems.Count <= 0) return;

            int c = respawnItems.Count;
            for (int i = c - 1; i >= 0; i--)
            {
                if (Time.time - respawnItems[i].AddedTime >= respawnItems[i].RespawnAfter)
                {
                    respawnItems[i].Item.SetActiveSync(true);
                    respawnItems.RemoveAt(i);
                }
            }
        }
        public void RespawnAfter(NetworkedItem item, float respawnAfter = 0)
        {
            respawnItems.Add(new RespawnItems()
            {
                Item = item,
                AddedTime = Time.time,
                RespawnAfter = respawnAfter <= 0 ? respawnItemsAfter : respawnAfter
            });
            item.SetActiveSync(false);
        }

        public class RespawnItems
        {
            public float AddedTime;
            public float RespawnAfter;
            public NetworkedItem Item;
        }
    }
}
