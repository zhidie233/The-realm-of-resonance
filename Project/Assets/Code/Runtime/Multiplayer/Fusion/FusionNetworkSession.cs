using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Fusion;
using Resonance.Domain.Match;
using Resonance.Domain.Networking;
using UnityEngine.SceneManagement;
using UnityEngine;

[assembly: InternalsVisibleTo("Resonance.Tests.PlayMode")]
[assembly: InternalsVisibleTo("Resonance.Runtime")]
[assembly: InternalsVisibleTo("Resonance.UI")]
[assembly: InternalsVisibleTo("Resonance.Runtime.MatchSimulation")]

namespace Resonance.Multiplayer.Fusion
{
    public sealed class FusionNetworkSession : INetworkSession
    {
        private readonly IFusionMatchRuntime runtime;
        private readonly SemaphoreSlim lifecycle = new SemaphoreSlim(1, 1);
        private CancellationTokenSource opening;
        private NetworkRunner runner;
        private readonly Guid connectionId = Guid.NewGuid();
        private bool closing;
        internal bool IsMigrating { get; private set; }
        internal FusionReadyRoom ReadyRoom { get; private set; }
        internal FusionRoomChat Chat { get; private set; }

        public FusionNetworkSession(IFusionMatchRuntime runtime = null) => this.runtime = runtime;

        internal NetworkRunner Runner => runner;

        public bool IsOpen => runner != null && runner.IsRunning && !runner.IsShutdown;
        public bool IsAuthority => IsOpen && (runner.IsServer || runner.GameMode == GameMode.Single);
        public int ParticipantCount => IsOpen ? runner.CommittedPlayers.Count() : 0;
        public string Region => IsOpen ? runner.SessionInfo.Region : null;

        public async Task<NetworkSessionResult> OpenAsync(
            NetworkSessionOptions options, CancellationToken cancellationToken)
        {
            await lifecycle.WaitAsync(cancellationToken);
            bool starting = false;
            try
            {
                if (IsMigrating || closing || runner != null && runner.IsRunning)
                    throw new InvalidOperationException("Close the active Fusion session before opening another.");
                starting = true;
                await ShutdownRunnerAsync();

                opening = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                return await StartRunnerAsync(options);
            }
            catch
            {
                if (starting) await ShutdownRunnerAsync();
                throw;
            }
            finally
            {
                opening?.Dispose();
                opening = null;
                lifecycle.Release();
            }
        }

