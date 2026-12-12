using UnityEditor;
using UnityEngine;
using Resonance.Foundation;
using Resonance.Multiplayer;
namespace Resonance.Core
{

    public class NetworkedItem : MonoBehaviour
    {
        public ItemAuthority itemAuthority = ItemAuthority.All;
        [GameToggle] public bool isSceneItem = false;

        [SerializeField, HideInInspector]
        private bool isInitialized = false;

        public int OwnerActorID { get; set; } = -1;

        [SerializeField, HideInInspector]
        private string m_itemName;
        public string ItemName
        {
            get
            {
                if (string.IsNullOrEmpty(m_itemName))
                {
                    m_itemName = $"{gameObject.name.Replace(" (Clone)", "")} [{StringHelpers.GenerateKey()}]";
                }
                return m_itemName;
            }
            set => m_itemName = value;
        }

        private void Start()
        {
            Init();
        }

        public void OnLocalInstanced()
        {
            m_itemName = string.Empty;
            isInitialized = false;
        }
        void Init()
        {
            if (isInitialized)
            {
                PickupSpawner.Instance.PoolItem(m_itemName, this);
                return;
            }

            string prefabName = gameObject.name.Replace(" (Clone)", "");
            gameObject.name = ItemName;
            OwnerActorID = NetworkWrapper.LocalPlayer.ActorNumber;
            isInitialized = true;
            PickupSpawner.Instance.PoolItem(ItemName, this);
            var data = NetPropertyStore.CreateBag();
            data.Add("prefab", prefabName);
            data.Add("name", ItemName);
            data.Add("actorID", OwnerActorID);
            data.Add("position", transform.position);
            data.Add("rotation", transform.rotation);
            NetworkWrapper.Instance.SendDataOverNetwork(NetProtocol.NetworkItemInstance, data);
        }
        public void OnNetworkInstance(ExitGames.Client.Photon.Hashtable data)
        {
            isSceneItem = false;
            ItemName = (string)data["name"];
            OwnerActorID = (int)data["actorID"];

            gameObject.name = ItemName;
            isInitialized = true;
        }
        public void DestroySync()
        {
            if (!isAuthorized()) return;

            var data = NetPropertyStore.CreateBag();
            data.Add("name", ItemName);
            data.Add("active", -1);

            NetworkWrapper.Instance.SendDataOverNetwork(NetProtocol.NetworkItemChange, data);
        }
        public void SetActiveSync(bool active)
        {
            if (!isAuthorized()) return;
            var data = NetPropertyStore.CreateBag();
            data.Add("name", ItemName);
            data.Add("active", active ? 1 : 0);

            NetworkWrapper.Instance.SendDataOverNetwork(NetProtocol.NetworkItemChange, data);
        }

        public bool isAuthorized()
        {
            if (itemAuthority == ItemAuthority.All) return true;
            if (itemAuthority == ItemAuthority.MasterClientOnly) return NetworkWrapper.IsMasterClient;
            return NetworkWrapper.LocalPlayer.ActorNumber == OwnerActorID;
        }

    #if UNITY_EDITOR
        private void OnValidate()
        {
            if (!isSceneItem) { isInitialized = false; }
            if (Application.isPlaying || !isSceneItem || PickupSpawner.Instance == null) return;

            EditorValidateName();
        }

        public void EditorValidateName()
        {
            if (string.IsNullOrEmpty(m_itemName))
            {
                m_itemName = ItemName;
                gameObject.name = m_itemName;
                isInitialized = true;
            }
            else if (gameObject.name.Contains("("))
            {
                int io = gameObject.name.LastIndexOf('[');
                m_itemName = "";
                if (io != -1)
                {
                    string baseName = gameObject.name.Substring(0, io - 1);
                    gameObject.name = baseName;
                }
                else
                {
                    gameObject.name = "New Item";
                }
                m_itemName = ItemName;
                m_itemName = m_itemName.Replace("(", "");
                m_itemName = m_itemName.Replace(")", "");
                gameObject.name = m_itemName;
                isInitialized = true;
                EditorUtility.SetDirty(this);
            }
        }
    #endif

        [System.Serializable]
        public enum ItemAuthority
        {
            All = 0,
            CreatorOnly,
            MasterClientOnly
        }
    }
}
