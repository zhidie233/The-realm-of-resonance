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
        void CorrectLookAt()
        {
            SetLookAtState(AIGaze.PathToTarget);
        }
        void TargetControl()
        {
            if (Time.frameCount % precisionRate != 0) return;
            CachedTargetDistance = CommonUtil.Distance(Target.position, m_Transform.localPosition);
            if (CachedTargetDistance >= soldierSettings.limitRange)
            {
                WhenTargetOutOfRange();
            }
            else if (CachedTargetDistance > soldierSettings.closeRange && CachedTargetDistance < soldierSettings.mediumRange)
            {
                WhenTargetOnMediumRange();
            }
            else if (CachedTargetDistance <= soldierSettings.closeRange)
            {
                WhenTargetOnCloseRange();
            }
            else if (CachedTargetDistance < soldierSettings.limitRange)
            {
                WhenTargetOnLimitRange();
            }
            else
            {
                SetDebugState(101, true);
            }
        }
        void WhenTargetOutOfRange()
        {
            if (behaviorSettings.targetOutRangeBehavior == AIOutOfRangeAction.SearchNewNearestTarget)
            {
                var newTarget = GetNearestPlayer();
                if (newTarget != Target)
                {
                    SetTarget(newTarget);
                    return;
                }
            }
            precisionRate = 8;
            if (AgentState == AIBrainState.Following || FocusOnSingleTarget)
            {
                if (!isOneTeamMode)
                {
                    if (!Agent.hasPath || (Time.frameCount % 300) == 0)
                    {
                        if (CommonUtil.Distance(TargetPosition, Agent.destination) > 1)
                        {
                            SetDestination(TargetPosition, 3);
                        }
                    }
                }
                else
                {
                    RandomPatrol(true);
                }
                SetDebugState(0, true);
            }
            else if (AgentState == AIBrainState.Searching)
            {
                SetDebugState(1, true);
                RandomPatrol(true);
            }
            else
            {
                SetDebugState(2, true);
                SetTarget(null);
                RandomPatrol(false);
                SetState(AIBrainState.Patrolling);
            }
            Speed = behaviorSettings.agentBehavior == AIBrainAction.Aggressive ? soldierSettings.runSpeed : soldierSettings.walkSpeed;
            if (!AIWeapon.IsFiring)
            {
                Anim.SetInteger("UpperState", 4);
            }
        }
        void WhenTargetOnMediumRange()
        {
            SetDebugState(3, true);
            precisionRate = 4;
            OnTargeContest(false);
        }
        void WhenTargetOnCloseRange()
        {
            SetDebugState(4, true);
            precisionRate = 2;
            Follow();
        }
        void WhenTargetOnLimitRange()
        {
            SetDebugState(5, true);
            OnTargeContest(true);
            precisionRate = 1;
        }
        void OnCovering()
        {
            if (Time.frameCount % precisionRate != 0) return;
            if (Target != null)
            {
                CachedTargetDistance = TargetDistance;
                if (CachedTargetDistance <= soldierSettings.mediumRange && playerInFront)
                {
                    if (behaviorSettings.agentBehavior == AIBrainAction.Aggressive)
                    {
                        if (!Agent.hasPath)
                        {
                            SetDebugState(38, true);
                            SetState(AIBrainState.Following);
                            SetDestination(TargetPosition, 3);
                        }
                        else
                        {
                            if (AgentState == AIBrainState.Covering)
                            {
                                SetDebugState(6, true);
                                if (!ObstacleBetweenTarget)
                                {
                                    TriggerFire(playerInFront ? AIBotAttack.FireReason.Forced : AIBotAttack.FireReason.OnMove);
                                }
                                if(CachedTargetDistance < soldierSettings.mediumRange)
                                {
                                    SetCrouch(false);
                                }
                                if (AIHealth.GetHealth() <= 30 && CachedTargetDistance < soldierSettings.closeRange)
                                {
                                    SetState(AIBrainState.Following);
                                    SetDestination(GetPositionAround(TargetPosition, 35), 5);
                                }
                            }
                            else
                            {
                                SetDebugState(39, true);
                            }
                        }
                    }
                    else
                    {
                        SetDebugState(7, true);
                        SetState(AIBrainState.Covering);
                        if (!Agent.hasPath)
                        {
                            Cover(false);
                        }
                    }
                    TriggerFire(AIBotAttack.FireReason.OnMove);
                }
                else if (CachedTargetDistance > soldierSettings.limitRange && CanCover(7))
                {
                    SetDebugState(8, true);
                    SetState(AIBrainState.Searching);
                    SetCrouch(false);
                    TriggerFire(AIBotAttack.FireReason.OnMove);
                }
                else if (ForceCoverFire && !ObstacleBetweenTarget)
                {
                    SetDebugState(9, true);
                    SetLookAtState(AIGaze.Target);
                    TriggerFire(AIBotAttack.FireReason.Forced);
                    if (behaviorSettings.agentBehavior == AIBrainAction.Protective || CachedTargetDistance > soldierSettings.mediumRange)
                    {
                        if (CanCover(behaviorSettings.maxCoverTime)) { SwitchCover(); }
                    }
                }
                else if (CanCover(behaviorSettings.maxCoverTime) && CachedTargetDistance >= 7)
                {
                    SetDebugState(10, true);
                    SwitchCover();
                    TriggerFire(AIBotAttack.FireReason.OnMove);
                }
                else
                {
                    if (playerInFront)
                    {
                        Speed = soldierSettings.walkSpeed;
                        TriggerFire(AIBotAttack.FireReason.Forced);
                        SetDebugState(11, true);
                    }
                    else
                    {
                        SetDebugState(12, true);
                        Speed = soldierSettings.runSpeed;
                        CheckConfrontation();
                        SetLookAtState(AIGaze.Target);
                        TriggerFire(AIBotAttack.FireReason.OnMove);
                        SetCrouch(false);
                    }
                }
            }
            if (Agent.pathStatus == NavMeshPathStatus.PathComplete)
            {
                if (CurrentCover != null && CurrentCover.Crouch) { SetCrouch(true); }
            }
        }
        private bool Cover(bool overridePoint, AICoverZone coverArea = AICoverZone.ToPoint)
        {
            if (AICoverSpotManager.Instance == null)
            {
                Debug.LogError("AICoverSpotManager实例为空！");
                return false;
            }
            if (behaviorSettings.agentBehavior == AIBrainAction.Aggressive && CachedTargetDistance > 20)
            {
                SetState(AIBrainState.Following);
                return false;
            }
            Transform t = transform;
            switch (coverArea)
            {
                case AICoverZone.ToTarget:
                    t = Target;
                    break;
            }
            if (overridePoint)
            {
                if (Agent.pathStatus == NavMeshPathStatus.PathComplete)
                {
                    if (coverArea == AICoverZone.ToRandomPoint)
                    {
                        CurrentCover = AICoverSpotManager.Instance.GetCoverOnRadius(t, 30);
                    }
                    else
                    {
                        CurrentCover = AICoverSpotManager.Instance.GetCloseCover(t, CurrentCover);
                    }
                }
                SetDebugState(13);
            }
            else
            {
                SetDebugState(14);
                CurrentCover = AICoverSpotManager.Instance.GetCloseCover(t);
            }
            if (CurrentCover != null && (time - CoverTime) > behaviorSettings.coverColdDown)
            {
                SetDebugState(15);
                Speed = playerInFront ? soldierSettings.walkSpeed : soldierSettings.runSpeed;
                SetDestination(CurrentCover.transform.position, 0.1f);
                SetState(AIBrainState.Covering);
                CoverTime = time;
                TriggerFire(behaviorSettings.agentBehavior == AIBrainAction.Aggressive ? AIBotAttack.FireReason.Normal : AIBotAttack.FireReason.OnMove);
                return true;
            }
            else
            {
                if (Target != null)
                {
                    SetDebugState(16);
                    SetDestination(TargetPosition, 3);
                    DetermineSpeedBaseOnRange();
                    FocusOnSingleTarget = true;
                    SetState(AIBrainState.Searching);
                }
                else
                {
                    SetDebugState(17);
                    CurrentCover = AICoverSpotManager.Instance.GetCloseCoverForced(m_Transform);
                    if (CurrentCover != null)
                    {
                        SetDestination(CurrentCover.transform.position, 0.1f);
                        Speed = Probability(0.5f) ? soldierSettings.walkSpeed : soldierSettings.runSpeed;
                    }
                }
                return false;
            }
        }
        public override void OnGetHit(Vector3 pos)
        {
            LastHitDirection = pos;
            if (AICoverSpotManager.Instance == null)
            {
                Debug.LogError("AICoverSpotManager不可用，无法寻找掩护");
                SetLookAtState(AIGaze.Target);
                return;
            }
            if (AgentState != AIBrainState.Covering)
            {
                if (AgentState == AIBrainState.Following && TargetDistance <= soldierSettings.mediumRange && !ObstacleBetweenTarget)
                {
                    SetLookAtState(AIGaze.Target);
                    return;
                }
                Cover(false);
            }
            else
            {
                if (!playerInFront)
                {
                    SetLookAtState(AIGaze.Target);
                    Cover(true);
                }
                else
                {
                    ForceCoverFire = true;
                    SetLookAtState(AIGaze.HitDirection);
                }
                if (AIHealth.GetHealth() <= 50 && Agent.pathStatus == NavMeshPathStatus.PathComplete)
                {
                    Cover(true);
                }
            }
        }
    }
}
