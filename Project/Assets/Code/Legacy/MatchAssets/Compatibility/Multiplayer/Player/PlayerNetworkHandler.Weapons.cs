using UnityEngine;
using System.Collections.Generic;
using Photon.Pun;
using Photon.Realtime;
using Hashtable = ExitGames.Client.Photon.Hashtable;
using System.Linq;
using Resonance.Foundation;
using Resonance.Core;
using Resonance.Combat;
using Resonance.Actors;
using Resonance.World;
using Resonance.UI;
namespace Resonance.Multiplayer
{
    public partial class PlayerNetworkHandler
    {
        public void SetNetworkWeapon(FirearmType weaponType, NetworkFirearm networkGun)
        {
            PlayerReferences.playerAnimations?.SetNetworkGun(weaponType, networkGun);
        }
        public void ReplicateFire(FirearmType weaponType, Vector3 hitPosition, Vector3 inaccuracy)
        {
            photonView.RPC(nameof(FireSync), RpcTarget.Others, weaponType, hitPosition, inaccuracy);
        }
        public void IsFireGrenade(float t_spread, Vector3 pos, Quaternion rot, Vector3 direction)
        {
            photonView.RPC(nameof(FireGrenadeRpc), RpcTarget.Others, new object[] { t_spread, pos, rot, direction });
        }

        [PunRPC]
        void FireSync(FirearmType weaponType, Vector3 hitPosition, Vector3 inaccuracity)
        {
            if (CurrentGun == null) return;
            var behavior = WeaponDefinition.LegacyBehavior(weaponType);
            if (behavior.Ballistics is WeaponBallistics.Throwable or WeaponBallistics.Custom)
            {
                Debug.LogWarning("未指定需要同步子弹的武器类型。");
                return;
            }

            if (behavior.Ballistics == WeaponBallistics.Melee)
                CurrentGun.KnifeFire();
            else
                CurrentGun.Fire(hitPosition, inaccuracity);

            if (behavior.Ballistics == WeaponBallistics.Melee ||
                behavior.Ballistics == WeaponBallistics.StandardRound && behavior.Trigger != WeaponTrigger.Burst)
                PlayerReferences.playerAnimations.PlayFireAnimation(weaponType);
        }
        public void SyncCustomProjectile(Vector3 position, Quaternion rotation) => photonView.RPC(nameof(RpcFireLauncher), RpcTarget.Others, position, rotation);

        [PunRPC]
        void RpcFireLauncher(Vector3 position, Quaternion rotation)
        {
            CurrentGun?.FireCustomLogic(position, rotation);
            if (CurrentGun != null)
                PlayerReferences.playerAnimations.PlayFireAnimation(CurrentGun.Info.Type);
        }

        [PunRPC]
        void FireGrenadeRpc(float m_spread, Vector3 pos, Quaternion rot, Vector3 direction)
        {
            CurrentGun.GrenadeFire(m_spread, pos, rot, direction);
        }
        public void SetActiveGrenade(bool active)
        {
            photonView.RPC(nameof(SyncOffAmmoGrenade), RpcTarget.Others, active);
        }

        [PunRPC]
        void SyncOffAmmoGrenade(bool active)
        {
            if (CurrentGun == null)
            {
                Debug.LogError("第三人称玩家未启用投掷物。");
                return;
            }
            CurrentGun.DeactivateGrenade(active, InvincibleMat);
        }
        public void SetWeaponBlocked(int blockState)
        {
            isWeaponBlocked = blockState == 1;
            if (!PhotonNetwork.OfflineMode)
                photonView.RPC(nameof(RPCSetWBlocked), RpcTarget.Others, blockState);
            else
                RPCSetWBlocked(blockState);
        }
        [PunRPC]
        public void RPCSetWBlocked(int blockState)
        {
            isWeaponBlocked = blockState == 1;
            if (isWeaponBlocked)
            {
                for (int i = 0; i < NetworkGuns.Count; i++)
                {
                    NetworkGuns[i].gameObject.SetActive(false);
                }
            }
            else
            {
                CurrentTPVGun(false, true);
            }
            PlayerReferences.playerAnimations.BlockWeapons(blockState);
            currentWeaponID = -1;
        }
        [PunRPC]
        void SyncCustomizer(int weaponID, string line, PhotonMessageInfo info)
        {
            if (photonView.ViewID != info.photonView.ViewID) return;
        }
    }
}
