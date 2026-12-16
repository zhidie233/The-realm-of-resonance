using System;
using R3;
using Resonance.Core;
using TMPro;
using UnityEngine;

namespace Resonance.UI
{
    public class HeldWeaponUI : MonoBehaviour
    {
        [SerializeField] private TextMeshProUGUI AmmoText;
        [SerializeField] private TextMeshProUGUI ClipText;
        [SerializeField] private TextMeshProUGUI FireTypeText;
        public Gradient AmmoTextColorGradient;

        private IDisposable subscription;

        private void OnEnable() =>
            subscription = RuntimeHud.Current?.Weapon.Subscribe(Render);

        private void OnDisable() => subscription?.Dispose();

        private void Render(WeaponHudValue? snapshot)
        {
            var weapon = snapshot.GetValueOrDefault();
            bool hasAmmo = snapshot.HasValue && !weapon.Melee;
            var fill = weapon.MagazineSize > 0 ? (float)weapon.Magazine / weapon.MagazineSize : 0;
            var color = hasAmmo ? AmmoTextColorGradient.Evaluate(fill) : Color.white;
            AmmoText.text = hasAmmo ? weapon.Magazine.ToString() : "--";
            ClipText.text = !hasAmmo ? "--" : weapon.Infinite ? "∞" : weapon.Reserve.ToString();
            AmmoText.color = ClipText.color = color;
            if (FireTypeText != null) FireTypeText.text = weapon.FireMode ?? "--";
        }
    }
}
