using System.Collections;
using NUnit.Framework;
using Resonance.Actors;
using Resonance.Foundation;
using Resonance.World;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Resonance.Tests.PlayMode
{
    public sealed class ScenePresentationTests
    {
        [UnityTest]
        public IEnumerator AdditiveScenesKeepTheirOwnCamerasAndSpawnPoints()
        {
            var match = SceneManager.CreateScene("Presentation test match");
            var other = SceneManager.CreateScene("Presentation test other");
            try
            {
                var mainCamera = AddCamera(match, 0);
                var overlay = AddCamera(match, 1);
                var otherCamera = AddCamera(other, 2);

                Assert.That(CameraOwnerTag.Resolve(match), Is.SameAs(overlay));
                Assert.That(CameraOwnerTag.Resolve(other), Is.SameAs(otherCamera));
                overlay.enabled = false;
                Assert.That(CameraOwnerTag.Resolve(match), Is.SameAs(mainCamera));

                var initial = AddRoot(match, "Initial spawn").AddComponent<SpawnLocation>();
                var manager = AddRoot(match, "Spawn manager").AddComponent<SpawnPointManager>();
                var dynamicPoint = AddRoot(match, "Dynamic spawn").AddComponent<SpawnLocation>();
                AddRoot(other, "Other scene spawn").AddComponent<SpawnLocation>();

                Assert.That(manager.GetListOfPointsForTeam(Team.All), Is.EquivalentTo(new[] { initial, dynamicPoint }));
                dynamicPoint.gameObject.SetActive(false);
                Assert.That(manager.GetListOfPointsForTeam(Team.All), Is.EquivalentTo(new[] { initial }));
            }
            finally
            {
                SceneManager.UnloadSceneAsync(match);
                SceneManager.UnloadSceneAsync(other);
            }
            yield return null;
        }

        private static Camera AddCamera(Scene scene, float depth)
        {
            var root = AddRoot(scene, "Camera");
            var camera = root.AddComponent<Camera>();
            camera.depth = depth;
            root.AddComponent<CameraOwnerTag>();
            return camera;
        }

        private static GameObject AddRoot(Scene scene, string name)
        {
            var root = new GameObject(name);
            SceneManager.MoveGameObjectToScene(root, scene);
            return root;
        }
    }
}
