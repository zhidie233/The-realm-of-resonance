using Photon.Pun;
using Photon.Realtime;
using Cysharp.Threading.Tasks;
using UnityEngine;
using Random = UnityEngine.Random;
using Resonance.Foundation;
using Resonance.Domain.Actors;
using Resonance.Domain.Combat;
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
        private int shieldAbsorbed;

        public override void DoDamage(DamageInfo damageData)
        {
            GetDamage(damageData);
        }
        public void GetDamage(DamageInfo e)
        {
            if (isProtectionEnable || Services.Game.GameMatchState == MatchState.Waiting)
            {
                if (!isMine)
                {
                    playerReferences.playerAnimations.OnGetHit();
                }
                return;
            }

            photonView.RPC(nameof(SyncDamage), RpcTarget.AllBuffered, e.Damage, e.From, e.Cause, e.Direction, e.isHeadShot, e.WeaponID, NetworkWrapper.LocalPlayer);
        }
        public override void DoFallDamage(int damage)
        {
            if (!Services.Rules.fallDamageEnabled || isProtectionEnable || Services.Game.GameMatchState == MatchState.Waiting)
                return;

            Vector3 downpos = transform.position - transform.TransformVector(new Vector3(0, 5, 1));
            photonView.RPC(nameof(SyncDamage), RpcTarget.AllBuffered, damage, NetworkWrapper.NickName, DamageCause.FallDamage, downpos, false, 103, NetworkWrapper.LocalPlayer);
        }
        [PunRPC]
        void SyncDamage(int damage, string killer, DamageCause cause, Vector3 hitDirection, bool isHeadshot, int weaponID, Player m_sender)
        {
            if (isDead || isProtectionEnable)
                return;

            var attributes = Attributes;
            attributes.Advance(Time.timeAsDouble);
            var shield = Mathf.Max(0, Mathf.RoundToInt(attributes.Get(GameplayAttribute.Shield)) - shieldAbsorbed);
            var impact = DamageResolution.Apply(damage, currentHealth,
                attributes.Evaluate(GameplayAttribute.DamageReceived, 1), shield);
            shieldAbsorbed += impact.ShieldDamage;
            int healthDamage = impact.HealthDamage;
            if (healthDamage == 0) return;

            if (DamageEnabled)
            {
                if (currentHealth >= 0)
                {
                    if (isMine)
                    {
                        damageAlphaValue = Mathf.Max(1f - (((float)currentHealth - (float)healthDamage) / (float)maxHealth), 0.25f);
                        uiFadeDelay = StartRegenerateIn;
                        EventBus.Publish(new CameraShakeEvent(damageShakerPreset, "damage"));
                        if (showIndicator) Services.HitIndicator?.SetHit(hitDirection);
                        TimeToRegenerate = StartRegenerateIn;
                        EventBus.Publish(new LocalDamageReceivedEvent(healthDamage));
                    }
                    else
                    {
                        if (m_sender != null && m_sender.NickName == LocalName && cause != DamageCause.Bot)
                        {
                            Services.Reticle.OnHit();
                            Services.Audio.PlayClip("body-hit");
                            EventBus.Publish(new LocalHitEnemyEvent(new GameHitData()
        {
                                HitTransform = transform,
                                HitPosition = transform.position,
                                Damage = healthDamage,
                                HitName = gameObject.name
                            }));
                        }
                    }
                }

                if (cause != DamageCause.FallDamage && cause != DamageCause.Fire)
                {
                    if (HitsSound.Length > 0)
                    {
                        AudioSource.PlayClipAtPoint(HitsSound[Random.Range(0, HitsSound.Length)], transform.position, 1.0f);
                    }
                }
                else
                {
                    AudioSource.PlayClipAtPoint(InjuredSounds[Random.Range(0, InjuredSounds.Length)], transform.position, 1.0f);
                }

                lastDamageGiverActor = killer;
            }

            if (currentHealth > 0)
            {
                currentHealth -= healthDamage;
                if (!isMine)
                {
                    playerReferences.playerAnimations.OnGetHit();
                }
                else
                {
                    UpdateUI();
                }
            }

            if (currentHealth < 1)
            {
                currentHealth = 0;

                if (isMine)
                {
                    RuntimeServices.LocalPlayer.IsAlive = false;
                    EventBus.Publish(new LocalPlayerDiedEvent());
                }

                Die(lastDamageGiverActor, isHeadshot, cause, weaponID, hitDirection, m_sender);
            }
        }
    	void Die(string killer, bool isHeadshot, DamageCause cause, int weaponID, Vector3 hitPos, Player sender)
        {
            isDead = true;
            transform.parent = null;
            m_CharacterController.enabled = false;
            Services.Game.GetGamePlayer(gameObject.name).isAlive = false;
            FirearmData gunInfo = Services.Rules.GetWeapon(weaponID);
            bool isExplosion = gunInfo.Type == FirearmType.Grenade || gunInfo.Type == FirearmType.Launcher;
            playerReferences.onDie?.Invoke();

            if (!isMine)
            {
                playerReferences.playerRagdoll.Ragdolled(new PlayerRagdoll.RagdollInfo()
                {
                    ForcePosition = hitPos,
                    IsFromExplosion = isExplosion,
                    AutoDestroy = true
                });
            }
            else
            {
                Transform ngr = (Services.Rules.DiscardWeaponOnDeath) ? null : PlayerSync.NetGunsRoot;
                playerReferences.playerRagdoll.SetLocalRagdoll(new PlayerRagdoll.RagdollInfo()
                {
                    ForcePosition = hitPos,
                    Velocity = m_CharacterController.velocity,
                    IsFromExplosion = isExplosion,
                    AutoDestroy = true,
                    RightHandChild = ngr
                });

            }
            for (int i = 0; i < transform.childCount; i++)
            {
                transform.GetChild(i).gameObject.SetActive(false);
            }
            string weapon = cause.ToString();
            if (cause == DamageCause.Player || cause == DamageCause.Bot || cause == DamageCause.Explosion)
            {
                weapon = gunInfo.Name;
            }
            if (!isMine)
            {
                if (lastDamageGiverActor == LocalName)
                {
                    AddKill(isHeadshot, weapon, weaponID);
                }
                if (Services.Rules.deathIconsEnabled && !isOneTeamMode)
                {
                    if (photonView.Owner.GetPlayerTeam() == NetworkWrapper.LocalPlayer.GetPlayerTeam())
                    {
                        Services.Pool.Instantiate("deathicon", transform.position, transform.rotation);
                    }
                }
                var mplayer = LegacyGamePlayer.FromPunView(photonView, true, false);
                EventBus.Publish(new RemotePlayerDiedEvent(mplayer));

            }
            else
            {
                if (GetGameMode.GetGameModeInfo().onDeath == GameModeSettings.OnDeath.SpawnAfterDelay)
                {
                    Services.Game.RespawnLocalPlayerAfter();
                }
                if (cause == DamageCause.Bot)
                {
                    if (Services.Rules.botKillCredit == BotKillPolicy.SameAsRealPlayers)
                        NetworkWrapper.LocalPlayer.PostDeaths(1);
                }
                else
                {
                    NetworkWrapper.LocalPlayer.PostDeaths(1);
                }
                playerReferences.playerRagdoll.gameObject.name = "YOU";
                Services.KillCamera.SetTarget(new DeathCam.DeathCamInfo()
                {
                    RealPlayer = sender,
                    TargetName = killer,
                    WeaponID = weaponID,
                    Target = transform,
                    FallbackTarget = playerReferences.playerRagdoll.transform
                }).SetActive(true);
                if (killer == LocalName)
                {
                    if (cause == DamageCause.FallDamage)
                    {
                        Services.KillReport.SendTeamHighlightMessage(LocalName, GameTexts.DeathByFall, NetworkWrapper.LocalPlayer.GetPlayerTeam());
                    }
                    else
                    {
                        Services.KillReport.SendTeamHighlightMessage(LocalName, GameTexts.CommittedSuicide, NetworkWrapper.LocalPlayer.GetPlayerTeam());
                    }
                }
                if (Services.Rules.DiscardWeaponOnDeath)
                {
                    GunManager.ThrowCurrent(true, PlayerSync.NetGunsRoot.position + transform.forward);
                }
                if (cause == DamageCause.Bot)
                {
                    var feed = new KillReportEntry.FeedData()
                    {
                        LeftText = killer,
                        RightText = gameObject.name,
                        Team = NetworkWrapper.LocalPlayer.GetPlayerTeam()
                    };
                    feed.AddData("weaponId", weaponID);
                    feed.AddData("headshot", isHeadshot);
                    Services.KillReport.SendKillMessageEvent(feed);
                    Services.Bots.SetBotKill(killer);
                }
                DestroyAfterDeath().Forget();
            }
        }
        public void AddKill(bool isHeadshot, string m_weapon, int weaponID)
        {
            var feed = new KillReportEntry.FeedData()
            {
                LeftText = LocalName,
                RightText = gameObject.name,
                Team = NetworkWrapper.LocalPlayer.GetPlayerTeam()
            };
            feed.AddData("weaponId", weaponID);
            feed.AddData("headshot", isHeadshot);
            Services.KillReport.SendKillMessageEvent(feed);
            NetworkWrapper.LocalPlayer.PostKill(1);
            int score = (isHeadshot) ? Services.Rules.matchScore.KillReward + Services.Rules.matchScore.HeadshotExtraReward : Services.Rules.matchScore.KillReward;
            var localKillInfo = new KillRecord();
            localKillInfo.Killer = lastDamageGiverActor;
            localKillInfo.Killed = gameObject.name;
            localKillInfo.byHeadShot = isHeadshot;
            localKillInfo.KillMethod = m_weapon;
            EventBus.Publish(new LocalKillEvent(localKillInfo));
            var eliminatedTeam = photonView.Owner.GetPlayerTeam();
            if (isOneTeamMode)
            {
                NetworkWrapper.LocalPlayer.PostScore(score);
            }
            else if (eliminatedTeam != Team.All && eliminatedTeam != NetworkWrapper.LocalPlayer.GetPlayerTeam())
            {
                NetworkWrapper.LocalPlayer.PostScore(score);
            }
            Services.Game.OnLocalPlayerKill();
        }
    }
}
