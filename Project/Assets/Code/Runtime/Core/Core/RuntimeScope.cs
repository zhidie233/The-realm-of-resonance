using System.Runtime.CompilerServices;
using UnityEngine;
using VContainer.Unity;

[assembly: InternalsVisibleTo("Resonance.Tests.PlayMode")]
[assembly: InternalsVisibleTo("Resonance.UI")]
[assembly: InternalsVisibleTo("Resonance.Bootstrap")]
[assembly: InternalsVisibleTo("Resonance.Legacy.Lobby")]
[assembly: InternalsVisibleTo("Resonance.Legacy.MatchAssets")]

namespace Resonance.Core
{
    internal static class RuntimeScope
    {
        internal static LifetimeScope Root { get; set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset() => Root = null;

    }
}
