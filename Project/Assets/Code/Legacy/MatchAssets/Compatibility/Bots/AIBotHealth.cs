using Photon.Pun;
using UnityEngine;
using Resonance.Foundation;
using Resonance.Core;
using Resonance.Actors;
using Resonance.Match;
using Resonance.Multiplayer;
using Resonance.World;
using Resonance.UI;
namespace Resonance.Bots
{
    public class AIBotHealth : PlayerHealthManagerBase
    {

        [Range(10, 500)] public int Health = 100;

        private AIBotCore m_AIShooter;
        private int LastActorEnemy = -1;
        private RepeatHitDamage repeatHitDamage;
        private AIBotReferences references;
        private AIBotCore shooterAgent;

        protected virtual void Awake()
        {
            references = GetComponent<AIBotReferences>();
            m_AIShooter = references.aiShooter;
            shooterAgent = GetComponent<AIBotCore>();
        }

        public override void DoDamage(DamageInfo damageData)
        {
            string weaponName = ProjectConfigRoot.Instance.GetWeapon(damageData.WeaponID).Name;
            if (damageData.WeaponID < 0)
            {
                var iconData = KillReportEntry.Instance.GetCustomIconByIndex(Mathf.Abs(damageData.WeaponID + 1));
                if (iconData != null)
                {
                    weaponName = $"cmd:{iconData.Name}";
                }
            }

            DoDamage(damageData.Damage, weaponName, damageData.Direction, damageData.ActorViewID, !damageData.GameActor.isRealPlayer, damageData.isHeadShot);
        }

        public override void DoFallDamage(int damage)
        {
        }

        public void DoDamage(int damage, string weaponName, Vector3 direction, int viewID, bool fromBot, bool ishead)
        {
            if (m_AIShooter.isDead)
                return;

            photonView.RPC(nameof(RpcDoDamage), RpcTarget.All, damage, weaponName, direction, viewID, fromBot, ishead);
        }

        [PunRPC]
        void RpcDoDamage(int damage, string weaponName, Vector3 direction, int viewID, bool fromBot, bool ishead)
        {
            if (m_AIShooter.isDead)
                return;

            Health -= damage;
            if (LastActorEnemy != viewID)
            {
                if (shooterAgent != null)
                    shooterAgent.FocusOnSingleTarget = false;
            }
            LastActorEnemy = viewID;

            if (NetworkWrapper.IsMasterClient)
            {
                shooterAgent?.OnGetHit(direction);
            }
            if (viewID == GameController.LocalPlayerViewID)
            {
                ReticlePainter.Instance.OnHit();
                AudioManager.Instance.PlayClip("body-hit");
                EventBus.Publish(new LocalHitEnemyEvent(new GameHitData()
        {
                    HitTransform = transform,
                    HitPosition = transform.position,
                    Damage = damage,
                    HitName = gameObject.name
                }));
            }

            if (Health > 0)
            {
                Transform t = GameController.Instance.FindActor(viewID);
                if (t != null && !t.name.Contains("(die)"))
                {
                    if (m_AIShooter.Target == null)
                    {
                        if (shooterAgent != null)
                            shooterAgent.FocusOnSingleTarget = true;
                        m_AIShooter.Target = t;
                    }
                    else
                    {
                        if (t != m_AIShooter.Target)
                        {
                            float cd = CommonUtil.Distance(transform.position, m_AIShooter.Target.position);
                            float od = CommonUtil.Distance(transform.position, t.position);
                            if (od < cd && (cd - od) > 7)
                            {
                                if (shooterAgent != null)
                                    shooterAgent.FocusOnSingleTarget = true;
                                m_AIShooter.Target = t;
                            }
                        }
                    }
                }
                references.aiAnimation.OnGetHit();
            }
            else
            {
                Die(viewID, fromBot, ishead, weaponName, direction);
            }
        }

