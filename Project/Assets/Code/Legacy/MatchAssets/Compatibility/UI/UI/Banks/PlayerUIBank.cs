using System;
using R3;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using Resonance.Foundation;
using Resonance.Core;
namespace Resonance.UI
{

    public class PlayerUIBank : MonoBehaviour
    {
        [Header("REFERENCES")]
        public Canvas PlayerUICanvas;
        public GameObject KillZoneUI;
        public GameObject WeaponStatsUI;
        public GameObject playerStatsUI;
        public GameObject MaxKillsUI;
        public GameObject TimeUIRoot;
        public Image PlayerStateIcon;
        public Image HealthBar;
        public CanvasGroup DamageAlpha;
        public TextMeshProUGUI TimeText;
        public TextMeshProUGUI HealthText;

        private IDisposable healthSubscription;

        private void OnEnable() => healthSubscription = RuntimeHud.Current?.Health.Subscribe(RenderHealth);

        private void OnDisable() => healthSubscription?.Dispose();

        private void RenderHealth(HealthHudValue? snapshot)
        {
            if (!snapshot.HasValue) return;
            var value = snapshot.Value;
            if (HealthText != null)
            {
                HealthText.text = value.Health.ToString();
                HealthText.color = value.Color;
            }
            if (HealthBar != null)
            {
                HealthBar.fillAmount = value.Fill;
                HealthBar.color = value.Color;
            }
        }

        private void Awake()
        {
            UpdateUIDisplay();
        }

        public void UpdateUIDisplay()
        {
            TimeUIRoot.SetActive(UIReferences.Instance.UIMask.IsEnumFlagPresent(RoomUILayers.Time));
            WeaponStatsUI.SetActive(UIReferences.Instance.UIMask.IsEnumFlagPresent(RoomUILayers.WeaponData));
            playerStatsUI.SetActive(UIReferences.Instance.UIMask.IsEnumFlagPresent(RoomUILayers.PlayerStats));
            if (EquipmentScreen.Instance != null) EquipmentScreen.Instance.SetActive(UIReferences.Instance.UIMask.IsEnumFlagPresent(RoomUILayers.Equipment));
            EventBus.Publish(new UIMaskChangedEvent(UIReferences.Instance.UIMask));
        }
    }
}
