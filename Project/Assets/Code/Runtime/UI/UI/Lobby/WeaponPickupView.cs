using Resonance.Core;
using Resonance.Multiplayer.Fusion;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Resonance.UI
{
    public sealed class WeaponPickupView : MonoBehaviour
    {
        [SerializeField] private GameObject content;
        [SerializeField] private TMP_Text mainText;
        [SerializeField] private TMP_Text keyText;
        [SerializeField] private Image icon;
        private SandboxArena arena;
        private ProjectConfigRoot config;
        private int displayed = -1;
        private string displayedKey;

        internal void Bind(SandboxArena match, ProjectConfigRoot rules)
        {
            arena = match;
            config = rules;
        }

        internal void Render()
        {
            if (!arena.TryGetFocusedWeapon(out int id))
            {
                if (content.activeSelf) content.SetActive(false);
                displayed = -1;
                return;
            }
            string key = InputHandler.GetButtonName("Interact");
            if (displayed == id && displayedKey == key) return;
            displayed = id;
            displayedKey = key;
            var weapon = config.GetWeapon(id);
            mainText.text = string.Format(GameTexts.PickUpWeapon, weapon.Name, key);
            keyText.text = key.ToUpperInvariant();
            icon.sprite = weapon.WeaponIcon;
            icon.gameObject.SetActive(icon.sprite != null);
            content.SetActive(true);
        }

        public void PickUp() => arena.RequestLocalWeaponPickup();
    }
}
