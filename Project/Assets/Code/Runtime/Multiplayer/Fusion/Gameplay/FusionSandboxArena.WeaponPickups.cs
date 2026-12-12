using System.Threading;
using Cysharp.Threading.Tasks;
using Fusion;
using UnityEngine;

namespace Resonance.Multiplayer.Fusion
{
    public sealed partial class FusionSandboxArena
    {
        private const int WeaponDropCapacity = 128;

        private struct WeaponDrop : INetworkStruct
        {
            public int Serial;
            public int Weapon;
            public int Magazine;
            public int Clips;
            public TickTimer Expiry;
            public Vector3 Position;
            public Quaternion Rotation;
        }

        private sealed class DropBody
        {
            public int Serial;
            public Rigidbody Body;
            public BoxCollider Shape;
            public SphereCollider Trigger;
        }

        [Networked, Capacity(WeaponDropCapacity)] private NetworkArray<WeaponDrop> WeaponDrops => default;
        private readonly DropBody[] dropBodies = new DropBody[WeaponDropCapacity];
        private int nextWeaponDrop;
        private int focusedDrop = -1;
        private int focusedDropSerial;
        private int nextPickupScan;
        internal IFusionMatchRuntime MatchRuntime => matchRuntime;

        internal void DropWeaponOnDeath(FusionSandboxActor actor)
        {
            if (!UsesMap || actor.IsBot || !matchRuntime.DiscardWeaponOnDeath) return;
            var settings = matchRuntime.WeaponPickupRules;
            var offset = actor.Team == 2 ? settings.teamTwoDropOffset : settings.teamOneDropOffset;
            var feet = actor.transform.position - Vector3.up * actor.BodyHalfHeight;
            var forward = actor.transform.forward;
            var origin = feet + actor.transform.TransformVector(offset) + forward;
            DropWeapon(actor.CurrentWeapon.PresentationId, actor.Magazine, actor.ReserveClips,
                origin, forward, actor, true);
        }

        internal bool DropWeapon(int weapon, int magazine, int clips, Vector3 origin, Vector3 direction,
            FusionSandboxActor owner, bool expires)
        {
            for (int i = 0; i < WeaponDropCapacity; i++)
            {
                if (WeaponDrops[i].Serial != 0) continue;
                var drop = new WeaponDrop
                {
                    Serial = ++nextWeaponDrop,
                    Weapon = weapon,
                    Magazine = magazine,
                    Clips = clips,
                    Position = origin,
                    Rotation = Quaternion.identity,
                    Expiry = expires ? TickTimer.CreateFromSeconds(Runner, matchRuntime.WeaponPickupRules.lifetime) : TickTimer.None
                };
                WeaponDrops.Set(i, drop);
                var body = CreateDroppedWeapon(drop);
                dropBodies[i] = body;
                ActivateDrop(body, owner, direction, destroyCancellationToken).Forget();
                return true;
            }
            return false;
        }

        private DropBody CreateDroppedWeapon(in WeaponDrop drop)
        {
            var prefab = matchRuntime.WeaponPickup(drop.Weapon);
            var holder = new GameObject(prefab.name + " Pickup");
            holder.SetActive(false);
            holder.transform.SetParent(transform, false);
            var item = Instantiate(prefab, drop.Position, drop.Rotation, holder.transform);
            foreach (var script in item.GetComponentsInChildren<MonoBehaviour>(true)) Destroy(script);
            var body = item.GetComponent<Rigidbody>();
            if (!HasStateAuthority) body.isKinematic = true;
            return new DropBody
            {
                Body = body,
                Shape = item.GetComponent<BoxCollider>(),
                Trigger = item.GetComponent<SphereCollider>(),
                Serial = drop.Serial
            };
        }

        private async UniTask ActivateDrop(DropBody drop, FusionSandboxActor owner, Vector3 direction, CancellationToken cancellation)
        {
            await ActivateVisualAsync(drop.Body.transform.parent.gameObject, cancellation);
            if (drop.Body == null) return;
            if (owner != null)
                foreach (var collider in owner.GetComponentsInChildren<Collider>())
                    Physics.IgnoreCollision(drop.Shape, collider);
            drop.Body.AddForce(direction * matchRuntime.WeaponPickupRules.throwForce);
        }

        private void UpdateDroppedWeapons()
        {
            for (int i = 0; i < WeaponDropCapacity; i++)
            {
                var drop = WeaponDrops[i];
                if (drop.Serial == 0) continue;
                if (drop.Expiry.Expired(Runner))
                {
                    RemoveDroppedWeapon(i);
                    continue;
                }
                var body = dropBodies[i].Body;
                if (drop.Position == body.position && drop.Rotation == body.rotation) continue;
                drop.Position = body.position;
                drop.Rotation = body.rotation;
                WeaponDrops.Set(i, drop);
            }
        }

