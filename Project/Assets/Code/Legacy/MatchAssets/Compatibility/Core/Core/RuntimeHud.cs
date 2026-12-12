using VContainer;

namespace Resonance.Core
{
    internal static class RuntimeHud
    {
        internal static MatchHudState Current => RuntimeScope.Root == null
            ? null
            : RuntimeScope.Root.Container?.Resolve<MatchHudState>();
    }
}
