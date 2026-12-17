using Resonance.Domain.Anomaly;
using UnityEngine;

namespace Resonance.Multiplayer.Fusion
{
    public sealed class AnomalySurface : MonoBehaviour
    {
        [SerializeField] private ResonanceTrigger trigger;

        internal ResonanceTrigger Trigger => trigger;
    }
}