        private async Task<NetworkSessionResult> StartRunnerAsync(NetworkSessionOptions options,
            HostMigrationToken migration = null, NetworkSceneInfo? restoredScenes = null,
            ReadyRoomPlayer? restoredSelection = null)
        {
            var root = new GameObject("Fusion Network Runner");
            UnityEngine.Object.DontDestroyOnLoad(root);
            runner = root.AddComponent<NetworkRunner>();
            FusionMapSceneGate.Register(runner);
            var binding = root.AddComponent<FusionRunnerMatchRules>();
            binding.Rules = options.MatchRules;
            binding.Options = options;
            binding.Runtime = runtime;
            binding.ConnectionId = connectionId.ToString("N");
            var events = root.AddComponent<NetworkEvents>();
            events.OnInput ??= new NetworkEvents.InputEvent();
            events.PlayerLeft ??= new NetworkEvents.PlayerEvent();
            events.OnHostMigration ??= new NetworkEvents.HostMigrationEvent();
            events.OnHostMigration.AddListener((previous, token) => Migrate(previous, token, options));
            binding.Chat = Chat = new FusionRoomChat(runner, events, binding);
            if (options.WaitInReadyRoom)
                binding.ReadyRoom = ReadyRoom = new FusionReadyRoom(runner, events, options);
            byte[] password = string.IsNullOrEmpty(options.RoomPassword)
                ? null : Encoding.UTF8.GetBytes(options.RoomPassword);
            if (options.Mode is NetworkSessionMode.Host or NetworkSessionMode.DedicatedServer)
            {
                events.OnConnectRequest ??= new NetworkEvents.ConnectRequestEvent();
                events.OnConnectRequest.AddListener((_, request, token) =>
                {
                    if (token is { Length: >= 16 } &&
                        (password == null || token.AsSpan(16).SequenceEqual(password))) request.Accept();
                    else request.Refuse();
                });
            }
            runner.ProvideInput = options.Mode != NetworkSessionMode.DedicatedServer;

            var globalConfig = NetworkProjectConfig.Global;
            var config = JsonUtility.FromJson<NetworkProjectConfig>(JsonUtility.ToJson(globalConfig));
            config.PrefabTable = globalConfig.PrefabTable;
            if (options.Mode is NetworkSessionMode.Host or NetworkSessionMode.Client)
            {
                config.HostMigration.EnableAutoUpdate = true;
                config.HostMigration.UpdateDelay = 5;
            }
            if (options.LocalMultiPeer)
                config.PeerMode = NetworkProjectConfig.PeerModes.Multiple;
            var delay = options.SimulatedDelayMilliseconds / 1000f;
            if (delay > 0)
            {
                config.NetworkConditions.Enabled = true;
                config.NetworkConditions.DelayMin = delay;
                config.NetworkConditions.DelayMax = delay;
                config.NetworkConditions.AdditionalJitter = 0;
                config.NetworkConditions.LossChanceMin = 0;
                config.NetworkConditions.LossChanceMax = 0;
                config.NetworkConditions.AdditionalLoss = 0;
            }

            var sceneManager = root.AddComponent<FusionMatchSceneManager>();
            var args = new StartGameArgs
            {
                GameMode = migration?.GameMode ?? ToFusionMode(options.Mode),
                SessionName = options.Name,
                PlayerCount = options.Capacity,
                EnableClientSessionCreation = false,
                DisableNATPunchthrough = options.SimulatedDelayMilliseconds > 0,
                IsVisible = options.IsPublic,
                SessionProperties = migration == null ? CreateRoomProperties(options) : null,
                Config = config,
                SceneManager = sceneManager,
                ConnectionToken = options.Mode is NetworkSessionMode.Client or NetworkSessionMode.Host
                    ? connectionId.ToByteArray().Concat(password ?? Array.Empty<byte>()).ToArray() : null,
                AuthValues = options.UserId == null ? null : new Photon.Realtime.AuthenticationValues(options.UserId),
                StartGameCancellationToken = opening.Token,
                CustomPhotonAppSettings = options.Mode == NetworkSessionMode.Offline
                    ? null
                    : FusionPhotonSettings.Create(options.Region),
                HostMigrationToken = migration,
                HostMigrationResume = migration == null ? null : resumed => binding.ResumeMatch?.Invoke(resumed),
            };

            if (migration != null)
                args.Scene = restoredScenes;
            else if (options.SceneBuildIndex >= 0 && !options.WaitInReadyRoom)
            {
                if (config.PeerMode == NetworkProjectConfig.PeerModes.Single)
                    ActivateOpenMap(options.SceneBuildIndex);

                var scene = new NetworkSceneInfo();
                scene.AddSceneRef(SceneRef.FromIndex(options.SceneBuildIndex), LoadSceneMode.Additive);
                args.Scene = scene;
            }

            var outcome = await runner.StartGame(args);
            opening.Token.ThrowIfCancellationRequested();
            if (outcome.Ok)
            {
                while (sceneManager.IsBusy)
                {
                    opening.Token.ThrowIfCancellationRequested();
                    if (!IsOpen) return new NetworkSessionResult(false, "Session closed during scene loading.");
                    await Task.Yield();
                }
                if (restoredSelection.HasValue)
                {
                    while (!ReadyRoom.LocalJoined)
                    {
                        opening.Token.ThrowIfCancellationRequested();
                        if (!IsOpen) return new NetworkSessionResult(false, "Session closed while restoring the ready room.");
                        await Task.Yield();
                    }
                    ReadyRoom.Rejoin(restoredSelection.Value);
                }
                return new NetworkSessionResult(true, null);
            }

            await ShutdownRunnerAsync();
            return new NetworkSessionResult(false, outcome.ShutdownReason + ": " + outcome.ErrorMessage,
                outcome.ShutdownReason == ShutdownReason.ConnectionRefused);
        }

        private async void Migrate(NetworkRunner previous, HostMigrationToken migration, NetworkSessionOptions options)
        {
            if (previous != runner || closing || IsMigrating) return;
            IsMigrating = true;
            await lifecycle.WaitAsync();
            try
            {
                if (closing) return;
                NetworkSceneInfo? scenes = previous.TryGetSceneInfo(out var sceneInfo) ? sceneInfo : null;
                var restoredOptions = RestoreOptions(previous, options, migration.GameMode);
                var restoredSelection = ReadyRoom?.LocalSelection;
                await ShutdownRunnerAsync(ShutdownReason.HostMigration);
                opening = new CancellationTokenSource(TimeSpan.FromSeconds(30));
                var result = await StartRunnerAsync(restoredOptions, migration, scenes, restoredSelection);
                if (!result.Succeeded) throw new InvalidOperationException(result.Failure);
            }
            catch (Exception error)
            {
                await ShutdownRunnerAsync();
                if (!closing) Debug.LogException(error);
            }
            finally
            {
                opening?.Dispose();
                opening = null;
                IsMigrating = false;
                lifecycle.Release();
            }
        }

