using UnityEngine;
using Resonance.Foundation;
using Resonance.Core;
using Resonance.Actors;
using Resonance.Multiplayer;
namespace Resonance.World
{

    [UnityEngine.Scripting.APIUpdating.MovedFrom(true, sourceAssembly: "Resonance.Runtime")]
    public class MedicalKit : NetworkedItem
    {
        [GameToggle] public bool autoRespawn = false;
        [Range(0, 100)]
        public int health = 25;

        void OnTriggerEnter(Collider m_other)
        {
            if (!m_other.isLocalPlayerCollider()) return;

            var pdm = m_other.transform.root.GetComponent<PlayerHealthManagerBase>();
            if (pdm == null) { return; }

            if (pdm.GetHealth() >= pdm.GetMaxHealth()) return;

            EventBus.Publish(new HealthPickedUpEvent(health));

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
