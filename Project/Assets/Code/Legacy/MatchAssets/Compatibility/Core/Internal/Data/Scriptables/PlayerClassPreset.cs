using System;
using Resonance.Domain.Actors;
using UnityEngine;
namespace Resonance.Core
{
    [DisallowMultipleComponent, CreateAssetMenu(fileName = "Player Class Preset", menuName = "项目/Player Class/Equipment")]
    public class PlayerClassPreset : ScriptableObject
    {
        [FirearmID] public int Primary = 0;
        [FirearmID] public int Secondary = 1;
        [FirearmID] public int Perks = 2;
        [FirearmID] public int Lethal = 3;

        [SerializeField] private ClassModifier[] passiveModifiers = Array.Empty<ClassModifier>();

        public void ApplyPassive(AttributeSet attributes, double time)
        {
            attributes.Remove(GameplayTag.ClassPassive);
            if (passiveModifiers == null || passiveModifiers.Length == 0) return;

            var modifiers = new AttributeModifier[passiveModifiers.Length];
            for (int index = 0; index < passiveModifiers.Length; index++)
            {
                var modifier = passiveModifiers[index];
                modifiers[index] = new AttributeModifier(modifier.attribute, modifier.operation, modifier.value);
            }
            attributes.Apply(new GameplayEffect(GameplayTag.ClassPassive, double.PositiveInfinity, 0,
                GameplayTagGroup.PlayerClass, modifiers), time);
        }

        [Serializable]
        private struct ClassModifier
        {
            public GameplayAttribute attribute;
            public ModifierOperation operation;
            public float value;
        }

        public void FromString(string str)
        {
            string[] split = str.Split('&');
            Primary = int.Parse(split[0]);
            Secondary = int.Parse(split[1]);
            Perks = int.Parse(split[2]);
            Lethal = int.Parse(split[3]);
        }

        public void FromString(string str, int slot)
        {
            string[] presets = str.Split(',');
            string[] split = presets[slot].Split('&');
            Primary = int.Parse(split[0]);
            Secondary = int.Parse(split[1]);
            Perks = int.Parse(split[2]);
            Lethal = int.Parse(split[3]);
        }

        public FirearmData GetPrimaryGunInfo() => ProjectConfigRoot.Instance.GetWeapon(Primary);
        public FirearmData GetSecondaryGunInfo() => ProjectConfigRoot.Instance.GetWeapon(Secondary);
        public FirearmData GetPerksGunInfo() => ProjectConfigRoot.Instance.GetWeapon(Perks);
        public FirearmData GetLethalGunInfo() => ProjectConfigRoot.Instance.GetWeapon(Lethal);
        public override string ToString() => $"{Primary}&{Secondary}&{Perks}&{Lethal}";
    }
}