        private void RestoreDroppedWeapons()
        {
            for (int i = 0; i < WeaponDropCapacity; i++)
            {
                var drop = WeaponDrops[i];
                if (drop.Serial == 0) continue;
                nextWeaponDrop = Mathf.Max(nextWeaponDrop, drop.Serial);
                var body = CreateDroppedWeapon(drop);
                dropBodies[i] = body;
                ActivateVisualAsync(body.Body.transform.parent.gameObject, destroyCancellationToken).Forget();
            }
        }

        private void RenderDroppedWeapons()
        {
            if (HasStateAuthority) return;
            for (int i = 0; i < WeaponDropCapacity; i++)
            {
                var drop = WeaponDrops[i];
                var body = dropBodies[i];
                if (body != null && body.Serial != drop.Serial)
                {
                    ClearDroppedWeapon(i);
                    body = null;
                }
                if (drop.Serial == 0) continue;
                if (body == null)
                {
                    body = CreateDroppedWeapon(drop);
                    dropBodies[i] = body;
                    ActivateVisualAsync(body.Body.transform.parent.gameObject, destroyCancellationToken).Forget();
                }
                body.Body.position = drop.Position;
                body.Body.rotation = drop.Rotation;
            }
        }

        public bool TryGetFocusedWeapon(out int weapon)
        {
            weapon = -1;
            if (LocalChatOpen || LocalMenuOpen || !TryGetLocalCombatState(out var actor) || actor.Health == 0 ||
                !CanFight || !matchRuntime.AllowsWeaponPickup(Mode) || !IsInsideWeaponPickup(actor))
            {
                focusedDrop = -1;
                nextPickupScan = 0;
                return false;
            }

            if (Time.frameCount >= nextPickupScan)
            {
                focusedDrop = FocusedWeaponIndex();
                focusedDropSerial = focusedDrop >= 0 ? WeaponDrops[focusedDrop].Serial : 0;
                nextPickupScan = Time.frameCount + matchRuntime.WeaponPickupRules.scanFrames;
            }

            if (focusedDrop < 0 || WeaponDrops[focusedDrop].Serial != focusedDropSerial ||
                !Touches(dropBodies[focusedDrop].Trigger, actor)) return false;
            weapon = WeaponDrops[focusedDrop].Weapon;
            return true;
        }

        private bool IsInsideWeaponPickup(FusionSandboxActor actor)
        {
            foreach (var body in dropBodies)
                if (body != null && body.Trigger.gameObject.activeInHierarchy && Touches(body.Trigger, actor))
                    return true;
            return false;
        }

        private int FocusedWeaponIndex()
        {
            if (LocalChatOpen || LocalMenuOpen || !TryGetLocalCombatState(out var actor)) return -1;
            var view = arenaCamera.transform;
            return FindWeaponPickup(actor, view.position, view.rotation);
        }

        private int FocusedWeaponSerial() => TryGetFocusedWeapon(out _) ? focusedDropSerial : 0;

        internal void CollectDroppedWeapon(FusionSandboxActor actor, float pitch, int serial)
        {
            var rotation = actor.transform.rotation * Quaternion.Euler(pitch, 0, 0);
            int index = FindWeaponPickup(actor, actor.EyePosition, rotation);
            if (index < 0) return;
            var item = WeaponDrops[index];
            if (item.Serial != serial || item.Expiry.Expired(Runner)) return;
            if (actor.TakeDroppedWeapon(item.Weapon, item.Magazine, item.Clips, rotation * Vector3.forward))
                RemoveDroppedWeapon(index);
        }

        private int FindWeaponPickup(FusionSandboxActor actor, Vector3 origin, Quaternion rotation)
        {
            if (!actor.Object.IsValid || actor.Health == 0 || !CanFight || !matchRuntime.AllowsWeaponPickup(Mode))
                return -1;
            var settings = matchRuntime.WeaponPickupRules;
            var physics = Runner.GetPhysicsScene();
            var forward = rotation * Vector3.forward;
            if (!physics.BoxCast(origin, settings.halfExtents, forward, out var hit, rotation, settings.range,
                    settings.layers, QueryTriggerInteraction.Ignore) &&
                !physics.Raycast(origin, forward, out hit, settings.range, settings.layers, QueryTriggerInteraction.Ignore))
                return -1;
            for (int index = 0; index < WeaponDropCapacity; index++)
            {
                var drop = dropBodies[index];
                if (drop != null && drop.Shape == hit.collider && Touches(drop.Trigger, actor))
                    return index;
            }
            return -1;
        }

        private void RemoveDroppedWeapon(int index)
        {
            WeaponDrops.Set(index, default);
            ClearDroppedWeapon(index);
        }

        private void ClearDroppedWeapon(int index)
        {
            var body = dropBodies[index];
            if (body == null) return;
            body.Body.transform.parent.gameObject.SetActive(false);
            Destroy(body.Body.transform.parent.gameObject);
            dropBodies[index] = null;
        }

    }
}
