using System.Linq;
using Resonance.Combat;
using Resonance.Core;
using Resonance.Multiplayer.Fusion;
using UnityEngine;

namespace Resonance.Multiplayer
{
    internal sealed class RoundEffectsPlayer
    {
        private sealed class Pool
        {
            private readonly GameObject prefab;
            private readonly GameObject[] items;
            private int next;

            internal Pool(GameObject prefab, int capacity)
            {
                this.prefab = prefab;
                items = new GameObject[capacity];
            }

            internal void Play(Vector3 point, Quaternion rotation, Transform surface, Transform owner)
            {
                var item = items[next];
                if (item == null)
                {
                    item = Object.Instantiate(prefab, point, rotation, owner);
                    item.transform.SetParent(surface, true);
                    items[next] = item;
                    foreach (var lifetime in item.GetComponentsInChildren<PooledInstanceDisabler>(true))
                        lifetime.PoolOwner = owner;
                }
                else
                {
                    item.transform.SetParent(surface, true);
                    item.transform.SetPositionAndRotation(point, rotation);
                    item.SetActive(true);
                }
                next = (next + 1) % items.Length;
            }
        }

        private readonly Pool[] impacts;
        private readonly BulletMarkList surfaces;
        private readonly BulletMark markPrefab;
        private readonly BulletMark[] marks;
        private int nextMark;
        internal GameObject Tracer { get; }

        internal RoundEffectsPlayer(AssetPreloader assets, MatchContentCatalog.RoundEffects config)
        {
            Tracer = assets.FindPrefab(config.tracer.AssetGUID);
            impacts = config.impacts.Select(effect => new Pool(assets.FindPrefab(effect.prefab.AssetGUID),
                effect.capacity)).ToArray();
            surfaces = assets.FindAsset<BulletMarkList>(config.marksBySurface.AssetGUID);
            markPrefab = assets.FindPrefab(config.mark.AssetGUID).GetComponent<BulletMark>();
            marks = new BulletMark[config.markCapacity];
        }

        internal void Play(RoundImpactKind kind, Vector3 point, Vector3 normal, Transform surface, Transform owner,
            bool showDecals)
        {
            bool blood = kind == RoundImpactKind.Blood;
            var rotation = blood ? Quaternion.FromToRotation(Vector3.up, normal) : Quaternion.LookRotation(normal);
            impacts[(int)kind].Play(point, rotation, surface, owner);
            if (blood || !showDecals) return;

            var mark = marks[nextMark];
            if (mark == null)
            {
                mark = Object.Instantiate(markPrefab, owner).Init(owner);
                marks[nextMark] = mark;
            }
            nextMark = (nextMark + 1) % marks.Length;
            var data = surfaces.GetDecalForSurface(kind switch
            {
                RoundImpactKind.Concrete => "SurfaceConcrete",
                RoundImpactKind.Wood => "SurfaceTimber",
                RoundImpactKind.Metal => "SurfaceMetal",
                RoundImpactKind.Sand => "SurfaceSoil",
                RoundImpactKind.Water => "SurfaceLiquid",
                _ => "Untagged"
            });
            mark.SetDecalMaterial(data.GetMaterial())
                .SetToHit(point, normal, surface, true)
                .SetScaleVariation(markPrefab.transform.localScale, data.SizeRange);
        }
    }
}
