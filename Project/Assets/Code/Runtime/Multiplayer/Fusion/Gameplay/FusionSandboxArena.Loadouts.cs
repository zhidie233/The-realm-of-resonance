using System;
using Resonance.Combat;
using Resonance.Domain.Actors;
using UnityEngine;
using UnityEngine.AddressableAssets;

namespace Resonance.Multiplayer.Fusion
{
    public sealed partial class FusionSandboxArena
    {
        [Serializable]
        private sealed class Loadout
        {
            public AssetReferenceT<WeaponDefinition>[] slots = Array.Empty<AssetReferenceT<WeaponDefinition>>();
            public PassiveModifier[] passiveModifiers = Array.Empty<PassiveModifier>();
        }

        [Serializable]
        private struct PassiveModifier
        {
            public GameplayAttribute attribute;
            public ModifierOperation operation;
            public float value;

            public AttributeModifier ToModifier() => new AttributeModifier(attribute, operation, value);
        }

        internal void ApplyClassPassive(int playerClass, AttributeSet attributes, double simulationTime)
        {
            attributes.Remove(GameplayTag.ClassPassive);
            if (playerClass < 0 || playerClass >= loadouts.Length) return;
            var passive = loadouts[playerClass].passiveModifiers;
            if (passive.Length == 0) return;

            var modifiers = new AttributeModifier[passive.Length];
            for (int index = 0; index < passive.Length; index++) modifiers[index] = passive[index].ToModifier();
            attributes.Apply(new GameplayEffect(GameplayTag.ClassPassive, double.PositiveInfinity, 0,
                GameplayTagGroup.PlayerClass, modifiers), simulationTime);
        }

        [SerializeField] private Loadout[] loadouts = Array.Empty<Loadout>();

        internal int GetPlayerClass(int requested) =>
            requested >= 0 && requested < loadouts.Length ? requested : 0;

        internal WeaponDefinition GetWeapon(int playerClass, int slot)
        {
            if (playerClass >= 0 && playerClass < loadouts.Length)
            {
                var slots = loadouts[playerClass].slots;
                if (slot >= 0 && slot < slots.Length) return FindConfiguration(slots[slot]);
            }
            return slot == 0 ? PrimaryWeapon : null;
        }
    }
}
