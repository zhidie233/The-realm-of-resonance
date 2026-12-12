using UnityEngine;
using UnityEngine.UI;
using TMPro;
using Resonance.Foundation;
using Resonance.Core;
using Resonance.Combat;
namespace Resonance.UI
{
    [UnityEngine.Scripting.APIUpdating.MovedFrom(true, sourceAssembly: "Resonance.Runtime")]
    public class PickUpUI : MonoBehaviour
    {
        public struct DisplayInformation
        {
            public string Text;
            public Sprite Icon;
            public string InputName;
        }

        private static PickUpUI _instance;
        public static PickUpUI Instance
        {
            get
            {
                if (_instance == null) { _instance = FindObjectOfType<PickUpUI>(); }
                return _instance;
            }
        }

        public GameObject content;
        public TextMeshProUGUI mainText;
        public Image iconImg;
        public TextMeshProUGUI keyText;

        private FirearmPickUp CacheGunPickUp = null;

        private void OnEnable()
        {
            EventBus.Subscribe<LocalPlayerDiedEvent>(OnEvt_onLocalPlayerDeath_OnLocalDeath);
        }

        private void OnDisable()
        {
            EventBus.Unsubscribe<LocalPlayerDiedEvent>(OnEvt_onLocalPlayerDeath_OnLocalDeath);
        }

        void OnLocalDeath()
        {
            Hide();
        }

        public void OnOverWeapon(FirearmPickUp gunPickUp)
        {
            if (gunPickUp == null) return;

            var info = gunPickUp.GunInfo;
            var inputName = InputHandler.GetButtonName("Interact");
            string t =  string.Format(GameTexts.PickUpWeapon, info.Name, inputName);
            Show(new DisplayInformation()
            {
                Text = t,
                Icon = info.WeaponIcon,
                InputName = inputName
            });
            CacheGunPickUp = gunPickUp;
        }

        public void Show(DisplayInformation information)
        {
            mainText.text = information.Text;
            iconImg.sprite = information.Icon;
            iconImg.gameObject.SetActive(information.Icon != null);
            if (!CommonUtil.isMobile)
                keyText.text = information.InputName.ToUpper();
            else
                keyText.text = GameTexts.Touch.ToUpper();

            content.SetActive(true);
        }

        public void Hide()
        {
            content.SetActive(false);
        }
        public void OnPickUpClicked()
        {
            if (CacheGunPickUp != null)
            {
                CacheGunPickUp.PickUp();
            }
        }

        private void OnEvt_onLocalPlayerDeath_OnLocalDeath(LocalPlayerDiedEvent e) => OnLocalDeath();
    }
}
