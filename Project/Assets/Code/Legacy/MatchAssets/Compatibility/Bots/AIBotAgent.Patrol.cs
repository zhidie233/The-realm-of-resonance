using UnityEngine;
using System.Collections.Generic;
using UnityEngine.AI;
using Photon.Pun;
using Photon.Realtime;
using Resonance.Foundation;
using Resonance.Core;
using Resonance.Actors;
using Resonance.Match;
using Resonance.Multiplayer;
using Resonance.World;
namespace Resonance.Bots
{
    public partial class AIBotAgent
    {
        void OnHoldingPosition()
        {
            SetDebugState(37, true);
            if (time > lastHoldPositionTime)
            {
                SetState(Target != null ? AIBrainState.Following : AIBrainState.Searching);
                return;
            }
        }
        void SwitchCover()
        {
            if (Agent.pathStatus != NavMeshPathStatus.PathComplete)
                return;
            if (SwitchCoverTimes <= 3)
            {
                Cover(true, AICoverZone.ToTarget);
                SwitchCoverTimes++;
            }
            else
            {
                SetState(AIBrainState.Following);
                SetDestination(TargetPosition, 3);
                SwitchCoverTimes = 0;
                AllOrNothing = true;
            }
        }
        void OnTargeContest(bool overrideCover)
        {
            if (AgentState == AIBrainState.Following || ForceFollowAtHalfHealth)
            {
                if (!Cover(overrideCover) || CanCover(behaviorSettings.maxCoverTime) || AllOrNothing)
                {
                    if (CachedTargetDistance <= 3)
                    {
                        SetDebugState(35);
                        Cover(true, AICoverZone.ToRandomPoint);
                    }
                    else
                    {
                        SetDebugState(18);
                        Follow();
                    }
                }
                else
                {
                    if (Target != null)
                    {
                        var fr = TargetDistance < 12 ? AIBotAttack.FireReason.Forced : AIBotAttack.FireReason.OnMove;
                        TriggerFire(fr);
                    }
                    SetDebugState(19);
                    SetCrouch(true);
                }
            }
            else if (AgentState == AIBrainState.Covering)
            {
                if (CanCover(5) && TargetDistance >= 7)
                {
                    SetDebugState(21);
                    Cover(true);
                }
                else
                {
                    SetDebugState(22);
                }
            }
            else
            {
                OnDirectConfrontation();
            }
        }
        void OnDirectConfrontation()
        {
            precisionRate = 1;
            if (CachedTargetDistance <= 15)
            {
                SetCrouch(false);
                if (AIHealth.GetHealth() <= 25)
                {
                    SetDebugState(36);
                    SetState(AIBrainState.Covering);
                    Cover(false, AICoverZone.ToRandomPoint);
                    Speed = soldierSettings.runSpeed;
                }
                else
                {
                    SetDebugState(23);
                    if (time > lastHoldPositionTime)
                    {
                        HoldPosition();
                    }
                    DetermineSpeedBaseOnRange();
                }
            }
            else
            {
                SetDebugState(35);
                DetermineSpeedBaseOnRange();
            }
            CheckConfrontation();
        }
        void SearchPlayers()
        {
            SetDebugState(-2);
            Transform target = behaviorSettings.agentBehavior == AIBrainAction.Aggressive ? GetNearestPlayer() : GetTargetOnRange();
            if (target != null) SetTarget(target);
            if (NetworkWrapper.IsMasterClient && !randomOnStartTake && availableTargets.Count > 0)
            {
                if (behaviorSettings.GetRandomTargetOnStart)
                {
                    SetTarget(availableTargets[Random.Range(0, availableTargets.Count)]);
                    randomOnStartTake = true;
                }
            }
            if (!HasATarget)
            {
                if (AgentState == AIBrainState.Following || AgentState == AIBrainState.Looking) { SetState(AIBrainState.Searching); }
            }
        }
        void CheckVision()
        {
            if (!HasATarget || !NetworkWrapper.IsMasterClient)
            {
                ObstacleBetweenTarget = false;
                return;
            }
            Vector3 relative = m_Transform.InverseTransformPoint(TargetPosition);
            playerInFront = (relative.x < 2f && relative.x > -2f) || (relative.x > -2f && relative.x < 2f);
            if (Physics.Linecast(AIWeapon.GetFirePosition(), TargetPosition, out obsRay, ObstaclesLayer, QueryTriggerInteraction.Ignore))
            {
                ObstacleBetweenTarget = obsRay.transform.root.CompareTag(RuntimeServices.LOCAL_PLAYER_TAG) == false;
            }
            else { ObstacleBetweenTarget = false; }
            if (wasTargetInSight != ObstacleBetweenTarget)
            {
                OnTargetLineOfSightChanged(wasTargetInSight, ObstacleBetweenTarget);
                wasTargetInSight = ObstacleBetweenTarget;
            }
        }
        public void HoldPosition(float forTime = 10)
        {
            SetState(AIBrainState.HoldingPosition);
            lastDestinationTime = Time.time + forTime;
        }
        void RandomPatrol(bool precision)
        {
            if (isDead || !NetworkWrapper.IsMasterClient)
                return;
            float precisionArea = soldierSettings.farRange;
            if (precision)
            {
                if (TargetDistance < soldierSettings.mediumRange)
                {
                    SetDebugState(24);
                    if (!HasATarget)
                    {
                        SetTarget(GetNearestPlayer());
                    }
                    SetState(behaviorSettings.agentBehavior == AIBrainAction.Protective ? AIBrainState.Covering : AIBrainState.Looking);
                    precisionArea = 5;
                }
                else
                {
                    SetDebugState(25);
                    SetState(behaviorSettings.agentBehavior == AIBrainAction.Aggressive ? AIBrainState.Following : AIBrainState.Searching);
                    precisionArea = 8;
                }
            }
            else
            {
                SetDebugState(26);
                SetState(AIBrainState.Patrolling);
                if (behaviorSettings.agentBehavior == AIBrainAction.Aggressive && !HasATarget)
                {
                    SetTarget(GetNearestPlayer());
                    SetCrouch(false);
                }
                ForceCoverFire = false;
            }
            SetLookAtState(AIGaze.Path);
            AIWeapon.IsFiring = false;
            if (!Agent.hasPath || (time - lastPathTime) > 5)
            {
                SetDebugState(27);
                bool toAnCover = (Random.value <= behaviorSettings.randomCoverProbability);
                Vector3 randomDirection = TargetPosition + (Random.insideUnitSphere * precisionArea);
                if (toAnCover) { randomDirection = AICoverSpotManager.Instance.GetCoverOnRadius(m_Transform, 20).Position; }
                if (!HasATarget && isOneTeamMode)
                {
                    randomDirection += m_Transform.localPosition;
                }
                NavMeshHit hit;
                NavMesh.SamplePosition(randomDirection, out hit, precisionArea, 1);
                finalPosition = hit.position;
                lastPathTime = time + Random.Range(1, 5);
                DetermineSpeedBaseOnRange();
                SetCrouch(false);
            }
            else
            {
                if (Agent.hasPath)
                {
                    SetDebugState(28);
                }
                else
                {
                    SetDebugState(32);
                }
            }
            SetDestination(finalPosition, 1, true);
        }
        public void KillTheTarget()
        {
            if (!HasATarget) return;
            SetTarget(null);
            photonView.RPC(nameof(RpcSyncBotTarget), RpcTarget.Others, -1);
        }
        void CheckConfrontation()
        {
            if (AgentState != AIBrainState.Covering)
            {
                if (lookTime >= 5)
                {
                    SetState(AIBrainState.Following);
                    lookTime = 0;
                    return;
                }
                lookTime += delta;
                SetState(AIBrainState.Looking);
            }
            TriggerFire();
            SetCrouch(playerInFront && !ObstacleBetweenTarget);
        }
        private void LookAtControl()
        {
            if (!isMaster) return;
            if ((Time.frameCount % AIManager.Instance.updateBotsLookAtEach) == 0 || forceUpdateRotation)
            {
                if (CommonUtil.Distance(m_Transform.localPosition, LookAtPosition) <= 3)
                {
                    Vector3 lap = LookAtPosition;
                    float heightDiff = Mathf.Abs(lap.y - headBoneReference.position.y);
                    if (heightDiff > 2.0f)
                    {
                        lap.y = Mathf.Lerp(headBoneReference.position.y, lap.y, 0.5f);
                    }
                    LookAtPosition = lap;
                    LookAtDirection = LookAtPosition - m_Transform.localPosition;
                }
                localRotation = m_Transform.localEulerAngles;
                localRotation.y = Quaternion.LookRotation(LookAtDirection).eulerAngles.y;
                forceUpdateRotation = false;
            }
            m_Transform.localRotation = Quaternion.Slerp(m_Transform.localRotation, Quaternion.Euler(localRotation), delta * soldierSettings.rotationSmoothing);
        }
        void Follow()
        {
            if (AgentState == AIBrainState.Covering && Random.value > 0.5f) return;
            SetLookAtState(AIGaze.Target);
            SetCrouch(false);
            SetDestination(TargetPosition, 3);
            if (CachedTargetDistance <= 3)
            {
                CoverTime = 0;
                Speed = soldierSettings.walkSpeed;
                if (Cover(true, AICoverZone.ToTarget) && Random.value >= 0.5f)
                {
                    SetDebugState(29);
                }
                else if (Cover(true, AICoverZone.ToRandomPoint))
                {
                    SetDebugState(30);
                }
                else
                {
                    SetDebugState(34);
                    SetDestination(m_Transform.localPosition - (m_Transform.forward * 3), 0.1f);
                }
                SetState(AIBrainState.Covering);
                CheckConfrontation();
                SetCrouch(false);
                TriggerFire(AIBotAttack.FireReason.Forced);
            }
            else
            {
                DetermineSpeedBaseOnRange();
                SetDebugState(33);
                TriggerFire();
            }
        }
    }
}
