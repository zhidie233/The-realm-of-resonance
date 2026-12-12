using System.Threading;
using Cysharp.Threading.Tasks;
using System.Collections.Generic;
using UnityEngine;
using Photon.Pun;
using Photon.Realtime;
using Resonance.Foundation;
using Resonance.Core;
using Resonance.Combat;
using Resonance.Multiplayer;
using Resonance.World;
namespace Resonance.Bots
{
    public partial class AIBotAttack
    {
        private async UniTask ThrowGrenade(bool network, Vector3 velocity, Vector3 forward, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Anim.SetInteger("UpperState", 2);
            Anim.Play("FireGrenade", 1, 0);
            attackTime = Time.time + Weapon.Info.FireRate;
            await UniTask.Delay(200, cancellationToken: cancellationToken);
            GameObject bullet = Instantiate(Grenade, GrenadeFirePoint.position, transform.root.rotation) as GameObject;

            m_BulletData.Damage = 100;
            m_BulletData.isNetwork = network;
            m_BulletData.Position = transform.position;
            m_BulletData.WeaponID = 3;
            m_BulletData.SetInaccuracy(2, 3);
            m_BulletData.Speed = GrenadeSpeed;
            m_BulletData.Range = 5;
            m_BulletData.WeaponName = "Grenade";
            m_BulletData.ActorViewID = photonView.ViewID;
            m_BulletData.GameActor = LegacyGamePlayer.FromPunView(photonView, false, true);
            bullet.GetComponent<ProjectileBase>().InitProjectile(m_BulletData);

            if (!network)
            {
                Rigidbody r = bullet.GetComponent<Rigidbody>();
                velocity = GetVelocity(AI.TargetPosition);
                r.velocity = velocity;
                r.AddRelativeTorque(Vector3.right * -5500.0f);
                forward = AI.TargetPosition - r.transform.position;
                r.transform.forward = forward;
                Grenades--;
                photonView.RPC(nameof(FireGrenadeRPC), RpcTarget.Others, velocity, forward);
            }
            else
            {
                Rigidbody r = bullet.GetComponent<Rigidbody>();
                r.velocity = velocity;
                r.AddRelativeTorque(Vector3.right * -5500.0f);
                r.transform.forward = forward;
            }
        }

        private async UniTask Reload(CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            photonView.RPC(nameof(RpcReload), RpcTarget.Others);
            await UniTask.Delay(250, cancellationToken: cancellationToken);
            Anim.SetInteger("UpperState", 2);
            await PlayReloadSound(cancellationToken);
            Anim.SetInteger("UpperState", 0);
            bullets = Weapon.Bullets;
            canFire = true;
        }

        [PunRPC]
        void FireGrenadeRPC(Vector3 velocity, Vector3 forward)
        {
            ThrowGrenade(true, velocity, forward, combatTasks.Token).Forget();
        }

        [PunRPC]
        void RpcAIFire(Vector3 pos, Vector3 look)
        {
            if (Weapon == null) return;
            Anim.Play($"Fire{Weapon.Info.Type.ToString()}", 1, 0);      
            switch (Weapon.Info.Type)
            {
                case FirearmType.Shotgun:
                    int bulletCounter = 0;
                    do
                    {
                        FireSingleProjectile(pos, look, true);
                        bulletCounter++;
                    } while (bulletCounter < Weapon.bulletsPerShot);
                    break;
                default:
                    FireSingleProjectile(pos, look, true);
                    break;
            }
            PlayFireEffects();
        }

        [PunRPC]
        void SyncAIWeapon(int ID)
        {
            WeaponID = ID;
            Weapon = aiWeapons[ID];
            foreach (AIBotWeaponHandler item in aiWeapons)
            {
                item.gameObject.SetActive(false);
            }
            bullets = Weapon.Bullets;
            Weapon.gameObject.SetActive(true);
            Weapon.Initialize(this);
            Anim.SetInteger("GunType", (int)Weapon.Info.Type);
        }

        [PunRPC]
        private void RpcReload() => PlayRemoteReload(combatTasks.Token).Forget();

        private async UniTask PlayRemoteReload(CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Anim.SetInteger("UpperState", 2);
            await PlayReloadSound(cancellationToken);
            Anim.SetInteger("UpperState", 0);
        }

        private Vector3 GetVelocity(Vector3 target)
        {
            Vector3 velocity;
            Vector3 toTarget = target - transform.position;
            float speed = 15;
            float gSquared = Physics.gravity.sqrMagnitude;
            float b = speed * speed + Vector3.Dot(toTarget, Physics.gravity);
            float discriminant = b * b - gSquared * toTarget.sqrMagnitude;
            if (discriminant < 0)
            {
                velocity = toTarget;
                velocity.y = 0;
                velocity.Normalize();
                velocity.y = 0.7f;

                Debug.DrawRay(transform.position, velocity * 3.0f, Color.blue);

                velocity *= speed;
                return velocity;
            }

            float discRoot = Mathf.Sqrt(discriminant);
            float T_max = Mathf.Sqrt((b + discRoot) * 2f / gSquared);

            float T = 0;
            T = T_max;
            velocity = toTarget / T - Physics.gravity * T / 2f;

            return velocity;
        }

        private async UniTask PlayReloadSound(CancellationToken cancellationToken)
        {
            for (int i = 0; i < Weapon.reloadSounds.Length; i++)
            {
                FireSource.clip = Weapon.reloadSounds[i];
                FireSource.Play();
                await UniTask.Delay(500, cancellationToken: cancellationToken);
            }
        }
    }
}
