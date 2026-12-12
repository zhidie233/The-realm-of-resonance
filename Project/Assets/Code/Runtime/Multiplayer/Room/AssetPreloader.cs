using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement.AsyncOperations;

namespace Resonance.Multiplayer
{
    internal sealed class AssetPreloader : IDisposable
    {
        private readonly Dictionary<string, (AsyncOperationHandle Handle, AssetReference Owner)> assets =
            new Dictionary<string, (AsyncOperationHandle, AssetReference)>(StringComparer.Ordinal);

        internal async UniTask LoadAsync<T>(IEnumerable<AssetReference> references, CancellationToken token,
            bool retainReferenceAsset = false) where T : UnityEngine.Object
        {
            token.ThrowIfCancellationRequested();
            foreach (var reference in references)
            {
                if (reference == null || !reference.RuntimeKeyIsValid())
                    throw new InvalidOperationException("Match content contains an invalid Addressables reference.");
                if (assets.ContainsKey(reference.AssetGUID)) continue;

                var owner = retainReferenceAsset ? reference : null;
                var handle = owner != null ? owner.LoadAssetAsync<T>() :
                    Addressables.LoadAssetAsync<T>(reference.RuntimeKey);
                assets.Add(reference.AssetGUID, (handle, owner));
            }

            foreach (var reference in references)
            {
                var handle = assets[reference.AssetGUID].Handle;
                await UniTask.WaitUntil(() => handle.IsDone, cancellationToken: token);
                token.ThrowIfCancellationRequested();
                if (!handle.IsValid() || handle.Status != AsyncOperationStatus.Succeeded || handle.Result is not T asset || asset == null)
                    throw new InvalidOperationException($"Match asset failed to load: {reference.AssetGUID}");
            }
        }

        internal T FindAsset<T>(string guid) where T : UnityEngine.Object =>
            !string.IsNullOrEmpty(guid) && assets.TryGetValue(guid, out var entry) && entry.Handle.IsValid() &&
            entry.Handle.Status == AsyncOperationStatus.Succeeded ? entry.Handle.Result as T : null;

        internal GameObject FindPrefab(string guid) => FindAsset<GameObject>(guid);

        public void Dispose()
        {
            foreach (var entry in assets.Values)
            {
                if (entry.Owner != null) entry.Owner.ReleaseAsset();
                else if (entry.Handle.IsValid()) Addressables.Release(entry.Handle);
            }
            assets.Clear();
        }
    }
}
