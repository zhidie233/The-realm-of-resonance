namespace Resonance.Domain.Anomaly
{
    public interface IResonanceStateSync
    {
        bool IsAuthority { get; }
        bool TryReadCurrentValue(out float value);
        void PublishValue(float value);
        void RequestAuthorityChange(ResonanceTrigger trigger, float multiplier);
    }
}
