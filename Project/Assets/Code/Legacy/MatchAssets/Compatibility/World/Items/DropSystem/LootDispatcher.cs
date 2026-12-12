using UnityEngine;
using System.Collections.Generic;
using HashData = ExitGames.Client.Photon.Hashtable;
using Resonance.Foundation;
using Resonance.Core;
using Resonance.Multiplayer;
namespace Resonance.World
{
    public class LootDispatcher : MonoBehaviour
    {

        [Header("Delivery")]
        public GameObject DropDeliveryPrefab;
        public float DeliveryTime = 10;

        [Header("Available Kits")]
        public List<LootInfo> AvailablePacks = new List<LootInfo>();
        void OnEnable()
        {
            EventBus.Subscribe<AirSupplyRequestedEvent>(OnEvt_onAirSupply_SendDelivery);
            NetworkWrapper.AddNetworkCallback(NetProtocol.DropManager, OnNetworkMessage);
        }
        void OnDisable()
        {
            EventBus.Unsubscribe<AirSupplyRequestedEvent>(OnEvt_onAirSupply_SendDelivery);
            NetworkWrapper.RemoveNetworkCallback(OnNetworkMessage);
        }

        void OnNetworkMessage(HashData data)
        {
            var pack = AvailablePacks[(int)data["pack"]].Prefab;
            var delivery = Instantiate(DropDeliveryPrefab).GetComponent<LootDelivery>();
            delivery.Dispatch((Vector3)data["pos"], DeliveryTime);
            delivery.Play(() =>
            {
                delivery.Land();
                var item = Instantiate(pack, delivery.transform.position, Quaternion.identity);
                item.GetComponent<NetworkedItem>().OnLocalInstanced();
                Destroy(delivery.gameObject);
            });
        }
        public void SendDelivery(Vector3 position, int packID)
        {
            var data = NetPropertyStore.CreateBag();
            data.Add("pos", position);
            data.Add("pack", packID);

            NetworkWrapper.Instance.SendDataOverNetwork(NetProtocol.DropManager, data);
        }

        [System.Serializable]
        public class LootInfo
        {
            public string Name;
            public GameObject Prefab;
        }

        private void OnEvt_onAirSupply_SendDelivery(AirSupplyRequestedEvent e) => SendDelivery(e.Position, e.SupplyType);
    }
}
