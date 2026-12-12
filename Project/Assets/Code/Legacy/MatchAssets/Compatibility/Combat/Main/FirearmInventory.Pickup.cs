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
        public void PickUpGun(FirearmPickUpData e)
        {
            if (Services.Pickups == null)
            {
                Debug.LogWarning("场景中缺少 PickUpManager。");
                return;
            }
            FirearmController pickedLocalGun = AllGuns.Find(x => x.WeaponID == e.ID);
            if (pickedLocalGun == null)
            {
                Debug.LogWarning($"武器 {e.ID} 未集成到当前玩家预制体。");
                return;
            }
            if (!PlayerEquip.Exists(x => x != null && x.WeaponID == e.ID))
            {
                FirearmData gunInfo = Services.Rules.GetWeapon(e.ID);
                for (int i = 0; i < PlayerEquip.Count; i++)
                {
                    if (PlayerEquip[i] == null)
                    {
                        if (Services.Rules.weaponSlotGuide.CanBeOnSlot(gunInfo.Type, i))
                        {
                            SetUpPickUpWeapon(e, pickedLocalGun, i);
                            if (EquipPickUpMode.IsEnumFlagPresent(SwapOnPickup.OnlyOnEmptySlots | SwapOnPickup.Always))
                            {
                                SwitchToPickUpGun(null, pickedLocalGun, null, i, destroyCancellationToken).Forget();
                                currentWeaponIndex = i;
                            }
                            return;
                        }
                    }
                }
                bool isEmpty = PlayerEquip[currentWeaponIndex] == null;
                int actualID = isEmpty ? -1 : PlayerEquip[currentWeaponIndex].WeaponID;
                int[] info = new int[2];
                int clips = isEmpty ? 3 : (int)PlayerEquip[currentWeaponIndex].RemainingClips;

                info[0] = clips;
                info[1] = isEmpty ? 30 : PlayerEquip[currentWeaponIndex].bulletsLeft;
                FirearmController oldGun;
                if (!Services.Rules.weaponSlotGuide.CanBeOnSlot(gunInfo.Type, currentWeaponIndex))
                {
                    for (int i = 0; i < 4; i++)
                    {
                        if (Services.Rules.weaponSlotGuide.CanBeOnSlot(gunInfo.Type, i))
                        {
                            oldGun = PlayerEquip[i];
                            SetUpPickUpWeapon(e, pickedLocalGun, i);
                            if (EquipPickUpMode == (SwapOnPickup.OnlyOnReplacements | SwapOnPickup.Always))
                            {
                                SwitchToPickUpGun(oldGun, pickedLocalGun, info, i, destroyCancellationToken).Forget();
                                currentWeaponIndex = i;
                            }
                            else
                            {
                                Services.Pickups.ThrowGun(new FirearmDrop
                                {
                                    WeaponID = oldGun.WeaponID,
                                    Origin = GetThrowPosition(),
                                    Direction = GetThrowDirection(),
                                    Clips = info[0],
                                    Bullets = info[1],
                                    AutoDestroy = false
                                });
                            }
                            return;
                        }
                    }
                }
                oldGun = PlayerEquip[currentWeaponIndex];
                SetUpPickUpWeapon(e, pickedLocalGun, currentWeaponIndex);
                SwitchToPickUpGun(oldGun, pickedLocalGun, info, currentWeaponIndex, destroyCancellationToken).Forget();
            }
            else
            {
                foreach (FirearmController g in PlayerEquip)
                {
                    if (g != null && g.WeaponID == e.ID)
                    {
                        g.OnPickUpAmmo(e.Bullets * e.Clips, 1, e.ID);
                        break;
                    }
                }
            }
        }
        void SetUpPickUpWeapon(FirearmPickUpData data, FirearmController gun, int slotID)
        {
            PlayerEquip[slotID] = gun;
            gun.Setup(true);
            if (gun.Info.Type == FirearmType.Grenade)
            {
                if (gun.bulletsLeft <= 0) gun.bulletsLeft = 1;
                else
                    gun.RemainingClips++;
            }
            else
            {
                gun.bulletsLeft = data.Bullets;
                gun.RemainingClips = data.Clips;
            }
            Services.Equipment?.ReplaceSlot(slotID, gun);
        }
        private async UniTask SwitchToPickUpGun(FirearmController currentGun, FirearmController nextGun, int[] info, int newSlotID, CancellationToken cancellationToken)
        {
            HeadAnimator?.Play("TakeGun", 0, 0);
            currentGun?.DisableWeapon();
            if (currentWeaponIndex != newSlotID) Services.Equipment?.SetEquippedSlot(newSlotID);
            await UniTask.Delay(TimeSpan.FromSeconds(Mathf.Max(0, PickUpTime)), cancellationToken: cancellationToken);
            AllGuns.ForEach(x => { if (x != null) { x.gameObject.SetActive(false); } });
            TakeWeapon(nextGun, true);
            if (currentGun != null)
            {
                Services.Pickups.ThrowGun(new FirearmDrop
                {
                    WeaponID = currentGun.WeaponID,
                    Origin = GetThrowPosition(),
                    Direction = GetThrowDirection(),
                    Clips = info[0],
                    Bullets = info[1],
                    AutoDestroy = false
                });
            }
            EventBus.Publish(new WeaponSwitchedEvent(nextGun.WeaponID));
            Services.Hud.PlayerUI.WeaponStatsUI.SetActive(true);
            CanSwitch = true;
        }
        public void ThrowCurrent(bool AutoDestroy, Vector3 throwPosition)
        {
            if (PlayerEquip[currentWeaponIndex] == null)
                return;
            int actualID = PlayerEquip[currentWeaponIndex].WeaponID;
            int clips = (Services.Rules.AmmoType == AmmunitionType.Bullets) ?
                (int)PlayerEquip[currentWeaponIndex].RemainingClips / PlayerEquip[currentWeaponIndex].bulletsPerClip : (int)PlayerEquip[currentWeaponIndex].RemainingClips;
            Services.Pickups.ThrowGun(new FirearmDrop
            {
                WeaponID = actualID,
                Origin = throwPosition,
                Direction = transform.forward,
                Clips = clips,
                Bullets = PlayerEquip[currentWeaponIndex].bulletsLeft,
                AutoDestroy = AutoDestroy
            });
        }
    }
}
