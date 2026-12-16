using System;
using R3;
using Resonance.Core;
using TMPro;
using UnityEngine;

namespace Resonance.Anomaly
{
    public class ResonanceUI : MonoBehaviour
    {
        public TextMeshProUGUI resonanceValueText;
        private IDisposable subscription;

        private void OnEnable() =>
            subscription = RuntimeHud.Current?.Resonance.Subscribe(Render);

        private void OnDisable() => subscription?.Dispose();

        private void Render(float resonance)
        {
            if (resonanceValueText != null)
                resonanceValueText.text = resonance.ToString();
        }
    }
}
