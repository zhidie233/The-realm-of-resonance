using System;
using Fusion;
using UnityEngine;

namespace Resonance.Multiplayer.Fusion
{
    public sealed partial class FusionSandboxArena
    {
        private const int ScenePickupCapacity = 64;

        [Serializable]
        private struct ScenePickup
        {
            public Collider trigger;
            public int health;
            public int bullets;
            public int projectiles;
            public int weaponId;
            public float respawnAfter;
        }

        private struct PickupState : INetworkStruct
        {
            public NetworkBool Collected;
            public TickTimer RespawnAt;
        }

        [SerializeField] private ScenePickup[] scenePickups = Array.Empty<ScenePickup>();
        [Networked, Capacity(ScenePickupCapacity)] private NetworkArray<PickupState> ScenePickups => default;

        private void UpdateScenePickups()
        {
            for (int i = 0; i < scenePickups.Length; i++)
            {
                var pickup = scenePickups[i];
                if (pickup.trigger == null) continue;
                var state = ScenePickups[i];
                if (state.Collected)
                {
                    if (state.RespawnAt.Expired(Runner)) ScenePickups.Set(i, default);
                    continue;
                }

                foreach (var player in Runner.CommittedPlayers)
                {
                    if (!TryGetActor(player, out var actor) || actor.Health <= 0 || !Touches(pickup.trigger, actor)) continue;
                    bool consumed = pickup.health > 0
                        ? actor.TryApplySupply(pickup.health, 0)
                        : actor.TryCollectAuthoredAmmo(pickup.bullets, pickup.projectiles, pickup.weaponId,
                            pickup.trigger.transform.position);
                    if (!consumed) continue;
                    ScenePickups.Set(i, new PickupState
                    {
                        Collected = true,
                        RespawnAt = pickup.respawnAfter > 0f
                            ? TickTimer.CreateFromSeconds(Runner, pickup.respawnAfter)
                            : TickTimer.None
                    });
                    break;
                }
            }
        }

        private static bool Touches(Collider trigger, FusionSandboxActor actor) =>
            Touches(trigger, trigger.transform.position, trigger.transform.rotation, actor);

        private static bool Touches(Collider trigger, Vector3 position, Quaternion rotation, FusionSandboxActor actor)
        {
            return actor.TryGetComponent<Collider>(out var body) && Physics.ComputePenetration(trigger,
                position, rotation, body, body.transform.position,
                body.transform.rotation, out _, out _);
        }

        private void RenderScenePickups()
        {
            for (int i = 0; i < scenePickups.Length; i++)
            {
                var trigger = scenePickups[i].trigger;
                if (trigger == null) continue;
                bool active = !ScenePickups[i].Collected;
                if (trigger.gameObject.activeSelf != active) trigger.gameObject.SetActive(active);
            }
        }

        private void ResetScenePickups()
        {
            for (int i = 0; i < scenePickups.Length; i++) ScenePickups.Set(i, default);
        }
    }
}
