using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using System.Collections.Generic;
using UnityEngine;
using Resonance.Foundation;
using Resonance.Core;
using Resonance.Actors;
using Resonance.Match;
using Resonance.Multiplayer;
using Resonance.World;
using Resonance.UI;
using Resonance.Domain.Match;
namespace Resonance.Combat
{
    public partial class FirearmInventory
    {
        public int SwitchNext()
        {
            if (PlayerEquip.Count <= 0 || PlayerEquip == null)
                return 0;

            int next = (this.currentWeaponIndex + 1) % this.PlayerEquip.Count;
            if (PlayerEquip[next] == null) return 0;

            ChangeCurrentWeaponTo(next);
            return currentWeaponIndex;
        }

        public int SwitchPrevious()
        {
            if (PlayerEquip.Count <= 0 || PlayerEquip == null)
                return 0;

            int next = 0;
            if (this.currentWeaponIndex != 0)
            {
                next = (this.currentWeaponIndex - 1) % this.PlayerEquip.Count;
            }
            else
            {
                next = PlayerEquip.Count - 1;
            }
            if (PlayerEquip[next] == null) return 0;
            ChangeCurrentWeaponTo(next);
            return currentWeaponIndex;
        }

        public void DoFastKnifeShot()
        {
            var equippedKnife = PlayerEquip[3];
            if (equippedKnife == null || equippedKnife.Info.Type != FirearmType.Knife) return;

            PreviousGun = currentWeaponIndex;
            isFastFire = true;
            currentWeaponIndex = 3;
            PlayerEquip[PreviousGun].gameObject.SetActive(false);
            equippedKnife.gameObject.SetActive(true);
            equippedKnife.QuickMelee(OnReturnWeapon);
            CanSwitch = false;
        }

        public void DoSingleGrenadeThrow()
        {
            var equippedGrenade = PlayerEquip[2];
            if (equippedGrenade == null || equippedGrenade.Info.Type != FirearmType.Grenade) return;

            PreviousGun = currentWeaponIndex;
            isFastFire = true;
            currentWeaponIndex = 2;
            PlayerEquip[PreviousGun].gameObject.SetActive(false);
            equippedGrenade.gameObject.SetActive(true);
            equippedGrenade.FastGrenadeFireAsync(OnReturnWeapon).Forget();
            CanSwitch = false;
        }

        public void OnReturnWeapon()
        {
            PlayerEquip[currentWeaponIndex].gameObject.SetActive(false);
            currentWeaponIndex = PreviousGun;
            PlayerEquip[currentWeaponIndex].gameObject.SetActive(true);
            CurrentGun = PlayerEquip[currentWeaponIndex];
            CanSwitch = true;
            isFastFire = false;
            EventBus.Publish(new WeaponSwitchedEvent(PlayerEquip[currentWeaponIndex].WeaponID));
        }

        void TakeWeapon(FirearmController gun, bool forced = false)
        {
            if (!CanSwitch && !forced) return;
            if (gun == null) return;
            gun.gameObject.SetActive(true);
            CanSwitch = true;
        }
        public void BlockWeaponTable()
        {
            foreach (FirearmController g in PlayerEquip) { g.gameObject.SetActive(false); }
            Services.Reticle.Show(false);
            Services.Reticle.Block = true;
            CanSwitch = false;
            playerReferences.playerNetwork.SetWeaponBlocked(1);
        }
        public void ReleaseWeapons(bool takeFirst)
        {
            CanSwitch = true;
            Services.Reticle.Block = false;
            Services.Reticle.Show(true);

            if (!HasAWeaponActive())
            {
                if (takeFirst) TakeWeapon(PlayerEquip[0]);
                else TakeWeapon(PlayerEquip[currentWeaponIndex]);
            }

            playerReferences.playerNetwork.SetWeaponBlocked(0);
        }
        public void UnEquipEverything()
        {
            foreach (FirearmController g in PlayerEquip) { g.gameObject.SetActive(false); }
            for (int i = 0; i < PlayerEquip.Count; i++)
            {
                PlayerEquip[i] = null;
            }
            Services.Reticle.Show(false);
            Services.Reticle.Block = true;
            EventBus.Publish(new WeaponSwitchedEvent(-1));
            Services.Hud.PlayerUI.WeaponStatsUI.SetActive(false);
        }

        public void SetInfiniteAmmoToAllEquipped(bool infinite)
        {
            AllGuns.ForEach((x) =>
            {
                if (x != null) x.SetInfiniteAmmo(infinite);
            });
        }
        public void ChangeTo(int WeaponTableIndex)
        {
            ChangeGun(currentWeaponIndex, AllGuns[WeaponTableIndex].gameObject, currentWeaponIndex, destroyCancellationToken).Forget();
            PlayerEquip[currentWeaponIndex] = AllGuns[WeaponTableIndex];
        }
        public void ChangeToInstant(int WeaponTableIndex)
        {
            PlayerEquip[currentWeaponIndex].gameObject.SetActive(false);
            AllGuns[WeaponTableIndex].gameObject.SetActive(true);
            PlayerEquip[currentWeaponIndex] = AllGuns[WeaponTableIndex];
            EventBus.Publish(new WeaponSwitchedEvent(PlayerEquip[currentWeaponIndex].WeaponID));
        }
        public void ChangeCurrentWeaponTo(int nextSlotID)
        {
            if (currentWeaponIndex == nextSlotID || PlayerEquip[nextSlotID] == null) return;
            if (!CanSwitch || Services.Rules.isChatOpen)
                return;

            var next = PlayerEquip[nextSlotID];
            if (next == null || !next.CanBeTaken()) return;

            PreviousGun = currentWeaponIndex;
            ChangeGun(currentWeaponIndex, next.gameObject, nextSlotID, destroyCancellationToken).Forget();
            currentWeaponIndex = nextSlotID;
        }
        private async UniTask ChangeGun(int IDfrom, GameObject t_next, int newID, CancellationToken cancellationToken)
        {
            CanSwitch = false;
            Services.Equipment?.SetEquippedSlot(newID);
            float hideTime = PlayerEquip[IDfrom].DisableWeapon();
            if (changeWeaponStyle == ChangeWeaponStyle.CounterStrike)
            {
                PlayerEquip[IDfrom].gameObject.SetActive(false);
            }
            else if (changeWeaponStyle == ChangeWeaponStyle.HideAndDraw)
            {
                HeadAnimator?.Play("SwichtGun", 0, 0);
                await UniTask.Delay(TimeSpan.FromSeconds(Mathf.Max(0, SwitchTime)), cancellationToken: cancellationToken);
            }
            else if (changeWeaponStyle == ChangeWeaponStyle.HideCompletelyAndThenDraw)
            {
                HeadAnimator?.Play("SwichtGun", 0, 0);
                await UniTask.Delay(TimeSpan.FromSeconds(Mathf.Max(0, hideTime)), cancellationToken: cancellationToken);
            }
            foreach (FirearmController guns in AllGuns)
            {
                if (guns.gameObject.activeSelf == true)
                {
                    guns.gameObject.SetActive(false);
                }
            }
            TakeWeapon(PlayerEquip[newID], true);
            EventBus.Publish(new WeaponSwitchedEvent(PlayerEquip[newID].WeaponID));
        }
    }
}
