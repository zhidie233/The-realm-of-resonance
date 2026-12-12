using System.Collections;
using NUnit.Framework;
using System.Linq;
using Photon.Pun;
using Resonance.Core;
using Resonance.Multiplayer;
using UnityEngine;
using UnityEngine.TestTools;

namespace Resonance.Tests.PlayMode
{
    public class MatchAssetPreloadTests
    {
        private GameObject offlineRoom;

        [UnityTest]
        public IEnumerator OfflineRoomPreloadsActorsAndReleasesThemOnLeave()
        {
            var config = ProjectConfigRoot.Instance;
            var previousPool = PhotonNetwork.PrefabPool;
            Assert.That(config.InputBindings, Is.Not.Null);
            Assert.That(config.factions.Team1PlayerPrefab.Asset, Is.Null);

            Assert.That(config.matchContent, Is.Not.Null);
            var matchPrefabs = config.matchContent.Select(null, null).ToArray();
            Assert.That(matchPrefabs, Is.Not.Empty);
            Assert.That(matchPrefabs.All(reference => reference.Asset == null), Is.True);

            PhotonNetwork.OfflineMode = true;
            offlineRoom = new GameObject("Offline room test");
            offlineRoom.SetActive(false);
            var solo = offlineRoom.AddComponent<SoloRoom>();
            solo.withBots = true;
            solo.OnConnectedToMaster();

            var deadline = Time.realtimeSinceStartup + 30;
            while (!PhotonNetwork.InRoom && Time.realtimeSinceStartup < deadline)
                yield return null;

            Assert.That(PhotonNetwork.InRoom, Is.True);
            Assert.That(config.Team1PlayerPrefab, Is.Not.Null);
            Assert.That(config.Team2PlayerPrefab, Is.Not.Null);
            Assert.That(config.BotTeam1, Is.Not.Null);
            Assert.That(config.BotTeam2, Is.Not.Null);
            Assert.That(config.BotTeam3, Is.Not.Null);

            Assert.That(matchPrefabs.All(reference => reference.Asset != null), Is.True);
            var pool = PhotonNetwork.PrefabPool;
            Assert.That(pool, Is.Not.SameAs(previousPool));
            var actor = pool.Instantiate(config.Team1PlayerPrefab.name, Vector3.zero, Quaternion.identity);
            Assert.That(actor, Is.Not.Null);
            Assert.That(actor.activeSelf, Is.False);
            Assert.That(actor.TryGetComponent<PhotonView>(out _), Is.True);
            pool.Destroy(actor);
            yield return null;

            Assert.That(PhotonNetwork.LeaveRoom(), Is.True);
            yield return null;

            Assert.That(PhotonNetwork.PrefabPool, Is.SameAs(previousPool));
            Assert.That(config.factions.Team1PlayerPrefab.Asset, Is.Null);
            Assert.That(config.factions.Team2PlayerPrefab.Asset, Is.Null);
            Assert.That(config.factions.BotTeam1.Asset, Is.Null);
            Assert.That(config.factions.BotTeam2.Asset, Is.Null);
            Assert.That(config.factions.BotTeam3.Asset, Is.Null);
            Assert.That(matchPrefabs.All(reference => reference.Asset == null), Is.True);
        }

        [UnityTearDown]
        public IEnumerator LeaveOfflineRoom()
        {
            if (PhotonNetwork.InRoom)
                PhotonNetwork.LeaveRoom();
            if (PhotonNetwork.OfflineMode)
                PhotonNetwork.OfflineMode = false;
            if (offlineRoom != null)
                Object.Destroy(offlineRoom);
            yield return null;
        }
    }
}
