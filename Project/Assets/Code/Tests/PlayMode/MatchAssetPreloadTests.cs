using System.Collections;
using NUnit.Framework;
using System.Threading;
using Resonance.Domain.Networking;
using Resonance.Multiplayer.Fusion;
using Resonance.Core;
using Resonance.Multiplayer;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Resonance.Tests.PlayMode
{
    public class MatchAssetPreloadTests
    {
        private ScopedFusionNetworkSession session;

        [UnityTest]
        public IEnumerator OfflineRoomPreloadsActorsAndReleasesThemOnLeave()
        {
            var config = ProjectConfigRoot.Instance;
            Assert.That(config.InputBindings, Is.Not.Null);
            Assert.That(config.matchContent, Is.Not.Null);
            var index = SceneUtility.GetBuildIndexByScenePath("Assets/Scenes/Test.unity");
            session = new ScopedFusionNetworkSession(RuntimeScope.Root);
            var options = new NetworkSessionOptions(null, NetworkSessionMode.Offline, 1, index);
            using var timeout = new CancellationTokenSource(System.TimeSpan.FromSeconds(80));
            var opening = session.OpenAsync(options, timeout.Token);
            while (!opening.IsCompleted) yield return null;
            var result = opening.GetAwaiter().GetResult();
            Assert.That(result.Succeeded, Is.True, result.Failure);
            Assert.That(session.HudPrefab, Is.Not.Null);
            var runner = session.Runner;
            while (!runner.TryGetPlayerObject(runner.LocalPlayer, out _) && !timeout.IsCancellationRequested)
                yield return null;
            Assert.That(runner.GetPlayerObject(runner.LocalPlayer).GetComponent<FusionSandboxActor>(), Is.Not.Null);

            yield return LeaveOfflineRoom();
            Assert.That(session.IsOpen, Is.False);
            Assert.That(session.Runner, Is.Null);
            Assert.That(session.Hud, Is.Null);
        }

        [UnityTearDown]
        public IEnumerator LeaveOfflineRoom()
        {
            if (session == null || !session.IsOpen) yield break;
            var closing = session.CloseAsync();
            while (!closing.IsCompleted) yield return null;
            closing.GetAwaiter().GetResult();
        }
    }
}
