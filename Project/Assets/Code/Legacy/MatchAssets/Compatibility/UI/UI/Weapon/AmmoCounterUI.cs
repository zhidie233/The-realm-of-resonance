using UnityEngine;
using TMPro;
using Resonance.Foundation;
using Resonance.Core;
namespace Resonance.UI
{
    public class AmmoCounterUI : MonoBehaviour
    {
        [GameToggle] public bool forceUpperCase = true;
        public TextMeshProUGUI indicatorText;

        private readonly Color m_warningColor = Color.yellow;
        private readonly Color m_alertColor = Color.red;

        private void OnEnable()
        {
            SetActive(false);
            EventBus.Subscribe<LocalAmmoUpdatedEvent>(OnEvt_onLocalPlayerAmmoUpdate_OnLocalAmmoChange);
            EventBus.Subscribe<WeaponSwitchedEvent>(OnEvt_onChangeWeapon_onWeaponChanged);
        }

        private void OnDisable()
        {
            EventBus.Unsubscribe<LocalAmmoUpdatedEvent>(OnEvt_onLocalPlayerAmmoUpdate_OnLocalAmmoChange);
            EventBus.Unsubscribe<WeaponSwitchedEvent>(OnEvt_onChangeWeapon_onWeaponChanged);
        }

        void OnLocalAmmoChange(int ammoCount)
        {
            var player = RuntimeServices.LocalPlayerReferences;
            if (player == null) return;

            var weapon = player.gunManager.GetCurrentWeapon();
            if (weapon == null) return;

            var type = weapon.Info.Type;
            if (type == FirearmType.Knife) { SetActive(false); return; }

            int bullets = weapon.bulletsLeft;
            if (bullets <= 0)
            {
                SetText(GameTexts.OutOfAmmo);
                SetColor(m_alertColor);
                return;
            }

            if (type == FirearmType.Grenade || type == FirearmType.Launcher)
            {
                SetActive(false);
                return;
            }

            int max = weapon.bulletsPerClip;
            if (max <= 4) { SetActive(false); return; }

            int third = Mathf.FloorToInt(max / 3);

            if (bullets > third) { SetActive(false); return; }

            int five = Mathf.FloorToInt(max / 5);
            if (bullets <= third && bullets > five)
            {
                SetText(GameTexts.Reload.ToUpper());
                SetColor(Color.white);
                return;
            }

            SetText(GameTexts.LowAmmo);
            SetColor(m_warningColor );
        }

        void onWeaponChanged(int newWeapon)
        {
            OnLocalAmmoChange(0);
        }

        private void SetText(string text)
        {
            if (indicatorText == null) return;
            if (forceUpperCase) text = text.ToUpper();
            indicatorText.text = text;
            SetActive(true);
        }

        private void SetColor(Color color)
        {
            if (indicatorText == null) return;
            indicatorText.color = color;
        }

        public void SetActive(bool active)
        {
            if (indicatorText == null) return;

            indicatorText.gameObject.SetActive(active);
        }


        private void OnEvt_onLocalPlayerAmmoUpdate_OnLocalAmmoChange(LocalAmmoUpdatedEvent e) => OnLocalAmmoChange(e.AmmoCount);
        private void OnEvt_onChangeWeapon_onWeaponChanged(WeaponSwitchedEvent e) => onWeaponChanged(e.WeaponId);
    }
}
