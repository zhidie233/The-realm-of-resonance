using UnityEngine;
using Resonance.Foundation;
using Resonance.Domain.Anomaly;
using Resonance.Core;
namespace Resonance.Anomaly
{

    public class ResonanceFacility : MonoBehaviour, IGameDamageable
    {
        [Header("设施配置")]
        [SerializeField] private ResonanceTrigger trigger;
        [SerializeField, HideInInspector] private string resonanceKey;

        public virtual void ReceiveDamage(DamageInfo damageData)
        {
            if (damageData == null) return;
            var selected = trigger;
            if (selected == ResonanceTrigger.None)
                System.Enum.TryParse(resonanceKey, out selected);
            if (selected != ResonanceTrigger.None)
                EventBus.Publish(new ResonanceImpulseEvent(selected, damageData.Damage));
        }
    }

}
