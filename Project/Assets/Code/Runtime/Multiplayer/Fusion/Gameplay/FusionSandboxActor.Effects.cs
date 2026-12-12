using Fusion;
using Resonance.Domain.Actors;
using UnityEngine;

namespace Resonance.Multiplayer.Fusion
{
    public sealed partial class FusionSandboxActor
    {
        private float lastGravityScale = float.NaN;
        [Networked] private TickTimer SpawnProtectionTimer { get; set; }
        public bool IsSpawnProtected => SpawnProtectionTimer.IsRunning && !SpawnProtectionTimer.Expired(Runner);
        public int SpawnProtectionSecondsRemaining =>
            Mathf.CeilToInt(SpawnProtectionTimer.RemainingTime(Runner) ?? 0);

        private void StartSpawnProtection()
        {
            float seconds = Arena.SpawnProtectionSeconds;
            if (!Arena.UsesMap || IsBot || seconds <= 0) return;
            SpawnProtectionTimer = TickTimer.CreateFromSeconds(Runner, seconds);
            attributes.Apply(new GameplayEffect(GameplayTag.SpawnProtection, seconds, 0, GameplayTagGroup.None),
                Runner.SimulationTime);
        }

        private void UpdateGravityEffect()
        {
            float gravity = Arena.GravityScale;
            if (gravity == lastGravityScale) return;
            lastGravityScale = gravity;
            if (Mathf.Approximately(gravity, 1f))
            {
                attributes.Remove(GameplayTag.LowGravity);
                attributes.Remove(GameplayTag.HighGravity);
                return;
            }

            var tag = gravity < 1f ? GameplayTag.LowGravity : GameplayTag.HighGravity;
            attributes.Apply(new GameplayEffect(tag, double.PositiveInfinity, 0, GameplayTagGroup.Gravity,
                new AttributeModifier(GameplayAttribute.Gravity, ModifierOperation.Multiply, gravity)), Runner.SimulationTime);
        }
    }
}
