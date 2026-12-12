using UnityEngine;
using Resonance.Foundation;
using Resonance.Core;
using Resonance.Actors;
using Resonance.Bots;
namespace Resonance.Combat
{

    [UnityEngine.Scripting.APIUpdating.MovedFrom(true, sourceAssembly: "Resonance.Runtime")]
    public class ShotController : ProjectileBase
    {
        [GameToggle] public bool checkDamageables = false;
        public LayerMask HittableLayers;
        public TrailRenderer Trail = null;

        public int ActorViewID { get; set; }

        private Vector3 dir = Vector3.zero;
        private RaycastHit hit;
        private Transform _transform;
        private float distanceSinceLastCheck = 0;
        private float totalTraveledDistance = 0;
        private ShotData bulletData;
        private Vector3 velocity, newVelEuler = Vector3.zero;
        private Vector3 newPos = Vector3.zero;
        private Vector3 oldPos = Vector3.zero;
        private bool hasHit = false;
        private Vector3 direction, gravity;
        private float bulletRange, timeStep = 0;
        private bool realisticBallistics = false;
        private int fixedFrame = 0;
        private int detectionStep = 1;
        private LayerMask bulletMask;
        private int localLayer = -2;

        public override void InitProjectile(ShotData data)
        {
            ResetBullet();

            _transform = transform;
            bulletData = data;

            ActorViewID = data.ActorViewID;

            direction = _transform.TransformDirection(data.Inaccuracy);
            bulletRange = data.Range;
            newPos = _transform.position;
            oldPos = newPos;
            velocity = data.Speed * _transform.forward;
            velocity += direction;
            gravity = MathHelpers.Gravity * data.DropFactor;

            realisticBallistics = ProjectConfigRoot.Instance.simulatedBallistics;
            detectionStep = ProjectConfigRoot.Instance.hitTestFrameStep;

            bulletMask = HittableLayers;
            if (data.IsLocalPlayer)
            {
                if (localLayer == -2) localLayer = ProjectConfigRoot.TagsAndLayerSettings.GetLocalPlayerLayerIndex();
                bulletMask = HittableLayers & ~(1 << localLayer);
            }

            if (Trail != null) { if (!ProjectConfigRoot.Instance.tracerRoundsVisual) { Destroy(Trail); } }
            Invoke(nameof(Disable), 5);

        }

        void ResetBullet()
        {
            bulletData = null;
            hasHit = false;
            ActorViewID = 0;
            totalTraveledDistance = 0;
            fixedFrame = 0;
        }

