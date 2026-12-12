using Fusion;
using Resonance.Anomaly;
using Resonance.Domain.Anomaly;
using Resonance.World;
using UnityEngine;

namespace Resonance.Multiplayer.Fusion
{
    public sealed partial class FusionSandboxArena
    {
        private const int SupplySlotCount = 64;

        public struct SupplyDrop : INetworkStruct
        {
            public Vector3 Position;
            public int Pack;
            public TickTimer Landing;
            public int Serial;
        }

        private SupplyConfig supplyRules;
        [SerializeField] private BoxCollider supplyDropArea;
        [Networked, Capacity(SupplySlotCount)] public NetworkArray<SupplyDrop> SupplyDrops => default;
        private readonly ThresholdIntervalTracker supplyThreshold = new ThresholdIntervalTracker();
        private readonly GameObject[] supplyVisuals = new GameObject[SupplySlotCount];
        private readonly Collider[] supplyTriggers = new Collider[SupplySlotCount];
        private readonly int[] supplyVisualSerial = new int[SupplySlotCount];
        private readonly LootDelivery[] supplyDeliveries = new LootDelivery[SupplySlotCount];
        private readonly int[] renderedSupply = new int[SupplySlotCount];
        private int nextSupplyPack;
        private int supplySerial;
        private float SupplyLandingSeconds => LootDelivery.ExpandSeconds + supplyRules.deliverySeconds + LootDelivery.SettleSeconds;

        private void UpdateSupplies()
        {
            if (!CanFight || !UsesMap || !ruleEngine.IsEnabled) return;

            int availableSlot = -1;
            for (int index = 0; index < SupplySlotCount; index++)
            {
                var drop = SupplyDrops[index];
                if (drop.Landing.Expired(Runner) && TryCollectSupply(index, drop))
                {
                    drop.Landing = TickTimer.None;
                    SupplyDrops.Set(index, drop);
                    ClearSupplyVisual(index);
                }
                if (!drop.Landing.IsRunning && availableSlot < 0) availableSlot = index;
            }

            int[] rotation = supplyRules.supplyPackIDs;
            if (availableSlot < 0 || rotation.Length == 0 ||
                !supplyThreshold.TryConsumeNextMilestone(Resonance, supplyRules.supplyInterval)) return;

            int pack = rotation[nextSupplyPack++ % rotation.Length];
            SupplyDrops.Set(availableSlot, new SupplyDrop
            {
                Position = SampleDropPosition(1f),
                Pack = pack,
                Landing = TickTimer.CreateFromSeconds(Runner, SupplyLandingSeconds),
                Serial = ++supplySerial
            });
        }

        private Vector3 SampleDropPosition(float downwardOffset)
        {
            Vector3 half = supplyDropArea.size * 0.5f;
            var local = new Vector3(UnityEngine.Random.Range(-half.x, half.x),
                UnityEngine.Random.Range(-half.y, half.y), UnityEngine.Random.Range(-half.z, half.z));
            return supplyDropArea.transform.TransformPoint(local) - Vector3.up * downwardOffset;
        }

        private bool TryCollectSupply(int index, SupplyDrop drop)
        {
            var pack = supplyRules.packs[drop.Pack];
            Vector3 position = SupplyPackPosition(drop);
            var visual = GetSupplyVisual(index, drop, position);
            if (!visual.activeInHierarchy) return false;
            var trigger = supplyTriggers[index];
            foreach (var player in Runner.CommittedPlayers)
            {
                if (!TryGetActor(player, out var actor) || actor.Health <= 0 ||
                    !Touches(trigger, position, Quaternion.identity, actor)) continue;
                bool collected = pack.health > 0
                    ? actor.TryApplySupply(pack.health, 0)
                    : actor.TryCollectAuthoredAmmo(pack.ammunition, pack.projectiles, pack.weaponId, position);
                if (collected) return true;
            }
            return false;
        }

        private Vector3 SupplyPackPosition(SupplyDrop drop)
        {
            float elapsed = (Runner.Tick.Raw - drop.Landing.TargetTick.Value) * Runner.DeltaTime;
            return drop.Position - Vector3.up * 0.1f + Physics.gravity * (0.5f * elapsed * elapsed);
        }

        private void ResetSupplies()
        {
            for (int index = 0; index < SupplySlotCount; index++)
            {
                SupplyDrops.Set(index, default);
                ClearSupplyVisual(index);
            }
            supplyThreshold.Reset();
            nextSupplyPack = 0;
        }

        private GameObject GetSupplyVisual(int index, SupplyDrop drop, Vector3 position)
        {
            if (supplyVisualSerial[index] != drop.Serial)
            {
                ClearSupplyVisual(index);
                var prefab = matchRuntime.FindPrefab(supplyRules.packs[drop.Pack].prefab.AssetGUID);
                var visual = CreateVisualOnly(prefab, position, transform, keepTriggers: HasStateAuthority);
                supplyVisuals[index] = visual;
                if (HasStateAuthority) supplyTriggers[index] = visual.GetComponentInChildren<Collider>(true);
                supplyVisualSerial[index] = drop.Serial;
            }
            var pack = supplyVisuals[index];
            pack.transform.position = position;
            return pack;
        }

        private void ClearSupplyVisual(int index)
        {
            if (supplyVisuals[index] != null) Destroy(supplyVisuals[index]);
            supplyVisuals[index] = null;
            supplyTriggers[index] = null;
            supplyVisualSerial[index] = 0;
        }

        private void RenderSupplies()
        {
            if (!UsesMap || Runner.GameMode == GameMode.Server) return;
            for (int index = 0; index < SupplySlotCount; index++)
            {
                var drop = SupplyDrops[index];
                if (renderedSupply[index] != drop.Serial)
                {
                    if (supplyDeliveries[index] != null) Destroy(supplyDeliveries[index].gameObject);
                    supplyDeliveries[index] = null;
                    renderedSupply[index] = drop.Serial;
                }

                bool active = drop.Landing.IsRunning;
                if (active && !drop.Landing.Expired(Runner))
                {
                    var delivery = supplyDeliveries[index];
                    if (delivery == null)
                    {
                        delivery = Instantiate(supplyRules.deliveryPrefab, transform).GetComponent<LootDelivery>();
                        delivery.Dispatch(drop.Position, supplyRules.deliverySeconds);
                        supplyDeliveries[index] = delivery;
                    }
                    float elapsed = SupplyLandingSeconds - drop.Landing.RemainingTime(Runner).Value;
                    delivery.Seek(Mathf.Max(0, elapsed));
                    continue;
                }

                if (supplyDeliveries[index] != null)
                {
                    supplyDeliveries[index].Land();
                    Destroy(supplyDeliveries[index].gameObject);
                    supplyDeliveries[index] = null;
                }
                if (active) GetSupplyVisual(index, drop, SupplyPackPosition(drop));
                else if (supplyVisualSerial[index] != 0) ClearSupplyVisual(index);
            }
        }
    }
}
