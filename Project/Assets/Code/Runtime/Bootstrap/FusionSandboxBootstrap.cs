using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using Resonance.Core;
using Resonance.Domain.Networking;
using Resonance.UI;
using UnityEngine;
using UnityEngine.SceneManagement;
using VContainer;

namespace Resonance.Multiplayer
{
    internal static class FusionSandboxBootstrap
    {
        private const string Sandbox = "Assets/Scenes/FusionSandbox.unity";
        private const string TestMap = "Assets/Scenes/Test.unity";
        private const string OldQuarterMap = "Assets/Scenes/OldQuarter.unity";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Start()
        {
            var args = Environment.GetCommandLineArgs();
            var suppliedMode = ReadOption(args, "-resonance-fusion-mode");
            var activeScene = SceneManager.GetActiveScene();
            bool directlyOpenedMap = activeScene.path is Sandbox or TestMap or OldQuarterMap;
            if (suppliedMode == null && !directlyOpenedMap) return;
            if (!Enum.TryParse(suppliedMode ?? nameof(NetworkSessionMode.Offline), true, out NetworkSessionMode mode)
                || !Enum.IsDefined(typeof(NetworkSessionMode), mode))
            {
                Debug.LogError("Use Offline, Host, Client or DedicatedServer for -resonance-fusion-mode.");
                return;
            }

            var room = ReadOption(args, "-resonance-fusion-room");
            var region = ReadOption(args, "-resonance-fusion-region");
            if (mode != NetworkSessionMode.Offline && string.IsNullOrWhiteSpace(room))
            {
                Debug.LogError("-resonance-fusion-room is required when opening an online session.");
                return;
            }

            var map = ReadOption(args, "-resonance-fusion-map") ?? (directlyOpenedMap ? activeScene.name : null);
            string path = map switch
            {
                "Test" => TestMap,
                "OldQuarter" => OldQuarterMap,
                "FusionSandbox" or null => Sandbox,
                _ => null,
            };
            if (path == null)
            {
                Debug.LogError("Use Test, OldQuarter or FusionSandbox for -resonance-fusion-map.");
                return;
            }

            int scene = mode == NetworkSessionMode.Client ? -1 : SceneUtility.GetBuildIndexByScenePath(path);
            if (mode != NetworkSessionMode.Client && scene < 0)
            {
                Debug.LogError($"Fusion map is missing from the build: {path}");
                return;
            }

            int.TryParse(ReadOption(args, "-resonance-fusion-delay"), out int delay);
            var root = RuntimeScope.Root;
            StartSessionAsync(root.Container.Resolve<INetworkSession>(), new NetworkSessionOptions(
                room, mode, 4, scene, simulatedDelayMilliseconds: Mathf.Max(0, delay), region: region),
                root.destroyCancellationToken).Forget();
        }

        private static async UniTask StartSessionAsync(INetworkSession session,
            NetworkSessionOptions options, CancellationToken cancellationToken)
        {
            using var startup = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            startup.CancelAfter(TimeSpan.FromSeconds(60));
            var originalScene = SceneManager.GetActiveScene();
            try
            {
                var result = await session.OpenAsync(options, startup.Token);
                if (!result.Succeeded)
                {
                    Debug.LogError($"Fusion session failed to start: {result.Failure}");
                    return;
                }

                Scene map = default;
                await UniTask.WaitUntil(() => TryFindMatchScene(options.SceneBuildIndex, out map) || !session.IsOpen,
                    cancellationToken: startup.Token);
                if (!map.IsValid())
                    throw new InvalidOperationException("Fusion closed before loading its map.");

                SceneManager.SetActiveScene(map);
                if (options.Mode != NetworkSessionMode.DedicatedServer && session is ScopedFusionNetworkSession scoped)
                {
                    var hud = map.path != Sandbox ? FusionMatchHudSource.Attach(map, scoped) : null;
                    FusionSandboxReturn.Watch(scoped, hud);
                }
                if (map != originalScene && originalScene.isLoaded)
                    await SceneManager.UnloadSceneAsync(originalScene);
                Debug.Log($"Fusion session ready: {options.Mode}; map: {map.name}; region: {session.Region ?? "local"}");
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                await session.CloseAsync();
                Debug.LogError("Fusion timed out while starting the session or loading its map.");
            }
        }

        private static bool TryFindMatchScene(int selectedBuildIndex, out Scene match)
        {
            if (selectedBuildIndex >= 0)
            {
                match = SceneManager.GetSceneByBuildIndex(selectedBuildIndex);
                return match.IsValid() && match.isLoaded;
            }

            foreach (var path in new[] { TestMap, OldQuarterMap, Sandbox })
            {
                match = SceneManager.GetSceneByPath(path);
                if (match.IsValid() && match.isLoaded) return true;
            }
            match = default;
            return false;
        }

        private static string ReadOption(string[] args, string option)
        {
            for (int index = 0; index < args.Length - 1; index++)
            {
                if (string.Equals(args[index], option, StringComparison.OrdinalIgnoreCase))
                    return args[index + 1];
            }
            return null;
        }
    }
}
