namespace Resonance.Anomaly
{
    public interface IResonanceEffect
    {
        void Initialize(float initialResonance);
        void ApplyResonance(float resonance);
        void ResetEffect(float baselineResonance);
    }
}
