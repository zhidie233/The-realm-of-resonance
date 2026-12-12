using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Fusion;
using Resonance.Domain.Networking;
using MatchMode = Resonance.Foundation.GameMode;
using UnityEngine;

namespace Resonance.Multiplayer.Fusion
{
    public sealed class FusionRoomDirectory : INetworkRoomDirectory
    {
        internal const string SceneKey = "scene";
        internal const string ModeKey = "mode";
        internal const string GoalKey = "goal";
        internal const string TimeKey = "time";
        internal const string BotsKey = "bots";
        internal const string MinimumPlayersKey = "minimumplayers";
        internal const string RoundStyleKey = "roundstyle";
        internal const string AutoAssignKey = "autoteams";
        internal const string WaitingKey = "waiting";
        internal const string PasswordKey = "locked";
        internal const string MaximumPingKey = "maxping";

        public Task<IReadOnlyList<NetworkRoomSummary>> ListAsync(string region, CancellationToken cancellationToken) =>
            ListenAsync(region, cancellationToken);

        private static async Task<IReadOnlyList<NetworkRoomSummary>> ListenAsync(string region, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var container = new GameObject("Fusion Room Directory");
            var runner = container.AddComponent<NetworkRunner>();
            var events = container.AddComponent<NetworkEvents>();
            events.OnSessionListUpdate ??= new NetworkEvents.SessionListUpdateEvent();
            events.OnShutdown ??= new NetworkEvents.ShutdownEvent();
            runner.AddCallbacks(events);

            var initial = new TaskCompletionSource<IReadOnlyList<NetworkRoomSummary>>(
                TaskCreationOptions.RunContinuationsAsynchronously);
            var stopped = new TaskCompletionSource<ShutdownReason>(TaskCreationOptions.RunContinuationsAsynchronously);
            events.OnShutdown.AddListener((_, reason) => stopped.TrySetResult(reason));
            events.OnSessionListUpdate.AddListener((_, sessions) =>
            {
                if (cancellationToken.IsCancellationRequested) return;
                var rooms = sessions.Where(session => session.IsOpen || session.PlayerCount >= session.MaxPlayers)
                    .Select(ToSummary)
                    .OrderByDescending(session => session.CanJoin)
                    .ThenByDescending(session => session.Players)
                    .ThenBy(session => session.Name, StringComparer.Ordinal)
                    .ToArray();
                initial.TrySetResult(rooms);
            });

            using var startup = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            startup.CancelAfter(TimeSpan.FromSeconds(15));
            using var startupRegistration = startup.Token.Register(() => initial.TrySetCanceled());
            using var stopRegistration = cancellationToken.Register(() => stopped.TrySetCanceled());
            try
            {
                var connected = await runner.JoinSessionLobby(SessionLobby.ClientServer,
                    customAppSettings: FusionPhotonSettings.Create(region), cancellationToken: startup.Token);
                if (!connected.Ok)
                    throw new InvalidOperationException(connected.ErrorMessage ?? connected.ShutdownReason.ToString());

                if (await Task.WhenAny(initial.Task, stopped.Task) == stopped.Task)
                    throw new InvalidOperationException($"房间列表连接已断开（{await stopped.Task}）。");
                return await initial.Task;
            }
            finally
            {
                runner.RemoveCallbacks(events);
                if (!runner.IsShutdown) await runner.Shutdown(destroyGameObject: false);
                if (container != null) UnityEngine.Object.Destroy(container);
            }
        }

        private static NetworkRoomSummary ToSummary(SessionInfo session)
        {
            int? Read(string key) => session.Properties != null && session.Properties.TryGetValue(key, out var value)
                && value.IsInt ? (int)value : null;

            var modeId = Read(ModeKey);
            MatchMode? mode = modeId.HasValue && Enum.IsDefined(typeof(MatchMode), modeId.Value)
                ? (MatchMode)modeId.Value : null;
            return new NetworkRoomSummary(session.Name, session.PlayerCount, session.MaxPlayers, session.Region,
                Read(SceneKey) ?? -1, mode,
                Read(GoalKey), session.IsOpen, Read(PasswordKey) == 1, Read(MaximumPingKey));
        }
    }
}