        void Die(int viewID, bool fromBot, bool ishead, string weaponName, Vector3 direction)
        {
            m_AIShooter.isDead = true;
            m_AIShooter.OnDeath();
            gameObject.name += " (die)";
            m_AIShooter.AimTarget.name += " (die)";
            references.shooterWeapon.OnDeath();
            m_AIShooter.enabled = false;
            references.onDie?.Invoke();

            if (NetworkWrapper.IsMasterClient && references.Agent.enabled) references.Agent.isStopped = true;
            GetComponent<PlayerTagDrawer>().SetActive(false);
            GamePlayer player = GameController.Instance.GetGamePlayer(m_AIShooter.AIName);
            if (player != null)
                player.isAlive = false;

            AIBotCore killerBot = null;
            if (viewID == GameController.LocalPlayerViewID && !fromBot)
            {
                Team team = NetworkWrapper.LocalPlayer.GetPlayerTeam();
                int weaponID = ProjectConfigRoot.Instance.GetWeaponID(weaponName);
                if (weaponName.Contains("cmd:") || weaponID == -1)
                {
                    weaponName = weaponName.Replace("cmd:", "");
                    weaponID = -(KillReportEntry.Instance.GetCustomIconIndex(weaponName) + 1);
                }

                var feed = new KillReportEntry.FeedData()
                {
                    LeftText = LocalName,
                    RightText = m_AIShooter.AIName,
                    Team = team
                };
                feed.AddData("weaponId", weaponID);
                feed.AddData("headshot", ishead);

                KillReportEntry.Instance.SendKillMessageEvent(feed);

                var killConsideration = ProjectConfigRoot.Instance.botKillCredit;
                if (killConsideration != BotKillPolicy.DoNotCountAtAll)
                {
                    if (isOneTeamMode)
                    {
                        NetworkWrapper.LocalPlayer.PostKill(1);
                        RoomSettings.IncreaseMatchPersistData("bot-kills", 1);
                    }
                    else if (shooterAgent.AITeam != Team.All && shooterAgent.AITeam != RuntimeServices.LocalPlayer.Team)
                    {
                        NetworkWrapper.LocalPlayer.PostKill(1);
                        RoomSettings.IncreaseMatchPersistData("bot-kills", 1);
                    }
                }
                if (killConsideration == BotKillPolicy.SameAsRealPlayers)
                {
                    int score;
                    if (ishead)
                    {
                        GameController.Instance.Headshots++;
                        score = ProjectConfigRoot.Instance.matchScore.KillReward + ProjectConfigRoot.Instance.matchScore.HeadshotExtraReward;
                    }
                    else
                    {
                        score = ProjectConfigRoot.Instance.matchScore.KillReward;
                    }

                    if (isOneTeamMode) NetworkWrapper.LocalPlayer.PostScore(score);
                    else if (shooterAgent.AITeam != Team.All && shooterAgent.AITeam != RuntimeServices.LocalPlayer.Team)
                    {
                        NetworkWrapper.LocalPlayer.PostScore(score);
                    }
                }
                var localKillInfo = new KillRecord();
                localKillInfo.Killer = NetworkWrapper.LocalPlayer.NickName;
                localKillInfo.Killed = string.IsNullOrEmpty(m_AIShooter.AIName) ? gameObject.name.Replace("(die)", "") : m_AIShooter.AIName;
                localKillInfo.byHeadShot = ishead;
                localKillInfo.KillMethod = weaponName;
                EventBus.Publish(new LocalKillEvent(localKillInfo));
                GameController.Instance.SetPoint(1, GameMode.TeamMatch, team);

            }
            else if (fromBot)
            {

                if (NetworkWrapper.IsMasterClient)
                {
                    PhotonView p = PhotonView.Find(viewID);
                    AIBotCore bot = null;
                    string killer = "Unknown";
                    if (p != null)
                    {
                        bot = p.GetComponent<AIBotCore>();
                        killer = bot.AIName;
                        if (string.IsNullOrEmpty(killer)) { killer = p.gameObject.name.Replace(" (die)", ""); }
                        AIManager.Instance.SetBotKill(killer);
                    }
                    int weaponID = ProjectConfigRoot.Instance.GetWeaponID(weaponName);
                    var feed = new KillReportEntry.FeedData()
                    {
                        LeftText = killer,
                        RightText = m_AIShooter.AIName,
                        Team = bot.AITeam
                    };
                    feed.AddData("weaponId", weaponID);
                    feed.AddData("headshot", ishead);
                    KillReportEntry.Instance.SendKillMessageEvent(feed);
                    if (bot != null)
                    {
                        killerBot = bot;
                    }
                    else
                    {
                    }
                }
            }
            if (ProjectConfigRoot.Instance.deathIconsEnabled && !isOneTeamMode)
            {
                if (m_AIShooter.AITeam == NetworkWrapper.LocalPlayer.GetPlayerTeam())
                {
                    GameObject di = ObjectRecycler.Instance.Instantiate("deathicon", transform.position, transform.rotation);
                }
            }
            var mplayer = LegacyGamePlayer.FromPunView(photonView, false, false);
            EventBus.Publish(new RemotePlayerDiedEvent(mplayer));
            AIManager.Instance.SetBotDeath(m_AIShooter.AIName);
            if (NetworkWrapper.IsMasterClient)
            {
                AIManager.Instance.OnBotDeath(m_AIShooter, killerBot);
                bool isExplosion = weaponName.Contains("Grenade");
                this.photonView.RPC(nameof(AIBotAgent.RpcKillBot), RpcTarget.All, direction, isExplosion);
            }
        }
        public override void DestroyEntity()
        {
            this.photonView.RPC(nameof(AIBotAgent.RpcDespawnBot), RpcTarget.AllBuffered);
        }
        public override void DoRepeatHitDamage(RepeatHitDamage info)
        {
            repeatHitDamage = info;
            InvokeRepeating(nameof(MakeRepeatHitDamage), 0, info.Rate);
        }
        void MakeRepeatHitDamage()
        {
            if (repeatHitDamage == null)
            {
                CancelRepeatHit();
                return;
            }
            var damageinfo = repeatHitDamage.DamageInfo;
            if (damageinfo == null)
            {
                damageinfo = new DamageInfo();
                damageinfo.Direction = Vector3.zero;
                damageinfo.Cause = DamageCause.Map;
            }
            damageinfo.Damage = repeatHitDamage.Damage;
            DoDamage(damageinfo.Damage, "[Burn]", damageinfo.Direction, GameController.LocalPlayerViewID, false, false);
        }
        public override void CancelRepeatHit()
        {
            CancelInvoke(nameof(MakeRepeatHitDamage));
        }
        public override void SetHealth(int healthToAdd, bool overrideHealth)
        {
            if (overrideHealth) Health = healthToAdd;
            else Health += healthToAdd;
        }
        public override bool Suicide()
        {
            return false;
        }
        public override int GetHealth() => Health;
        public override int GetMaxHealth() => 100;
        public override bool IsDead()
        {
            return m_AIShooter.isDead;
        }
        [PunRPC]
        void RpcSyncHealth(int _health)
        {
            Health = _health;
        }
    }
}
