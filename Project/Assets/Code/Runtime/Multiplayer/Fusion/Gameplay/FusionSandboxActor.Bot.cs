using System;
using System.Collections.Generic;
using Fusion;
using Resonance.Anomaly;
using Resonance.Foundation;
using UnityEngine;
using UnityEngine.AI;

namespace Resonance.Multiplayer.Fusion
{
    public sealed partial class FusionSandboxActor
    {
        private const float BotReloadWindup = 0.25f;
        private const float BotReloadClipInterval = 0.5f;
        private const float BotMuzzleRootHeight = 1.235f;
        private const int BotCoverSwitchLimit = 3;
        private const float BotTargetScanInterval = 0.5f;
        private const float BotPathRefreshInterval = 0.7f;
        [Networked] private int BotWeaponIndex { get; set; }
        [Networked] private int BotFollowingShots { get; set; }
        internal RobotConfig.Weapon BotWeapon => Arena.GetBotWeapons(Team)[BotWeaponIndex];
        internal Vector3 BotMuzzlePosition =>
            transform.TransformPoint(BotWeapon.muzzle + Vector3.up * BotMuzzleRootHeight) - Vector3.up * BodyHalfHeight;
        private float BotReloadSeconds => BotReloadWindup + BotWeapon.reload.Length * BotReloadClipInterval;

        private NavMeshPath patrolPath;
        private Vector3[] patrolCorners = Array.Empty<Vector3>();
        private int patrolPoint;
        private int patrolCorner;
        private TickTimer patrolRefresh;
        private AIBrainState botState;
        private FusionSandboxActor botTarget;
        private int botCover = -1;
        private float lastBotCover;
        private int botCoverSwitches;
        private bool coverFire;
        private Vector3 hitDirection;
        private readonly List<FusionSandboxActor> botTargets = new();
        private bool pickedStartingTarget;
        private TickTimer botTargetScan;
        private TickTimer botCoverRetry;
        private float nextEnemyCheck;

        private static Vector3 FindTargetDirection(Vector3 from, Vector3 to)
        {
            var offset = to - from;
            return new Vector3(offset.x, 0, offset.z).normalized;
        }

        private Vector3 FindTargetDirection(Vector3 target) => FindTargetDirection(transform.position, target);

        private Vector3 GetPatrolDirection()
        {
            if (patrolRefresh.ExpiredOrNotRunning(Runner))
            {
                if (patrolCorner >= patrolCorners.Length) patrolPoint++;
                UpdatePatrolPath(Arena.GetPatrolPoint(patrolPoint));
                patrolRefresh = TickTimer.CreateFromSeconds(Runner, BotPathRefreshInterval);
            }

            return GetBotPathDirection(0.4f);
        }

        private Vector3 GetBotPathDirection(float stoppingDistance)
        {
            while (patrolCorner < patrolCorners.Length)
            {
                var offset = patrolCorners[patrolCorner] - transform.position;
                float stop = patrolCorner == patrolCorners.Length - 1 ? stoppingDistance : 0.4f;
                if (new Vector2(offset.x, offset.z).sqrMagnitude > stop * stop)
                    return new Vector3(offset.x, 0, offset.z).normalized;
                patrolCorner++;
            }
            return Vector3.zero;
        }

        private void UpdatePatrolPath(Vector3 destination)
        {
            if (TryBuildBotPath(destination, allowNearbyGoal: true)) return;
            patrolCorners = Array.Empty<Vector3>();
            patrolCorner = 0;
        }

        private bool TryBuildBotPath(Vector3 destination, bool allowNearbyGoal)
        {
            patrolPath ??= new NavMeshPath();
            var feet = transform.position - Vector3.up * BodyHalfHeight;
            if (!NavMesh.SamplePosition(feet, out var origin, 2f, NavMesh.AllAreas) ||
                !NavMesh.SamplePosition(destination, out var goal, 2f, NavMesh.AllAreas)) return false;
            if (!NavMesh.CalculatePath(origin.position, goal.position, NavMesh.AllAreas, patrolPath) ||
                patrolPath.status != NavMeshPathStatus.PathComplete)
            {
                if (!allowNearbyGoal || !FindReachableBotPath(origin.position, destination)) return false;
            }
            patrolCorners = patrolPath.corners;
            patrolCorner = 0;
            return true;
        }

