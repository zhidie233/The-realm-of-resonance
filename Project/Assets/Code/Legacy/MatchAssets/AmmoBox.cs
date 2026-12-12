using UnityEngine;
using Resonance.Foundation;
using Resonance.Core;
using Resonance.Multiplayer;
namespace Resonance.World
{

    [UnityEngine.Scripting.APIUpdating.MovedFrom(true, sourceAssembly: "Resonance.Runtime")]
    public class AmmoBox : NetworkedItem
    {
        [GameToggle] public bool isGlobal = true;
        [GameToggle] public bool autoRespawn = false;
        [FirearmID] public int ForGun = 0;

        public int Bullets = 30;
        public int Projectiles = 2;
        public AudioClip PickSound;

        void OnTriggerEnter(Collider m_other)
        {
            if (!m_other.isLocalPlayerCollider()) return;

            int weaponID = isGlobal ? -1 : ForGun;

            var ammoQuery = new AmmoPickupQuery(Bullets, Projectiles, weaponID); EventBus.Publish(ammoQuery); if (ammoQuery.Consumed)
            {
                if (PickSound) AudioSource.PlayClipAtPoint(PickSound, transform.position, 1.0f);
                if (autoRespawn)
                {
                    PickupSpawner.Instance.RespawnAfter(this);
                }
                else
                {
                    DestroySync();
                }
            }
        }
    }
}
