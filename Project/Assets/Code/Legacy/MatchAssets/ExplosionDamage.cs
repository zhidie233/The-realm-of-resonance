using UnityEngine;
using Cysharp.Threading.Tasks;
using System.Collections.Generic;
using Photon.Realtime;
using Resonance.Foundation;
using Resonance.Core;
using Resonance.Actors;
using Resonance.Multiplayer;
using Resonance.World;
namespace Resonance.Combat
{

    [UnityEngine.Scripting.APIUpdating.MovedFrom(true, sourceAssembly: "Resonance.Runtime")]
    public class ExplosionDamage : NetworkActorBehaviour
    {
        public ExplosionType explosionType = ExplosionType.Normal;
        [GameToggle] public bool CheckRootsOnly = false;
        public float explosionDamage = 50f;
        public float explosionRadius = 50f;
        public float DisappearIn = 3f;
        public LayerMask detectLayers;
        public ShakePreset shakerPreset;
        public string shakerKey = "explosion";

        private RaycastHit hitInfo;
        private ShotData cachedData;
        private GamePlayer creator;
        void Start()
        {
            if (cachedData == null)
            {
                if (explosionType == ExplosionType.Level)
                {
                    cachedData = new ShotData()
                    {
                        GameActor = GameController.Instance.LocalActor,
                        isNetwork = false,
                        Damage = explosionDamage,
                        Position = transform.position,

                    };
                    creator = RuntimeServices.LocalPlayer.GameActor;
                }
                else
                {
                    Debug.LogWarning("爆炸尚未初始化。");
                    return;
                }
            }

            if (!cachedData.isNetwork)
            {
                DoDamage();
                ApplyShake();
            }

            Init().Forget();
        }

        public void InitExplosion(ShotData bulletData, GamePlayer fromPlayer)
        {
            cachedData = bulletData;
            creator = fromPlayer;
            if (cachedData.Damage > 0) explosionDamage = cachedData.Damage;

            SetupAudio();
        }

        public void SetRadius(float radius)
        {
            explosionRadius = radius;
        }
        private void DoDamage()
        {
            if (explosionType == ExplosionType.Shake && !ProjectConfigRoot.Instance.AirSupplyCausesDamage)
                return;

            DoPlayersDamage();
            DoCollisionDamage();
        }
        void DoPlayersDamage()
        {
            List<Player> playersInRange = this.GetPlayersInRange();

            if (playersInRange == null || playersInRange.Count <= 0) return;

            foreach (Player player in playersInRange)
            {
                if (player == null)
                {
                    Debug.LogError("房间中没有找到玩家 " + player.NickName + "。");
                    continue;
                }

                GameObject p = FindPhotonPlayer(player);
                if (p == null) continue;

                var pt = p.transform;
                Vector3 pp = pt.position + Vector3.up;
                if (!ExplosionCanHitTarget(pt, new Vector3(0, 0.6f, 0), pp) && !ExplosionCanHitTarget(pt, new Vector3(0, 0.15f, 0), pp)) continue;

                var pdm = p.transform.GetComponentInParent<PlayerHealthManagerBase>();

                var odi = new DamageInfo();
                odi.Damage = CalculatePlayerDamage(p.transform, player);
                odi.Direction = transform.position;
                odi.From = creator.Name;
                odi.isHeadShot = false;
                odi.Cause = (!creator.isRealPlayer) ? DamageCause.Bot : DamageCause.Explosion;
                odi.WeaponID = cachedData.WeaponID;
                EventBus.Publish(new CombatDamageDealtEvent(creator.Team, player.GetPlayerTeam(), odi.Damage, isOneTeamMode));
                pdm?.DoDamage(odi);
            }
        }

