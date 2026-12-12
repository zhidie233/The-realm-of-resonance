using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using System.Collections.Generic;
using Photon.Pun;
using UnityEngine;
using UnityEngine.AddressableAssets;
using Resonance.Actors;
using Resonance.Core;
using Resonance.Foundation;
using VContainer;
using VContainer.Unity;

namespace Resonance.Multiplayer
{
    internal sealed class MatchAssetPreloader : IDisposable
    {
        private readonly AssetReferenceGameObject[] actorReferences;
        private readonly MatchContentCatalog catalog;
        private readonly string scene;
        private readonly GameMode? mode;
        private readonly AssetPreloader assets = new AssetPreloader();
        private readonly ActorPrefabPool pool;
        private IPunPrefabPool previousPool;

        internal MatchAssetPreloader(FactionRosterConfig roster, MatchContentCatalog catalog,
            LifetimeScope matchScope, string scene, GameMode? mode, bool includeBots)
        {
            pool = new ActorPrefabPool(matchScope);
            this.catalog = catalog;
            this.scene = scene;
            this.mode = mode;
            actorReferences = includeBots
                ? new[] { roster.Team1PlayerPrefab, roster.Team2PlayerPrefab, roster.BotTeam1, roster.BotTeam2, roster.BotTeam3 }
                : new[] { roster.Team1PlayerPrefab, roster.Team2PlayerPrefab };
        }

        internal bool IsReady { get; private set; }

        internal GameObject FindPrefab(string guid) => assets.FindPrefab(guid);

        private IEnumerable<AssetReferenceGameObject> References()
        {
            foreach (var actor in actorReferences) yield return actor;
            if (catalog != null)
            {
                foreach (var shared in catalog.Select(scene, mode))
                    yield return shared;
#if UNITY_EDITOR
                foreach (var effect in catalog.LegacyEffects)
                    yield return effect;
#endif
            }
        }

        internal async UniTask LoadAsync(CancellationToken cancellationToken)
        {
            try
            {
                await assets.LoadAsync<GameObject>(References(), cancellationToken, retainReferenceAsset: true);
            }
            catch (InvalidOperationException error)
            {
                Debug.LogError(error.Message);
                return;
            }

            foreach (var reference in actorReferences)
            {
                var prefab = assets.FindPrefab(reference.AssetGUID);
                if (prefab == null || !prefab.TryGetComponent<PhotonView>(out _))
                {
                    Debug.LogError($"Network prefab {reference.AssetGUID} has no PhotonView.");
                    return;
                }

                if (pool.Prefabs.TryGetValue(prefab.name, out var registered) && registered != prefab)
                {
                    Debug.LogError($"Duplicate network prefab name: {prefab.name}");
                    return;
                }
                pool.Prefabs[prefab.name] = prefab;
            }

            previousPool = PhotonNetwork.PrefabPool;
            PhotonNetwork.PrefabPool = pool;
            IsReady = true;
        }

        public void Dispose()
        {
            if (IsReady && ReferenceEquals(PhotonNetwork.PrefabPool, pool))
                PhotonNetwork.PrefabPool = previousPool;

            IsReady = false;
            pool.Prefabs.Clear();
            assets.Dispose();
        }

        private sealed class ActorPrefabPool : IPunPrefabPool
        {
            private readonly LifetimeScope matchScope;
            private readonly DefaultPool pool = new DefaultPool();

            internal ActorPrefabPool(LifetimeScope matchScope) => this.matchScope = matchScope;

            internal Dictionary<string, GameObject> Prefabs => pool.ResourceCache;

            public GameObject Instantiate(string prefabId, Vector3 position, Quaternion rotation)
            {
                var isMatchActor = Prefabs.ContainsKey(prefabId);
                var actor = pool.Instantiate(prefabId, position, rotation);
                if (isMatchActor)
                {
                    var scene = actor.scene;
                    ActorScope.Attach(actor, matchScope, builder =>
                        builder.Register(resolver => new MatchSceneServices(scene, resolver.Resolve<ProjectConfigRoot>()), Lifetime.Scoped));
                }
                return actor;
            }

            public void Destroy(GameObject actor)
            {
                if (actor.TryGetComponent<ActorScope>(out var binding))
                    binding.Release();
                pool.Destroy(actor);
            }
        }
    }
}
