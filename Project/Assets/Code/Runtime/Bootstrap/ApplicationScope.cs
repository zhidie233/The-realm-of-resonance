using Resonance.Core;
using Resonance.Domain.Networking;
using Resonance.Multiplayer;
using Resonance.Multiplayer.Fusion;
using UnityEngine;
using VContainer;
using VContainer.Unity;

namespace Resonance
{
    internal static class ApplicationScope
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Build()
        {
            var root = LifetimeScope.Create(builder =>
            {
                builder.Register<INetworkSession>(resolver =>
                    new ScopedFusionNetworkSession(resolver.Resolve<LifetimeScope>()), Lifetime.Singleton);
                builder.Register<INetworkRoomDirectory, FusionRoomDirectory>(Lifetime.Singleton);
                builder.Register<MatchHudState>(Lifetime.Singleton);
                builder.Register<ProjectConfigRoot>(_ => ProjectConfigRoot.Instance, Lifetime.Singleton);
                builder.Register(resolver => resolver.Resolve<ProjectConfigRoot>().InputBindings, Lifetime.Singleton);
            }, "RootScope");
            RuntimeScope.Root = root;
            root.gameObject.AddComponent<GamePointer>();
            Object.DontDestroyOnLoad(root.gameObject);
        }
    }
}
