using Photon.Pun;
using Photon.Realtime;
using System;
using Cysharp.Threading.Tasks;
using UnityEngine;
using Resonance.Foundation;
using Resonance.Domain.Actors;
using Resonance.Core;
using Resonance.Combat;
using Resonance.Bots;
using Resonance.Match;
using Resonance.Multiplayer;
using Resonance.World;
using Resonance.UI;
namespace Resonance.Actors
{
    public partial class PlayerHealthManager
    {
        public override void DoRepeatHitDamage(RepeatHitDamage info)
        {
            if (info == null || info.Rate <= 0) return;
            CancelRepeatHit();
            repeatHitDamage = info;
            Attributes.Apply(new GameplayEffect(GameplayTag.Burning, double.PositiveInfinity, info.Rate,
                GameplayTagGroup.None,
                new AttributeModifier(GameplayAttribute.PeriodicDamageTicks, ModifierOperation.Add, 1)),
                Time.timeAsDouble);
            Attributes.SetBase(GameplayAttribute.PeriodicDamageTicks, 1);
        }

        private void ApplyPeriodicDamage()
        {
            if (repeatHitDamage == null) return;
            Attributes.Advance(Time.timeAsDouble);
            var ticks = (int)Attributes.Get(GameplayAttribute.PeriodicDamageTicks);
            Attributes.SetBase(GameplayAttribute.PeriodicDamageTicks, 0);
            for (int i = 0; i < ticks && repeatHitDamage != null && !isDead; i++)
                MakeRepeatHitDamage();
        }

        private void MakeRepeatHitDamage()
        {
            var damageinfo = repeatHitDamage.DamageInfo;
            if (damageinfo == null)
            {
                damageinfo = new DamageInfo();
                damageinfo.Direction = Vector3.zero;
                damageinfo.Cause = DamageCause.Map;
            }
            damageinfo.Damage = repeatHitDamage.Damage;
            GetDamage(damageinfo);
        }
        public override void CancelRepeatHit()
        {
            repeatHitDamage = null;
            Attributes.Remove(GameplayTag.Burning);
            Attributes.SetBase(GameplayAttribute.PeriodicDamageTicks, 0);
        }
        void UpdateUI()
        {
            if (!isMine) return;
            int displayHealth = Mathf.Max(currentHealth, 0);
            float fill = displayHealth * 0.01f;
            RuntimeHud.Current?.SetHealth(new HealthHudValue(displayHealth, fill, HealthColorGradient.Evaluate(fill)));
        }
        void DamageUI()
        {
            if (damageAlphaValue <= 0)
            {
                DamageAlpha.alpha = 0;
                return;
            }
            DamageAlpha.alpha = Mathf.Lerp(DamageAlpha.alpha, damageAlphaValue, Time.deltaTime * 6);
            if (uiFadeDelay <= 0)
            {
                damageAlphaValue -= Time.deltaTime;
            }
            else
            {
                uiFadeDelay -= Time.deltaTime;
            }
        }
        void RegenerateHealth()
        {
            if (!m_autoHealthRecovery || currentHealth < 1) return;
            if (currentHealth >= RegenerateUpTo) return;
            int projectedHealth = currentHealth;
            if (TimeToRegenerate <= 0)
            {
                projectedHealth = currentHealth;
                projectedHealth += 1;
                uiFadeDelay = 0;
            }
            else
            {
                TimeToRegenerate -= Time.deltaTime * 1.15f;
            }
            if (Time.time - nextHealthSend >= (1 / RegenerationSpeed))
            {
                nextHealthSend = Time.time;
                photonView.RPC(nameof(PickUpHealth), RpcTarget.All, projectedHealth);
            }
            UpdateUI();
        }
        public override bool Suicide()
        {
            if (!isMine || !RuntimeServices.LocalPlayer.IsAlive) return false;
            if (isProtectionEnable) return false;
            DamageInfo e = new DamageInfo();
            e.Damage = 500;
            e.From = base.LocalName;
            e.Direction = transform.position;
            e.isHeadShot = false;
            GetDamage(e);
            return true;
        }
        void OnProtectCount()
        {
            protectTime--;
            if (isMine)
            {
                Services.Hud.OnSpawnCount(protectTime);
            }
            if (protectTime <= 0)
            {
                CancelInvoke(nameof(OnProtectCount));
            }
        }
        private async UniTask DestroyAfterDeath()
        {
            await UniTask.Delay(TimeSpan.FromSeconds(0.3), cancellationToken: destroyCancellationToken);
            DestroyEntity();
        }
        public override void DestroyEntity()
        {
            PhotonNetwork.Destroy(this.gameObject);
        }
        void OnPickUp(int amount)
        {
            SetHealth(amount);
        }
        public override void SetHealth(int amount, bool replace = false)
        {
            if (currentHealth < 1 || isDead) return;
            if (photonView.IsMine)
            {
                int newHealth = currentHealth + amount;
                if (replace) newHealth = amount;
                currentHealth = newHealth;
                if (currentHealth > maxHealth)
                {
                    currentHealth = maxHealth;
                    damageAlphaValue = 1;
                }
                uiFadeDelay = 0;
                UpdateUI();
                photonView.RPC(nameof(PickUpHealth), RpcTarget.OthersBuffered, newHealth);
            }
        }
        [PunRPC]
        void RpcSyncHealth(int newHealth, PhotonMessageInfo info)
        {
            if (info.photonView.ViewID == photonView.ViewID)
            {
                currentHealth = (int)newHealth;
            }
        }
        [PunRPC]
        void PickUpHealth(int t_amount)
        {
            if (currentHealth < 1 || isDead) return;
            currentHealth = (int)t_amount;
            if (currentHealth > maxHealth)
            {
                currentHealth = maxHealth;
            }
        }
        private bool isProtectionEnable
        {
            get
            {
                Attributes.Advance(Time.timeAsDouble);
                return Attributes.HasTag(GameplayTag.SpawnProtection);
            }
        }
        public override int GetHealth() => currentHealth;
        public override int GetMaxHealth() => maxHealth;
        public override bool IsDead()
        {
            return isDead;
        }
        public void OnPhotonPlayerConnected(Player newPlayer)
        {
            if (photonView.IsMine)
            {
                photonView.RPC(nameof(RpcSyncHealth), newPlayer, (int)currentHealth);
            }
        }
        void OnRoundEnd()
        {
            DamageEnabled = false;
        }

    }
}
