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
        public void TriggerFire(AIBotAttack.FireReason reason = AIBotAttack.FireReason.Normal)
        {
            if (LookingAt == AIGaze.Path) SetLookAtState(AIGaze.Target);
            AIWeapon.Fire(reason);
        }
        private void DetermineSpeedBaseOnRange()
        {
            Speed = (Target != null && CachedTargetDistance > soldierSettings.mediumRange) ? soldierSettings.runSpeed : soldierSettings.walkSpeed;
        }
        public void SetState(AIBrainState newState)
        {
            if (newState == AgentState) return;
            OnAgentStateChanged(AgentState, newState);
            AgentState = newState;
        }
        public void SetTarget(Transform newTarget)
        {
            if (Target == newTarget) return;
            OnTargetChanged(Target, newTarget);
            Target = newTarget;
            if (!NetworkWrapper.IsMasterClient) return;
            if (Target == null)
            {
                photonView.RPC(nameof(RpcSyncBotTarget), RpcTarget.Others, -1);
            }
            else
            {
                PhotonView view = GetPhotonView(Target.root.gameObject);
                if (view != null)
                {
                    photonView.RPC(nameof(RpcSyncBotTarget), RpcTarget.Others, view.ViewID);
                }
            }
        }
        public void SetLookAtState(AIGaze newLookAt)
        {
            if (LookingAt == newLookAt) return;
            if (LookingAt == AIGaze.PathToTarget && newLookAt == AIGaze.Target)
            {
                if (ObstacleBetweenTarget) return;
            }
            LookingAt = newLookAt;
            forceUpdateRotation = true;
        }
        public void SetDestination(Vector3 position, float stoppingDistance, bool checkRate = false)
        {
            if (checkRate && (time - lastDestinationTime) < 2) return;
            if (IsPositionReachable(position))
            {
                Agent.stoppingDistance = stoppingDistance;
                Agent.SetDestination(position);
                lastDestinationTime = time;
            }
            else
            {
                Vector3 fallbackPosition = FindNearestReachablePosition(position);
                if (fallbackPosition != Vector3.zero)
                {
                    Agent.stoppingDistance = stoppingDistance;
                    Agent.SetDestination(fallbackPosition);
                    lastDestinationTime = time;
                }
            }
        }
        public bool IsPositionReachable(Vector3 targetPosition)
        {
            float heightDifference = Mathf.Abs(targetPosition.y - transform.position.y);
            if (heightDifference <= 500f)
            {
                NavMeshHit hit;
                if (NavMesh.SamplePosition(targetPosition, out hit, 5.0f, NavMesh.AllAreas))
                {
                    NavMeshPath path = new NavMeshPath();
                    if (Agent.CalculatePath(hit.position, path))
                    {
                        return path.status == NavMeshPathStatus.PathComplete;
                    }
                }
            }
            return false;
        }
        private Vector3 FindNearestReachablePosition(Vector3 targetPosition, float searchRadius = 10f)
        {
            for (int i = 0; i < 10; i++)
            {
                Vector3 randomPoint = targetPosition + Random.insideUnitSphere * searchRadius;
                randomPoint.y = targetPosition.y;
                NavMeshHit hit;
                if (NavMesh.SamplePosition(randomPoint, out hit, searchRadius, NavMesh.AllAreas))
                {
                    if (IsPositionReachable(hit.position))
                    {
                        return hit.position;
                    }
                }
            }
            return Vector3.zero;
        }
        void SetCrouch(bool crouch)
        {
            if (IsCrouch == crouch || time - lastCrouchTime < 0.5f) return;
            lastCrouchTime = time;
            if (crouch && (AgentState == AIBrainState.Following || AgentState == AIBrainState.Looking))
            {
                crouch = false;
            }
            Anim.SetBool(animationHash[0], crouch);
            Speed = crouch ? soldierSettings.crouchSpeed : soldierSettings.walkSpeed;
            if (IsCrouch != crouch)
            {
                photonView.RPC(nameof(RpcSyncBotCrouch), RpcTarget.Others, crouch);
                IsCrouch = crouch;
            }
        }
        void CheckEnemiesDistances()
        {
            if (!behaviorSettings.checkEnemiesWhenHaveATarget || availableTargets.Count <= 0) return;
            if (time < nextEnemiesCheck) return;
            CachedTargetDistance = CommonUtil.Distance(m_Transform.localPosition, TargetPosition);
            for (int i = 0; i < availableTargets.Count; i++)
            {
                if (availableTargets[i] == null || availableTargets[i] == Target || availableTargets[i].name.Contains("(die)")) continue;
                float otherDistance = CommonUtil.Distance(m_Transform.localPosition, availableTargets[i].position);
                if (otherDistance > soldierSettings.limitRange) continue;
                if (otherDistance < CachedTargetDistance && (CachedTargetDistance - otherDistance) > 5)
                {
                    Vector3 targetDir = availableTargets[i].position - m_Transform.localPosition;
                    float Angle = Vector3.Angle(targetDir, m_Transform.forward);
                    if (Angle > -55 && Angle < 55)
                    {
                        SetTarget(availableTargets[i]);
                        nextEnemiesCheck = time + 3;
                    }
                }
            }
        }
    }
}
