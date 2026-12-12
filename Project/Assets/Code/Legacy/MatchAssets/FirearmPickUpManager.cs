using UnityEngine;
using Hashtable = ExitGames.Client.Photon.Hashtable;
using Resonance.Foundation;
using Resonance.Core;
using Resonance.Multiplayer;
namespace Resonance.Combat
{

    [UnityEngine.Scripting.APIUpdating.MovedFrom(true, sourceAssembly: "Resonance.Runtime")]
    public class FirearmPickUpManager : NetworkActorBehaviour, IFirearmDropService
    {
        public struct PickUpData
        {
            public string Identifier;
            public int WeaponID;
            public FirearmPickUp.AmmoInformation Ammunition;
        }

        public FirearmPickUp LastTrigger { get; set; }

        private static FirearmPickUpManager _instance;
        public static FirearmPickUpManager Instance
        {
            get
            {
                if (_instance == null) { _instance = FindObjectOfType<FirearmPickUpManager>(); }
                return _instance;
            }
        }

        [Range(100,500)] public float ForceImpulse = 350;

        private void OnEnable()
        {
            NetworkWrapper.Instance.AddCallback(NetProtocol.WeaponPickUpEvent, OnNetworkCall);
        }

        private void OnDisable()
        {
            if (NetworkWrapper.Instance != null)
            NetworkWrapper.Instance.RemoveCallback(OnNetworkCall);
        }

        void OnNetworkCall(Hashtable data)
        {
            int code = (int)data["type"];
            if (code == 0)
            {
                NetworkPickUp(data);
            }
            else if (code == 1)
            {
                NetworkInstanceWeapon(data);
            }
        }
        void IFirearmDropService.ThrowGun(FirearmDrop drop)
        {
            int[] i = new int[3];
            i[0] = drop.Clips;
            i[1] = drop.Bullets;
            i[2] = GameController.LocalPlayerViewID;
            int rand = Random.Range(0, 9999);
            string prefix = NetworkWrapper.NickName + rand;

            var data = NetPropertyStore.CreateBag();
            data.Add("type", 1);
            data.Add("name", prefix);
            data.Add("weaponId", drop.WeaponID);
            data.Add("info", i);
            data.Add("destroy", drop.AutoDestroy);
            data.Add("origin", drop.Origin);
            data.Add("dir", drop.Direction);

            NetworkWrapper.Instance.SendDataOverNetwork(NetProtocol.WeaponPickUpEvent, data);
        }
        void NetworkInstanceWeapon(Hashtable data)
        {
            FirearmData ginfo = ProjectConfigRoot.Instance.GetWeapon((int)data["weaponId"]);
            var thrown = NetworkWrapper.Instance.ResolveMatchPrefab(ginfo.WorldPrefabReference,
                ginfo.WorldPrefab != null ? ginfo.WorldPrefab.gameObject : null);
            if (thrown == null)
            {
                Debug.LogError($"武器“{ginfo.Name}”缺少已加载的拾取预制体。");
                return;
            }

            int[] info = (int[])data["info"];
            GameObject p = FindPlayerRoot(info[2]);
            if (p == null) return;

            var direction = (Vector3)data["dir"];
            GameObject gun = Instantiate(thrown, (Vector3)data["origin"], Quaternion.identity) as GameObject;
            Collider[] c = p.GetComponentsInChildren<Collider>();
            for (int i = 0; i < c.Length; i++)
            {
                Physics.IgnoreCollision(c[i], gun.GetComponent<Collider>());
            }
            gun.GetComponent<Rigidbody>().AddForce(direction * ForceImpulse);
            int clips = info[0];
            var gp = gun.GetComponent<FirearmPickUp>();
            gp.Ammunition.Clips = clips;
            gp.Ammunition.Bullets = info[1];
            gp.AutoDestroy = (bool)data["destroy"];
            gun.name = gun.name.Replace("(Clone)", string.Empty);
            gun.name += (string)data["name"];
            gun.transform.parent = transform;
        }
        public void SendPickUp(PickUpData pickUpData)
        {
            var data = NetPropertyStore.CreateBag();
            data.Add("type", 0);
            data.Add("name", pickUpData.Identifier);
            data.Add("weaponId", pickUpData.WeaponID);
            data.Add("bullets", pickUpData.Ammunition.Bullets);
            data.Add("clips", pickUpData.Ammunition.Clips);
            data.Add("actorID", NetworkWrapper.LocalPlayer.ActorNumber);

            NetworkWrapper.Instance.SendDataOverNetwork(NetProtocol.WeaponPickUpEvent, data);
        }
        void NetworkPickUp(Hashtable data)
        {
            GameObject g = GameObject.Find((string)data["name"]);
            if (g == null)
            {
                Debug.LogWarning("该武器不存在于当前场景。");
                return;
            }
            if ((int)data["actorID"] == NetworkWrapper.LocalPlayer.ActorNumber)
            {
                FirearmPickUpData pi = new FirearmPickUpData();
                pi.ID = (int)data["weaponId"];
                pi.ItemObject = g;
                pi.Clips = (int)data["clips"];
                pi.Bullets = (int)data["bullets"];
                EventBus.Publish(new WeaponPickedUpEvent(pi));
            }
            Destroy(g);
        }
    }
}