        private static NetworkSessionOptions RestoreOptions(NetworkRunner previous, NetworkSessionOptions options, GameMode mode)
        {
            var info = previous.SessionInfo;
            int? Read(string key) => info.Properties.TryGetValue(key, out var value) && value.IsInt ? (int)value : null;
            var modeId = Read(FusionRoomDirectory.ModeKey);
            var rules = modeId.HasValue
                ? new MatchSessionRules((Resonance.Foundation.GameMode)modeId.Value,
                    Read(FusionRoomDirectory.TimeKey).Value, Read(FusionRoomDirectory.GoalKey).Value,
                    Read(FusionRoomDirectory.MinimumPlayersKey).Value, Read(FusionRoomDirectory.BotsKey) == 1,
                    (Resonance.Foundation.RoundStyle)Read(FusionRoomDirectory.RoundStyleKey).Value)
                : (MatchSessionRules?)null;
            return new NetworkSessionOptions(info.Name, mode == GameMode.Host ? NetworkSessionMode.Host : NetworkSessionMode.Client,
                info.MaxPlayers, Read(FusionRoomDirectory.SceneKey) ?? -1, options.LocalMultiPeer,
                options.SimulatedDelayMilliseconds, info.Region, rules, info.IsVisible, options.WaitInReadyRoom,
                options.RoomPassword, Read(FusionRoomDirectory.MaximumPingKey), Read(FusionRoomDirectory.AutoAssignKey) == 1,
                options.UserId);
        }

        public async Task CloseAsync()
        {
            closing = true;
            opening?.Cancel();
            await lifecycle.WaitAsync();
            try
            {
                if (IsOpen && runner.GameMode == GameMode.Host && ParticipantCount > 1)
                    await runner.PushHostMigrationSnapshot();
                await ShutdownRunnerAsync();
            }
            finally
            {
                closing = false;
                lifecycle.Release();
            }
        }

        private async Task ShutdownRunnerAsync(ShutdownReason reason = ShutdownReason.Ok)
        {
            var active = runner;
            runner = null;
            ReadyRoom = null;
            Chat = null;
            if (active == null) return;

            var sceneManager = active.GetComponent<FusionMatchSceneManager>();
            try
            {
                if (!active.IsShutdown)
                {
                    var deadline = Time.realtimeSinceStartup + 5;
                    while (active.IsRunning && sceneManager != null && sceneManager.IsBusy && Time.realtimeSinceStartup < deadline)
                        await Task.Yield();
                    await active.Shutdown(destroyGameObject: false, shutdownReason: reason);
                }
                if (sceneManager != null) await sceneManager.UnloadMatchScenesAsync();
            }
            finally
            {
                FusionMapSceneGate.Unregister(active);
                if (active != null) UnityEngine.Object.Destroy(active.gameObject);
            }
        }

        private static Dictionary<string, SessionProperty> CreateRoomProperties(NetworkSessionOptions options)
        {
            if (options.Mode != NetworkSessionMode.Host && options.Mode != NetworkSessionMode.DedicatedServer)
                return null;
            var properties = new Dictionary<string, SessionProperty>();
            if (options.SceneBuildIndex >= 0) properties.Add(FusionRoomDirectory.SceneKey, options.SceneBuildIndex);
            if (options.MatchRules.HasValue)
            {
                var rules = options.MatchRules.Value;
                properties.Add(FusionRoomDirectory.ModeKey, (int)rules.Mode);
                properties.Add(FusionRoomDirectory.GoalKey, rules.Goal);
                properties.Add(FusionRoomDirectory.TimeKey, rules.DurationSeconds);
                properties.Add(FusionRoomDirectory.BotsKey, rules.WithBots ? 1 : 0);
                properties.Add(FusionRoomDirectory.MinimumPlayersKey, rules.MinimumPlayers);
                properties.Add(FusionRoomDirectory.RoundStyleKey, (int)rules.RoundStyle);
            }
            if (options.WaitInReadyRoom) properties.Add(FusionRoomDirectory.WaitingKey, 1);
            properties.Add(FusionRoomDirectory.AutoAssignKey, options.AutoAssignTeams ? 1 : 0);
            if (!string.IsNullOrEmpty(options.RoomPassword)) properties.Add(FusionRoomDirectory.PasswordKey, 1);
            if (options.MaximumPing.HasValue) properties.Add(FusionRoomDirectory.MaximumPingKey, options.MaximumPing.Value);
            return properties;
        }

        private static void ActivateOpenMap(int sceneBuildIndex)
        {
            var openMap = SceneManager.GetSceneByBuildIndex(sceneBuildIndex);
            if (!openMap.isLoaded) return;

            foreach (var root in openMap.GetRootGameObjects())
            {
                if (root.TryGetComponent<FusionMapSceneGate>(out var gate)) gate.ActivateMatch();
            }
        }

        private static GameMode ToFusionMode(NetworkSessionMode mode)
        {
            switch (mode)
            {
                case NetworkSessionMode.Offline: return GameMode.Single;
                case NetworkSessionMode.Host: return GameMode.Host;
                case NetworkSessionMode.Client: return GameMode.Client;
                case NetworkSessionMode.DedicatedServer: return GameMode.Server;
                default: throw new ArgumentOutOfRangeException(nameof(mode));
            }
        }
    }
}