        void DoCollisionDamage()
        {
            Collider[] colls = Physics.OverlapSphere(transform.position, explosionRadius, detectLayers, QueryTriggerInteraction.Ignore);
            List<string> Hit = new List<string>();

            foreach (Collider c in colls)
            {
                if (c.isLocalPlayerCollider() || c.CompareTag("Untagged")) continue;

                var damageable = c.transform.GetComponent<IGameDamageable>();
                if (damageable == null) continue;

                if (c.CompareTag(RuntimeServices.HITBOX_TAG) || c.CompareTag(RuntimeServices.AI_TAG))
                {
                    if (Hit.Contains(c.transform.root.name)) continue;
                    if (!ExplosionCanHitTarget(c.transform.root, new Vector3(0, 0.6f, 0)) && !ExplosionCanHitTarget(c.transform.root, new Vector3(0, 0.15f, 0))) continue;

                    Hit.Add(c.transform.root.name);
                }
                else
                {
                    if (!ExplosionCanHitTarget(c.transform, new Vector3(0, 0.1f, 0), CheckRootsOnly)) continue;
                }

                int damage = CalculatePlayerDamage(c.transform, null);
                DamageInfo damageData = new DamageInfo()
                {
                    Damage = (int)damage,
                    Direction = transform.position,
                    GameActor = creator,
                    ActorViewID = creator.ActorViewID,
                    WeaponID = cachedData.WeaponID,
                    From = creator.Name,
                };
                damageData.Cause = (!creator.isRealPlayer) ? DamageCause.Bot : DamageCause.Explosion;

                if(damageData.GameActor == null)
                {
                    return;
                }
                damageable.ReceiveDamage(damageData);
            }
        }
        void ApplyShake()
        {
            if (isMyInRange() == true)
            {
                EventBus.Publish(new CameraShakeEvent(shakerPreset, "shakerKey"));
            }
        }
        private int CalculatePlayerDamage(Transform trans, Player p)
        {
            if (p != null && !isOneTeamMode && p == NetworkWrapper.LocalPlayer && !ProjectConfigRoot.Instance.selfExplosionDamage)
            {
                return 0;
            }
            float distance = CommonUtil.Distance(transform.position, trans.position);
            return Mathf.Clamp((int)(explosionDamage * ((explosionRadius - distance) / explosionRadius)), 0, (int)explosionDamage);
        }
        private bool ExplosionCanHitTarget(Transform target, Vector3 offset, bool rootOnly = true)
        {
            return ExplosionCanHitTarget(target, offset, target.position, rootOnly);
        }
        private bool ExplosionCanHitTarget(Transform target, Vector3 offset, Vector3 targetPosition, bool rootOnly = true)
        {
            bool result = false;
            Vector3 rhs = transform.position + offset;
            Vector3 normalized = ((targetPosition + offset) - rhs).normalized;

            if (Physics.Raycast(rhs, normalized, out hitInfo, explosionRadius))
            {
                if (rootOnly)
                {
                    if (hitInfo.transform.root == target) { return true; }
                }
                else
                {
                    if (target.IsChildOf(hitInfo.transform)) return true;

                    if (hitInfo.transform == target) { return true; }
                }
            }
            return result;
        }
        private List<Player> GetPlayersInRange()
        {
            List<Player> list = new List<Player>();
            foreach (Player p in NetworkWrapper.PlayerList)
            {
                GameObject player = FindPhotonPlayer(p);
                if (player == null)
                    return null;

                float distance = CommonUtil.Distance(transform.position, player.transform.position);
                if (p != NetworkWrapper.LocalPlayer)
                {
                    if (distance <= explosionRadius)
                    {
                        list.Add(p);
                    }
                }
                else
                {
                    if (ProjectConfigRoot.Instance.selfExplosionDamage && distance <= explosionRadius)
                    {
                        list.Add(p);
                    }
                }
            }
            return list;
        }
        private bool isMyInRange()
        {
            GameObject p = GameController.Instance.LocalPlayer;

            if (p == null)
            {
                return false;
            }
            if ((CommonUtil.Distance(this.transform.position, p.transform.position) <= this.explosionRadius))
            {
                return true;
            }
            return false;
        }

        private void SetupAudio()
        {
            var Source = GetComponent<AudioSource>();
            if (Source == null) return;

            Source.spatialBlend = 1;
            Source.maxDistance = AudioManager.Instance.maxExplosionDistance;
            Source.rolloffMode = AudioManager.Instance.audioRolloffMode;
            Source.minDistance = AudioManager.Instance.maxExplosionDistance * 0.09f;
            Source.spatialize = true;
        }

        async UniTask Init()
        {
            await UniTask.Delay(Mathf.Max(0, Mathf.RoundToInt((DisappearIn / 2) * 1000)), cancellationToken: destroyCancellationToken);
            Destroy(gameObject);
        }

        [System.Serializable]
        public enum ExplosionType
        {
            Normal,
            Shake,
            Level
        }
    }
}