        private bool FindReachableBotPath(Vector3 origin, Vector3 destination)
        {
            for (int attempt = 0; attempt < 10; attempt++)
            {
                var candidate = destination + UnityEngine.Random.insideUnitSphere * 10f;
                candidate.y = destination.y;
                if (!NavMesh.SamplePosition(candidate, out var hit, 10f, NavMesh.AllAreas)) continue;
                if (!NavMesh.CalculatePath(origin, hit.position, NavMesh.AllAreas, patrolPath)) continue;
                if (patrolPath.status == NavMeshPathStatus.PathComplete) return true;
            }
            return false;
        }

        private void MoveBotOnMap()
        {
            if (ReloadTimer.Expired(Runner))
            {
                Magazine = MagazineCapacity;
                ReloadTimer = TickTimer.None;
            }
            UpdateBotTarget();

            bool hasTarget = botTarget != null;
            Vector3 target = hasTarget ? botTarget.transform.position : Vector3.zero;
            Vector3 shotOrigin = hasTarget ? BotShotOrigin() : Vector3.zero;
            bool visible = hasTarget && CanSeeBotTarget(shotOrigin, target);
            Vector3 relativeTarget = visible ? transform.InverseTransformPoint(target) : Vector3.zero;
            bool inFront = visible && relativeTarget.z > 0f && Mathf.Abs(relativeTarget.x) < 2f;
            float range = hasTarget ? Vector3.Distance(transform.position, target) : 0;
            var rules = Arena.BotRules;

            if (botState == AIBrainState.Covering && hasTarget)
                UpdateBotCovering(range, rules);
            else if (hasTarget)
                UpdateBotPursuit(range, rules);
            else if (botState != AIBrainState.Covering || Time.time - lastBotCover >= rules.maxCoverTime)
            {
                if (botState == AIBrainState.Covering) patrolRefresh = TickTimer.None;
                botState = AIBrainState.Patrolling;
                coverFire = false;
            }

            Vector3 direction;
            bool crouch = false;
            bool run = false;
            if (botState == AIBrainState.Covering)
            {
                direction = GetBotPathDirection(0.1f);
                crouch = direction == Vector3.zero && Arena.GetCover(botCover).crouch;
                run = !crouch && !inFront;
            }
            else if (hasTarget)
            {
                if (patrolRefresh.ExpiredOrNotRunning(Runner))
                {
                    UpdatePatrolPath(target);
                    patrolRefresh = TickTimer.CreateFromSeconds(Runner, BotPathRefreshInterval);
                }
                direction = GetBotPathDirection(3f);
                run = range > rules.botSearchRange;
            }
            else
                direction = GetPatrolDirection();

            bool close = range < 10f;
            if (visible && !IsReloading && FireCooldown.ExpiredOrNotRunning(Runner) &&
                (botState == AIBrainState.Covering || botState == AIBrainState.Following) &&
                (inFront || close || coverFire || range >= rules.botCloseRange))
                FireBotWeapon(shotOrigin, target, range >= rules.botCloseRange);

            var facing = visible ? FindTargetDirection(target)
                : coverFire ? FindTargetDirection(hitDirection) : direction;
            if (facing.sqrMagnitude > 0f)
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(facing),
                    Runner.DeltaTime * rules.botTurnSpeed);

            if (!MoveActor(new Vector2(direction.x, direction.z), sprint: run, crouch: crouch))
            {
                if (botState == AIBrainState.Covering)
                    LeaveBotCover(hasTarget ? AIBrainState.Following : AIBrainState.Patrolling);
                else if (botState == AIBrainState.Patrolling) patrolPoint++;
                patrolRefresh = TickTimer.None;
            }
        }

