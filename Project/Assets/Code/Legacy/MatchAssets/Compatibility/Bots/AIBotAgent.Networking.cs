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
        public override void UpdateTargetList()
        {
            if (Target != null) return;
            AIManager.Instance.GetTargetsFor(this, ref availableTargets);
            AimTarget.name = AIName;
        }
        public override void CheckTargets()
        {
            if (Target != null && Target.name.Contains("(die)"))
            {
                SetTarget(null);
            }
        }
        public override void Respawn()
        {
            photonView.RPC(nameof(RpcRespawnBot), RpcTarget.All);
        }
        public void FootStep()
        {
            if (velocityMagnitude > 0.2f)
                footstep?.UpdateStep(Agent.speed);
        }
        [PunRPC]
        public void RpcSyncBotTarget(int viewId)
        {
            if (viewId == -1)
            {
                SetTarget(null);
                return;
            }
            GameObject pr = FindPlayerRoot(viewId);
            if (pr != null) SetTarget(pr.transform);
        }

        [PunRPC]
        public void RpcSyncBotCrouch(bool crouch)
        {
            Anim.SetBool(animationHash[0], crouch);
        }

        [PunRPC]
        public void RpcRespawnBot()
        {
            DoAliveRespawn();
        }

        [PunRPC]
        public void RpcKillBot(Vector3 direction, bool isExplosion, PhotonMessageInfo info)
        {
            References.aiAnimation.Ragdolled(direction, isExplosion);
            if ((NetworkWrapper.Time - info.SentServerTime) > ProjectConfigRoot.Instance.respawnDelay + 1)
            {
                Debug.LogWarning("死亡回调延迟过大。");
            }
            this.InvokeAfter(ProjectConfigRoot.Instance.respawnDelay + 2, () =>
            {
                if (GetGameMode.GetGameModeInfo().spawnOnRoundBegin != GameModeSettings.OnRoundBegin.WaitUntilRoundFinish)
                    Debug.LogWarning("该机器人未能正常销毁。");
            });
        }

        [PunRPC]
        public void RpcDespawnBot()
        {
            if (NetworkWrapper.IsMasterClient) NetworkWrapper.Destroy(gameObject);
        }

        private void DoAliveRespawn()
        {
            Agent.isStopped = false;
            AIHealth.SetHealth(100, true);
            isGameStarted = false;
            Target = null;
            this.InvokeAfter(2, () => { isGameStarted = MatchTimeManager.Instance.TimeState == RoomTimeState.Started; });
            if (NetworkWrapper.IsMasterClient)
            {
                var spawn = SpawnPointManager.Instance.GetSequentialSpawnPoint(AITeam).transform;
                Agent.Warp(spawn.position);
                m_Transform.position = spawn.position;
                m_Transform.rotation = spawn.rotation;
            }
        }
        void OnLocalSpawn()
        {
            if (!isOneTeamMode && RuntimeServices.LocalPlayer.Team == AITeam)
            {
                References.namePlateDrawer.enabled = true;
            }
        }
        public void OnPhotonPlayerConnected(Player newPlayer)
        {
            if (NetworkWrapper.IsMasterClient && newPlayer.ActorNumber != NetworkWrapper.LocalPlayer.ActorNumber)
            {
                photonView.RPC("RpcSyncHealth", newPlayer, AIHealth.GetHealth());
            }
        }
        protected virtual void OnEnable()
        {
            EventBus.Subscribe<LocalPlayerSpawnedEvent>(OnEvt_onLocalPlayerSpawn_OnLocalSpawn);
            EventBus.Subscribe<MatchStartedEvent>(OnEvt_onMatchStart_OnMatchStart);
            EventBus.Subscribe<MatchStateChangedEvent>(OnEvt_onMatchStateChanged_OnMatchStateChange);
        }
        protected virtual void OnDisable()
        {
            EventBus.Unsubscribe<LocalPlayerSpawnedEvent>(OnEvt_onLocalPlayerSpawn_OnLocalSpawn);
            NetworkCallbacks.PlayerEnteredRoom -= OnPhotonPlayerConnected;
            EventBus.Unsubscribe<MatchStartedEvent>(OnEvt_onMatchStart_OnMatchStart);
            EventBus.Unsubscribe<MatchStateChangedEvent>(OnEvt_onMatchStateChanged_OnMatchStateChange);
        }
        void OnMatchStateChange(MatchState state)
        {
            if (state == MatchState.Waiting || state == MatchState.Starting) isGameStarted = false;
            else isGameStarted = MatchTimeManager.Instance.TimeState == RoomTimeState.Started;      
        }
        void OnMatchStart()
        {
            isGameStarted = GameController.Instance.GameMatchState != MatchState.Waiting && MatchTimeManager.Instance.TimeState == RoomTimeState.Started;
            UpdateTargetList();
        }
        public override void OnDeath() { CancelInvoke(); }
        private float Speed
        {
            get => Agent.speed;
            set
            {
                bool cr = Anim.GetBool(animationHash[0]);
                if (cr)
                {
                    Agent.speed = 2;
                }
                else
                {
                    Agent.speed = value;
                }
            }
        }
        public override Vector3 TargetPosition
        {
            get
            {
                if (Target != null) { return Target.position; }
                if (!isOneTeamMode && availableTargets.Count > 0)
                {
                    Transform t = GetNearestPlayer();
                    if (t != null)
                    {
                        return t.position;
                    }
                    else { return m_Transform.position + (m_Transform.forward * 3); }
                }
                return Vector3.zero;
            }
        }
    }
}
