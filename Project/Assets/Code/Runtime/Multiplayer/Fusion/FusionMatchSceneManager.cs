using System.Collections;
using System.Collections.Generic;
using System.Threading.Tasks;
using Fusion;
using UnityEngine.SceneManagement;

namespace Resonance.Multiplayer.Fusion
{
    internal sealed class FusionMatchSceneManager : NetworkSceneManagerDefault
    {
        private readonly HashSet<Scene> ownedScenes = new HashSet<Scene>();

        protected override IEnumerator OnSceneLoaded(SceneRef reference, Scene scene,
            NetworkLoadSceneParameters parameters)
        {
            if (Runner.Config.PeerMode != NetworkProjectConfig.PeerModes.Multiple) ownedScenes.Add(scene);
            return base.OnSceneLoaded(reference, scene, parameters);
        }

        internal async Task UnloadMatchScenesAsync()
        {
            foreach (var scene in ownedScenes)
            {
                if (!scene.isLoaded) continue;
                int loadedCount = 0;
                for (int index = 0; index < SceneManager.sceneCount; index++)
                {
                    if (SceneManager.GetSceneAt(index).isLoaded) loadedCount++;
                }

                if (loadedCount == 1)
                    SceneManager.SetActiveScene(SceneManager.CreateScene("After Fusion Match"));

                var unloading = SceneManager.UnloadSceneAsync(scene);
                while (unloading != null && !unloading.isDone) await Task.Yield();
            }
            ownedScenes.Clear();
        }
    }
}