        private void UpdateBotPursuit(float range, RobotConfig rules)
        {
            if (range >= rules.botLimitRange || range <= rules.botCloseRange)
            {
                botState = AIBrainState.Following;
                return;
            }
            if (botCoverSwitches >= BotCoverSwitchLimit)
            {
                botState = AIBrainState.Following;
                return;
            }
            if (!MoveToBotCover(range >= rules.botSearchRange, false))
                botState = AIBrainState.Following;
        }

        private void UpdateBotCovering(float range, RobotConfig rules)
        {
            if (range >= rules.botLimitRange)
            {
                LeaveBotCover(AIBrainState.Following);
                return;
            }
            if (range < 7f || Time.time - lastBotCover < rules.maxCoverTime) return;
            if (botCoverSwitches >= BotCoverSwitchLimit)
            {
                LeaveBotCover(AIBrainState.Following);
                return;
            }
            botCoverSwitches++;
            if (!MoveToBotCover(true, false, true))
                LeaveBotCover(AIBrainState.Following);
        }

        private void LeaveBotCover(AIBrainState next)
        {
            botState = next;
            coverFire = false;
            patrolRefresh = TickTimer.None;
        }

        private void FireBotWeapon(Vector3 origin, Vector3 target, bool moving)
        {
            var weapon = CurrentWeapon;
            float interval = weapon.FireInterval;
            if (moving)
                interval = UnityEngine.Random.Range(interval * 2f, interval * 5f);
            TryFire(weapon, FusionWeaponBallistics.For(weapon.Ballistics),
                origin, (target - origin).normalized);

            Magazine--;
            BotFollowingShots++;
            if (Magazine == 0)
                ReloadTimer = TickTimer.CreateFromSeconds(Runner, BotReloadSeconds);
            else if (BotFollowingShots > BotWeapon.shotsBeforePause && UnityEngine.Random.Range(0, 15) > 12)
            {
                interval += UnityEngine.Random.Range(0.01f, 5f);
                BotFollowingShots = 0;
            }
            FireCooldown = TickTimer.CreateFromSeconds(Runner, interval);
        }

        private void UpdateBotTarget()
        {
            if (!Arena.CanFight)
            {
                SetBotTarget(null);
                botTargetScan = TickTimer.None;
                return;
            }

            if (!CanTarget(botTarget)) SetBotTarget(null);
            if (!botTargetScan.ExpiredOrNotRunning(Runner)) return;
            botTargetScan = TickTimer.CreateFromSeconds(Runner, BotTargetScanInterval);
            var rules = Arena.BotRules;
            if (botTarget == null)
            {
                bool randomStart = rules.randomTargetOnStart && !pickedStartingTarget;
                bool nearest = !randomStart && rules.behavior == AIBrainAction.Aggressive;
                SetBotTarget(FindBotTarget(nearest, randomStart || nearest ? 1000f : rules.botSearchRange));
                if (randomStart && botTarget != null) pickedStartingTarget = true;
                return;
            }

            float distance = Vector3.Distance(transform.position, botTarget.transform.position);
            if (distance >= rules.botLimitRange && rules.outOfRangeBehavior == AIOutOfRangeAction.SearchNewNearestTarget)
            {
                SetBotTarget(FindBotTarget(true, 1000f));
                return;
            }

            if (!rules.checkCloserTargets || Time.time < nextEnemyCheck) return;
            foreach (var candidate in Arena.GetCombatants())
            {
                if (candidate == botTarget || !CanTarget(candidate)) continue;
                Vector3 offset = candidate.transform.position - transform.position;
                float range = offset.magnitude;
                if (range > rules.botLimitRange || distance - range <= 5f ||
                    Vector3.Angle(transform.forward, offset) >= 55f) continue;
                SetBotTarget(candidate);
                nextEnemyCheck = Time.time + 3f;
                return;
            }
        }

