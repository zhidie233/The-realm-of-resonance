using Resonance.Domain.Anomaly;
using UnityEngine;

namespace Resonance.Multiplayer.Fusion
{
    public sealed class FusionAnomalySurface : MonoBehaviour
    {
        [SerializeField] private ResonanceTrigger trigger;

        internal ResonanceTrigger Trigger => trigger;
    }
}
