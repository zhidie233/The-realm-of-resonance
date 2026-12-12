using System.Collections.Generic;
using Fusion;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Resonance.Multiplayer.Fusion
{
    public sealed partial class FusionSandboxArena
    {
        public bool LocalMenuOpen { get; set; }
        public bool LocalChatOpen { get; set; }
        private int suicideFrames;
        private (byte Slot, sbyte Cycle, bool Melee, bool Throw) weaponInput;
        private bool pickupInput;

        public void RequestLocalSuicide() => suicideFrames = 3;
        public void RequestLocalWeaponPickup() => pickupInput = true;
        private Vector2 lastAim = Vector2.up;
        private readonly Queue<Vector2> lookHistory = new Queue<Vector2>();
        private Vector2 lookAverage;
        private float targetLookYaw;
        private float targetLookPitch;
        private float aimFieldOfViewRatio = 1f;
        private bool wasAiming;

        private static int Direction(bool positive, bool negative) => (positive ? 1 : 0) - (negative ? 1 : 0);

        private void Update()
        {
            if (!IsSpawned || !UsesMap || InputSource != null || LocalMenuOpen || LocalChatOpen ||
                !TryGetLocalCombatState(out var actor) || actor.Health <= 0) return;
            var actions = matchRuntime.ReadWeaponControls();
            if (actions.Slot != 0) weaponInput.Slot = actions.Slot;
            if (actions.Cycle != 0) weaponInput.Cycle = actions.Cycle;
            weaponInput.Melee |= actions.Melee;
            weaponInput.Throw |= actions.Throw;
            pickupInput |= matchRuntime.PickupPressed();
        }

        private void CollectInput(NetworkRunner runner, NetworkInput input)
        {
            if (InputSource != null)
            {
                input.Set(InputSource());
                return;
            }

            var configured = UsesMap ? Runner.GetComponent<FusionRunnerMatchRules>()?.Runtime?.ReadControls() : null;
            if (LocalMenuOpen || LocalChatOpen)
            {
                weaponInput = default;
                pickupInput = false;
                input.Set(new FusionSandboxInput
                {
                    Aim = lastAim, LookPitch = lookPitch, PlayerClass = (byte)(configured?.PlayerClass ?? 0)
                });
                return;
            }
            var keyboard = Keyboard.current;
            var move = Vector2.zero;
            if (keyboard != null)
            {
                move.x += Direction(keyboard.dKey.isPressed, keyboard.aKey.isPressed);
                move.y += Direction(keyboard.wKey.isPressed, keyboard.sKey.isPressed);
            }
            move = Vector2.ClampMagnitude(configured?.Movement ?? move, 1);
            float climb = move.y;
            var aim = move.sqrMagnitude > 0 ? move.normalized : Vector2.up;
            float simulatedPitch = lookPitch;
            if (UsesMap)
            {
                TryGetLocalCombatState(out var actor);
                if (actor != null && actor.Health == 0)
                {
                    weaponInput = default;
                    pickupInput = false;
                    input.Set(default(FusionSandboxInput));
                    return;
                }
                if (!hasLookDirection && actor != null)
                {
                    ResetLook(actor.transform.eulerAngles.y);
                    hasLookDirection = true;
                }
                if (lastPointerFrame != Time.frameCount)
                {
                    lastPointerFrame = Time.frameCount;
                    if (configured.HasValue && Cursor.lockState == CursorLockMode.Locked)
                        ApplyLook(configured.Value.Look, actor != null && actor.IsAiming);
                    else if (!configured.HasValue && Mouse.current != null)
                    {
                        var pointer = Mouse.current.delta.ReadValue() * 0.08f;
                        lookYaw += pointer.x;
                        lookPitch = Mathf.Clamp(lookPitch - pointer.y, -80, 80);
                    }
                    if (actor != null && actor.OnLadder)
                        targetLookYaw = lookYaw = actor.transform.eulerAngles.y;
                }
                simulatedPitch = actor != null ? lookPitch - actor.WeaponKick : lookPitch;
                var yaw = Quaternion.Euler(0, lookYaw, 0);
                var direction = yaw * new Vector3(move.x, 0, move.y);
                move = new Vector2(direction.x, direction.z);
                var forward = yaw * Vector3.forward;
                aim = new Vector2(forward.x, forward.z);
            }
            lastAim = aim;
            bool suicide = suicideFrames > 0;
            if (suicide) suicideFrames--;
            input.Set(new FusionSandboxInput
            {
                Move = move,
                Aim = aim,
                Suicide = suicide,
                PlayerName = configured?.PlayerName ?? string.Empty,
                LookPitch = simulatedPitch,
                SwitchFireMode = UsesMap && configured?.SwitchFireMode == true,
                AimDownSights = UsesMap && (configured?.AimDownSights ?? Mouse.current?.rightButton.isPressed == true),
                Fire = configured?.Fire ?? (Mouse.current?.leftButton.isPressed == true
                    || (!UsesMap && keyboard?.spaceKey.isPressed == true)),
                Jump = UsesMap && (configured?.Jump ?? keyboard?.spaceKey.isPressed == true),
                Reload = UsesMap && (configured?.Reload ?? keyboard?.rKey.isPressed == true),
                PlayerClass = (byte)(configured?.PlayerClass ?? 0),
                WeaponSlot = weaponInput.Slot,
                WeaponCycle = weaponInput.Cycle,
                QuickMelee = weaponInput.Melee,
                QuickThrow = weaponInput.Throw,
                WeaponPickupSerial = pickupInput ? FocusedWeaponSerial() : 0,
                Sprint = configured?.Sprint ?? keyboard?.leftShiftKey.isPressed == true,
                Stealth = configured?.Stealth == true,
                Crouch = configured?.Crouch ?? keyboard?.leftCtrlKey.isPressed == true,
                Climb = climb,
            });
            weaponInput = default;
            pickupInput = false;
        }

        private void ResetLook(float yaw)
        {
            targetLookYaw = lookYaw = yaw;
            targetLookPitch = lookPitch = 0;
            lookAverage = Vector2.zero;
            lookHistory.Clear();
            wasAiming = false;
        }

        private void ApplyLook(FusionLookControls controls, bool aiming)
        {
            if (aiming && !wasAiming && controls.RelativeAim)
                aimFieldOfViewRatio = arenaCamera.fieldOfView / hipFieldOfView;
            wasAiming = aiming;
            var delta = aiming ? controls.Delta * controls.AimSensitivity *
                (controls.RelativeAim ? aimFieldOfViewRatio : 1) : controls.Delta;
            if (controls.SmoothingFrames > 0)
            {
                lookHistory.Enqueue(delta);
                while (lookHistory.Count >= controls.SmoothingFrames) lookHistory.Dequeue();
                foreach (var sample in lookHistory) lookAverage += sample;
                lookAverage /= lookHistory.Count;
                delta = lookAverage;
            }
            targetLookYaw += delta.x;
            targetLookPitch -= delta.y;
            if (controls.ClampPitch)
                targetLookPitch = Mathf.Clamp(targetLookPitch, controls.PitchLimits.x, controls.PitchLimits.y);
            float blend = controls.LerpSpeed > 0 ? Time.deltaTime * controls.LerpSpeed : 1;
            lookYaw = Mathf.LerpAngle(lookYaw, targetLookYaw, blend);
            lookPitch = Mathf.Lerp(lookPitch, targetLookPitch, blend);
        }
    }
}
