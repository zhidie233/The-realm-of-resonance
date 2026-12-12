using System;
using System.Threading;
using System.Threading.Tasks;
using Resonance.Core;
using Resonance.Domain.Networking;
using Resonance.Multiplayer.Fusion;
using UnityEngine;
using VContainer;
using VContainer.Unity;

namespace Resonance.Multiplayer
{
    internal sealed class ScopedFusionNetworkSession : INetworkSession, IDisposable
    {
        private readonly LifetimeScope root;
        private readonly SemaphoreSlim lifecycle = new SemaphoreSlim(1, 1);
        private CancellationTokenSource opening;
        private LifetimeScope match;
        private FusionNetworkSession session;
        internal int CloseVersion { get; private set; }

        internal ScopedFusionNetworkSession(LifetimeScope root) => this.root = root;

        internal global::Fusion.NetworkRunner Runner => session?.Runner;
        internal FusionReadyRoom ReadyRoom => session?.ReadyRoom;
        internal FusionRoomChat Chat => session?.Chat;
        internal bool IsMigrating => session?.IsMigrating == true;
        public bool IsOpen => session?.IsOpen == true;
        public bool IsAuthority => session?.IsAuthority == true;
        public int ParticipantCount => session?.ParticipantCount ?? 0;
        public string Region => session?.Region;
        internal int Ping => Mathf.RoundToInt((float)Runner.GetPlayerRtt(Runner.LocalPlayer) * 1000f);
        internal int? MaximumPing => Runner.SessionInfo.Properties != null &&
            Runner.SessionInfo.Properties.TryGetValue(FusionRoomDirectory.MaximumPingKey, out var ping) && ping.IsInt
                ? (int)ping : (int?)null;
        internal MatchHudState Hud => match?.Container.Resolve<MatchHudState>();
        internal GameObject HudPrefab => match.Container.Resolve<FusionMatchRuntime>().HudPrefab;

        public async Task<NetworkSessionResult> OpenAsync(NetworkSessionOptions options, CancellationToken cancellationToken)
        {
            await lifecycle.WaitAsync(cancellationToken);
            try
            {
                if (IsOpen) throw new InvalidOperationException("Close the current match before opening another.");
                await ReleaseMatchAsync();

                opening = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, root.destroyCancellationToken);
                match = root.CreateChild(builder =>
                {
                    builder.Register<MatchHudState>(Lifetime.Scoped);
                    builder.Register<AssetPreloader>(_ => new AssetPreloader(), Lifetime.Scoped);
                    builder.Register<FusionMatchRuntime>(resolver => new FusionMatchRuntime(
                        resolver.Resolve<LifetimeScope>(), resolver.Resolve<ProjectConfigRoot>(),
                        resolver.Resolve<AssetPreloader>()), Lifetime.Scoped);
                }, "Fusion MatchScope");

                var runtime = match.Container.Resolve<FusionMatchRuntime>();
                await runtime.PreloadAsync(options, opening.Token);
                session = new FusionNetworkSession(runtime);
                var result = await session.OpenAsync(options, opening.Token);
                if (!result.Succeeded) await ReleaseMatchAsync();
                return result;
            }
            catch
            {
                if (!IsOpen) await ReleaseMatchAsync();
                throw;
            }
            finally
            {
                opening?.Dispose();
                opening = null;
                lifecycle.Release();
            }
        }

        public async Task CloseAsync()
        {
            CloseVersion++;
            opening?.Cancel();
            await lifecycle.WaitAsync();
            try
            {
                await ReleaseMatchAsync();
            }
            finally
            {
                lifecycle.Release();
            }
        }

        private async Task ReleaseMatchAsync()
        {
            try
            {
                if (session != null) await session.CloseAsync();
            }
            finally
            {
                session = null;
                match?.Dispose();
                match = null;
            }
        }

        public void Dispose()
        {
            opening?.Cancel();
            match?.Dispose();
            match = null;
        }
    }
}
