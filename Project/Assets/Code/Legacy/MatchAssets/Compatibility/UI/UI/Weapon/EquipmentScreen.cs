using DG.Tweening;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using System;
using Resonance.Core;
using Resonance.Combat;
namespace Resonance.UI
{

    public class EquipmentScreen : MonoBehaviour
    {
        [Serializable]
        public enum VisibilityMode
        {
            AutoHide,
            AlwaysShow,
        }

        [Flags]
        public enum EquipmentFlags : byte
        {
            None = 0,
            Animated = 1
        }

        private static EquipmentScreen _instance;
        public static EquipmentScreen Instance
        {
            get
            {
                if (_instance == null) { _instance = FindObjectOfType<EquipmentScreen>(); }
                if(_instance == null) { _instance = UIReferences.Instance.GetComponentInChildren<EquipmentScreen>(true); }
                return _instance;
            }
        }

        [SerializeField] private VisibilityMode showMode = VisibilityMode.AutoHide;
        [SerializeField] private RectTransform BackRect = null;
        [SerializeField] private RectTransform[] SlotsGroups = null;
        [SerializeField] private CanvasGroup Alpha = null;
        [SerializeField] private AnimationCurve transitionCurve = AnimationCurve.EaseInOut(0, 0, 1, 1);
        private int current = 0;
        private Image[] IconsImg = null;
        private Sequence transition;

        private void Awake()
        {
            Alpha.alpha = 0;
            Alpha.gameObject.SetActive(false);
            IconsImg = new Image[SlotsGroups.Length];
            for (int i = 0; i < SlotsGroups.Length; i++)
            {
                IconsImg[i] = SlotsGroups[i].GetComponentInChildren<Image>();
            }
            IconsImg[0].CrossFadeColor(Color.black, 0.1f, true, true);
        }

        public void SetVisibility(VisibilityMode visibility)
        {
            showMode = visibility;
            if (showMode == VisibilityMode.AlwaysShow)
            {
                transition?.Kill();
                if (Alpha.alpha <= 0)
                {
                    ChangeSlot(current);
                }
            }
        }

        public void SetEquipment(List<FirearmController> guns)
        {
            for (int i = 0; i < SlotsGroups.Length; i++)
            {
                IconsImg[i].canvasRenderer.SetColor(Color.white);
                if (guns[i] == null || guns[i].Info == null) { SlotsGroups[i].gameObject.SetActive(false); continue; }

                Image img = SlotsGroups[i].GetComponentInChildren<Image>(false);
                img.sprite = guns[i].Info.WeaponIcon;
            }
            BackRect.position = SlotsGroups[0].position;
            current = 0;
            IconsImg[0].canvasRenderer.SetColor(Color.black);
        }

        public void ReplaceSlot(int slot, FirearmController newGun)
        {
            if (IconsImg[slot].sprite == null)
            {
                Color c = IconsImg[slot].color;
                c.a = 1;
                IconsImg[slot].color = c;
            }
            IconsImg[slot].sprite = newGun.Info.WeaponIcon;
            SlotsGroups[slot].gameObject.SetActive(true);
        }

        public void SetEquippedSlot(int nextSlot)
        {
            if (!ProjectConfigRoot.Instance.ShowWeaponEquipment) return;

            ChangeSlot(nextSlot);
        }

        public void ClearSlots(EquipmentFlags flags = EquipmentFlags.None)
        {
            for (int i = 0; i < IconsImg.Length; i++)
            {
                IconsImg[i].sprite = null;
                Color c = IconsImg[i].color;
                c.a = 0;
                IconsImg[i].color = c;
            }
            if (flags.IsEnumFlagPresent(EquipmentFlags.Animated))
            {
                ChangeSlot(current);
            }
        }

        private void ChangeSlot(int nextSlot)
        {
            transition?.Kill();
            int previous = current;
            current = nextSlot;
            Alpha.gameObject.SetActive(true);
            transition = DOTween.Sequence()
                .Append(DOTween.To(() => Alpha.alpha, value => Alpha.alpha = value, 1, (1 - Alpha.alpha) / 4)
                    .SetEase(Ease.Linear))
                .AppendCallback(() =>
                {
                    IconsImg[previous].CrossFadeColor(Color.white, 0.3f, true, true);
                    IconsImg[nextSlot].CrossFadeColor(Color.black, 0.3f, true, true);
                })
                .Append(DOTween.To(progress =>
                    BackRect.position = Vector3.Lerp(SlotsGroups[previous].position, SlotsGroups[nextSlot].position, progress),
                    0f, 1f, 1 / 5.5f).SetEase(transitionCurve));
            if (showMode == VisibilityMode.AutoHide)
            {
                transition.AppendInterval(2.5f)
                    .Append(DOTween.To(() => Alpha.alpha, value => Alpha.alpha = value, 0, 0.25f).SetEase(Ease.Linear))
                    .OnComplete(() => Alpha.gameObject.SetActive(false));
            }
        }

        private void OnDisable() => transition?.Kill();

        public void SetActive(bool active)
        {
            Alpha.gameObject.SetActive(active);
        }

        public VisibilityMode GetVisibilityMode()
        {
            return showMode;
        }
    }
}