        private bool CanTarget(FusionSandboxActor actor) =>
            actor != null && actor != this && actor.Health > 0 && Arena.CanDamage(this, actor);

        private void SetBotTarget(FusionSandboxActor target)
        {
            if (target == botTarget) return;
            botTarget = target;
            patrolRefresh = TickTimer.None;
        }

        private FusionSandboxActor FindBotTarget(bool nearest, float distance)
        {
            FusionSandboxActor target = null;
            botTargets.Clear();
            foreach (var targetActor in Arena.GetCombatants())
            {
                if (!CanTarget(targetActor)) continue;
                float range = Vector3.Distance(transform.position, targetActor.transform.position);
                if (range >= distance) continue;
                if (nearest)
                {
                    distance = range;
                    target = targetActor;
                }
                else
                    botTargets.Add(targetActor);
            }
            return nearest || botTargets.Count == 0 ? target : botTargets[UnityEngine.Random.Range(0, botTargets.Count)];
        }

        private Vector3 BotShotOrigin()
        {
            Vector3 muzzle = BotMuzzlePosition;
            var stance = transform.position;
            stance.y = muzzle.y;
            var offset = muzzle - stance;
            return Runner.GetPhysicsScene().Raycast(stance, offset.normalized, offset.magnitude,
                Arena.WorldCollision, QueryTriggerInteraction.Ignore) ? stance : muzzle;
        }

        private bool CanSeeBotTarget(Vector3 origin, Vector3 target)
        {
            var offset = target - origin;
            return !Runner.GetPhysicsScene().Raycast(origin, offset.normalized, offset.magnitude,
                Arena.WorldCollision, QueryTriggerInteraction.Ignore);
        }

        private bool MoveToBotCover(bool change, bool force, bool toTarget = false)
        {
            if (Time.time - lastBotCover <= Arena.BotRules.coverCooldown ||
                !botCoverRetry.ExpiredOrNotRunning(Runner)) return false;
            Vector3 reference = toTarget && botTarget != null ? botTarget.transform.position : transform.position;
            int next = Arena.SelectBotCover(reference, change ? botCover : -1, force);
            if (next < 0) return false;
            if (!TryBuildBotPath(Arena.GetCover(next).position, allowNearbyGoal: false))
            {
                botCoverRetry = TickTimer.CreateFromSeconds(Runner, BotPathRefreshInterval);
                return false;
            }
            Arena.ClaimBotCover(next);
            botCover = next;
            botState = AIBrainState.Covering;
            lastBotCover = Time.time;
            coverFire = false;
            return true;
        }

        private void ReactToBotHit(Vector3 origin)
        {
            hitDirection = origin;
            bool noObstacle = botTarget != null && CanSeeBotTarget(BotShotOrigin(), botTarget.transform.position);
            float range = botTarget != null ? Vector3.Distance(transform.position, botTarget.transform.position) : 0f;
            if (botState != AIBrainState.Covering)
            {
                if (botState == AIBrainState.Following && noObstacle && range <= Arena.BotSearchRange) return;
                MoveToBotCover(false, botTarget == null);
                return;
            }
            bool inFront = noObstacle &&
                Mathf.Abs(transform.InverseTransformPoint(botTarget.transform.position).x) < 2f;
            if (!inFront || Health <= 50)
                MoveToBotCover(true, false);
            else
                coverFire = true;
        }

        private void ResetBotTactics()
        {
            botState = AIBrainState.Patrolling;
            botTarget = null;
            pickedStartingTarget = false;
            botTargetScan = TickTimer.None;
            botCoverRetry = TickTimer.None;
            nextEnemyCheck = 0;
            botCover = -1;
            lastBotCover = 0;
            botCoverSwitches = 0;
            coverFire = false;
            patrolRefresh = TickTimer.None;
            patrolCorners = Array.Empty<Vector3>();
            patrolCorner = 0;
        }

    }
}