        protected virtual void FixedUpdate()
        {
            if (hasHit)
                return;
            Travel();
        }
        void Travel()
        {
            timeStep = Time.fixedDeltaTime;
            if (!realisticBallistics)
            {
                newPos += velocity * timeStep;
            }
            else
            {
                newVelEuler = velocity + timeStep * gravity;
                Vector3 newVel = velocity + timeStep * 0.5f * (gravity + gravity);
                newPos = newPos + timeStep * 0.5f * (velocity + newVelEuler);
                velocity = newVel;
            }
            if (fixedFrame % detectionStep == 0)
            {
                dir = newPos - oldPos;
                distanceSinceLastCheck = dir.magnitude;
                totalTraveledDistance += distanceSinceLastCheck;
                if (distanceSinceLastCheck > 0)
                {
                    dir /= distanceSinceLastCheck;
                    if (Physics.Raycast(oldPos, dir, out hit, distanceSinceLastCheck, bulletMask, QueryTriggerInteraction.Ignore))
                    {
                        newPos = hit.point;
                        if (OnHit(hit))
                        {
                            hasHit = true;
                            Disable();
                        }
                    }
                }
                if (bulletRange > 0 && totalTraveledDistance > bulletRange)
                {
                    Disable();
                }
                oldPos = _transform.position;
            }
            fixedFrame++;
            _transform.position = newPos;
        }
        private void Disable()
        {
            ResetBullet();
            gameObject.SetActive(false);
        }
        private bool OnHit(RaycastHit hit)
        {
            Ray mRay = new Ray(_transform.position, _transform.forward);
            if (!bulletData.isNetwork)
            {
                if (hit.rigidbody != null && !hit.rigidbody.isKinematic)
                {
                    float mAdjust = 1.0f / (Time.timeScale * (0.02f / Time.fixedDeltaTime));
                    hit.rigidbody.AddForceAtPosition(((mRay.direction * bulletData.ImpactForce) / Time.timeScale) / mAdjust, hit.point);
                }
            }
            switch (hit.transform.tag)
            {
                case "BallisticIgnore":
                    return false;
                case "Projectile":
                    break;
                case RuntimeServices.HITBOX_TAG:
                    SendPlayerDamage(hit);
                    break;
                case "AI":
                    SendBotDamage(hit);
                    break;
                case "Player":
                    SendPlayerDamageFromBot(hit);
                    break;
                case "Facility":
                    SpawnImpactEffect("decal", hit);
                    SendFacilityDamage(hit);
                    break;
                case "SurfaceTimber":
                    InstanceHitParticle("decalw", hit);
                    break;
                case "SurfaceConcrete":
                    InstanceHitParticle("decalc", hit);
                    break;
                case "SurfaceMetal":
                    InstanceHitParticle("decalm", hit, true);
                    break;
                case "SurfaceSoil":
                    InstanceHitParticle("decals", hit);
                    break;
                case "SurfaceLiquid":
                    InstanceHitParticle("decalwt", hit);
                    break;
                default:
                    InstanceHitParticle("decal", hit);
                    break;
            }
            Disable();
            return true;
        }
        void SendPlayerDamage(RaycastHit hit)
        {
            if (bulletData.isNetwork) return;
            IGameDamageable damageable = hit.transform.GetComponent<IGameDamageable>();
            if (damageable != null)
            {
                DamageInfo damageData = BuildBaseDamageData();
                var playerRefs = hit.transform.root.GetComponent<PlayerRig>();
                if (playerRefs != null)
                {
                    PublishCombatDamage(playerRefs.playerSettings.PlayerTeam, damageData.Damage);
                }
                var botRefs = hit.transform.root.GetComponent<AIBotReferences>();
                if (botRefs != null && !isOneTeamMode)
                {
                    PublishCombatDamage(botRefs.PlayerTeam, damageData.Damage);
                }
                if (bulletData.GameActor != null)
                {
                    damageData.Cause = bulletData.GameActor.isRealPlayer ? DamageCause.Player : DamageCause.Bot;
                }
                else
                {
                    damageData.Cause = DamageCause.Player;
                }
                damageable.ReceiveDamage(damageData);
            }
            if (ProjectConfigRoot.Instance.showGore)
            {
                GameObject go = ObjectRecycler.Instance.Instantiate("blood", hit.point, Quaternion.FromToRotation(Vector3.up, hit.normal));
                go.transform.parent = hit.transform;
            }
            Disable();
        }
        void SendBotDamage(RaycastHit hit)
        {
            if (!bulletData.isNetwork)
            {
                if (bulletData.GameActor == null)
                {
                    Debug.LogWarning($"未找到子弹归属者 {bulletData.ActorViewID}；若玩家刚进入对局可忽略。");
                }
                if (hit.transform.root != null && bulletData.GameActor.Name == hit.transform.root.name) { return; }
                IGameDamageable damageable = hit.transform.GetComponent<IGameDamageable>();
                if (damageable != null)
                {
                    var damageData = BuildBaseDamageData();
                    var botRefs = hit.transform.root.GetComponent<AIBotReferences>();
                    if (botRefs != null)
                    {
                        PublishCombatDamage(botRefs.PlayerTeam, damageData.Damage);
                    }
                    damageable.ReceiveDamage(damageData);
                }
            }
            GameObject go = ObjectRecycler.Instance.Instantiate("blood", hit.point, Quaternion.FromToRotation(Vector3.up, hit.normal));
            go.transform.parent = hit.transform;
            Disable();
        }
        void SendPlayerDamageFromBot(RaycastHit hit)
        {
            if (bulletData.isNetwork) return;
            var pdm = hit.transform.GetComponent<PlayerRig>();
            if (pdm != null && bulletData.GameActor != null)
            {
                DamageInfo info = BuildBaseDamageData();
                PublishCombatDamage(pdm.playerSettings.PlayerTeam, info.Damage);
                info.Cause = DamageCause.Bot;
                pdm.playerHealthManager.DoDamage(info);
                Disable();
            }
        }
        void SendFacilityDamage(RaycastHit hit)
        {
            if (bulletData.isNetwork) return;
            IGameDamageable damageable = hit.transform.GetComponent<IGameDamageable>();
            if (damageable != null)
            {
                var damageData = BuildBaseDamageData();
                damageable.ReceiveDamage(damageData);
            }
        }

        private void PublishCombatDamage(Team victimTeam, float damage)
        {
            Team attackerTeam = bulletData.GameActor != null ? bulletData.GameActor.Team : Team.None;
            EventBus.Publish(new CombatDamageDealtEvent(attackerTeam, victimTeam, damage, isOneTeamMode));
        }
        void InstanceHitParticle(string poolPrefab, RaycastHit hit, bool overrideDamageable = false)
        {
            SpawnImpactEffect(poolPrefab, hit);
            if (checkDamageables || overrideDamageable)
            {
                var damageable = hit.transform.GetComponent<IGameDamageable>();
                if (damageable == null) return;
                DamageInfo damageData = BuildBaseDamageData();
                damageData.Cause = DamageCause.Player;
                damageable.ReceiveDamage(damageData);
            }
        }
        void SpawnImpactEffect(string poolPrefab, RaycastHit hit)
        {
            GameObject go = ObjectRecycler.Instance.Instantiate(poolPrefab, hit.point, Quaternion.LookRotation(hit.normal));
            BulletMarkManager.InstantiateDecal(hit);
            if (go != null)
                go.transform.parent = hit.transform;
        }
        DamageInfo BuildBaseDamageData()
        {
            DamageInfo data = new DamageInfo()
            {
                Damage = (int)bulletData.Damage,
                Direction = bulletData.Position,
                GameActor = bulletData.GameActor,
                ActorViewID = bulletData.ActorViewID,
                WeaponID = bulletData.WeaponID,
            };
            if (data.GameActor != null) { data.From = data.GameActor.Name; }
            return data;
        }   
    }
}
