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

    public partial class AIBotAgent : AIBotCore
    {
        [Space(5)]
        [ScriptableDrawer] public AIBehaviorProfile behaviorSettings;
        [ScriptableDrawer] public AIBotProfile soldierSettings;

        [Header("Others")]
        public LayerMask ObstaclesLayer;
        public bool DebugStates = false;

        [Header("References")]
        public Transform aimTarget;
        public Footstep footstep;

        public override Transform AimTarget
        {
            get => aimTarget;
        }
        public bool playerInFront { get; set; }
        public bool ObstacleBetweenTarget { get; set; }
        public AIBotAttack AIWeapon { get; set; }
        public PlayerHealthManagerBase AIHealth { get; set; }
        public override float CachedTargetDistance { get; set; } = 0;
        public string DebugLine { get; set; }
        public bool IsCrouch { get; set; } = false;

        private Animator Anim;
        private Vector3 finalPosition;
        private float lastPathTime = 0;
        private AICoverSpot CurrentCover = null;
        private bool ForceCoverFire = false;
        private float CoverTime = 0;
        private Vector3 LastHitDirection;
        private int SwitchCoverTimes = 0;
        private float lookTime, lastHoldPositionTime = 0;
        private bool randomOnStartTake = false;
        private bool AllOrNothing = false;
        private GameMode m_GameMode;
        private float time, delta = 0;
        private Transform m_Transform;
        private float nextEnemiesCheck = 0;
        private bool isGameStarted = false;
        private Vector3 targetDirection = Vector3.zero;
        private RaycastHit obsRay;
        private float lastDestinationTime = 0;
        private float velocityMagnitude = 0;
        private bool forceUpdateRotation = false;
        private Vector3 localRotation = Vector3.zero;
        private int[] animationHash = new int[] { 0 };
        private bool wasTargetInSight = false;
        private int precisionRate = 4;
        private List<Transform> availableTargets = new List<Transform>();
        private Transform headBoneReference;
        public bool isMaster = false;
        private float lastCrouchTime = 0;

        protected virtual void Awake()
        {
            m_Transform = transform;
            NetworkCallbacks.PlayerEnteredRoom += OnPhotonPlayerConnected;
            Agent = References.Agent;
            if (Agent != null)
            {
                Agent.autoTraverseOffMeshLink = true;
                Agent.autoRepath = true;
                Agent.radius = 0.5f;
                Agent.height = 2.0f;
            }
            AIHealth = References.shooterHealth;
            AIWeapon = References.shooterWeapon;
            Anim = References.PlayerAnimator;
            ObstacleBetweenTarget = false;
            m_GameMode = GetGameMode;
            Agent.updateRotation = false;
            animationHash[0] = Animator.StringToHash("Crouch");
            AIManager.SetBotGameState(this, BotMatchState.Playing);
            headBoneReference = References.aiAnimation.GetHumanBone(HumanBodyBones.Head);
        }
        public override void Init()
        {
            isMaster = NetworkWrapper.IsMasterClient;
            isGameStarted = MatchTimeManager.Instance.TimeState == RoomTimeState.Started;
            References.shooterNetwork.CheckNamePlate();
            References.Agent.enabled = isMaster;
        }
        private float _slowTickTimer;
        protected virtual void Update()
        {
            if ((_slowTickTimer += Time.deltaTime) >= 0.5f) { _slowTickTimer = 0f; OnSlowUpdate(); }  
            time = Time.time;
            delta = Time.deltaTime;
            if (isDead) return;
            isNewDebug = true;
            if (!isGameStarted) return;
            if (Target != null && isMaster)
            {
                if (AgentState != AIBrainState.Covering)
                {
                    if (AgentState != AIBrainState.HoldingPosition)
                    {
                        TargetControl();
                    }
                    else
                    {
                        OnHoldingPosition();
                    }
                }
                else
                {
                    OnCovering();
                }
            }
            LookAtControl();
        }
        private void OnSlowUpdate()
        {
            if (isDead) return;
            if (MatchTimeManager.Instance.IsTimeUp() || !isGameStarted)
            {
                return;
            }
            velocityMagnitude = Agent.velocity.magnitude;
            if (isMaster)
            {
                if (!HasATarget)
                {
                    SetDebugState(-1, true);
                    SearchPlayers();
                    RandomPatrol(!isOneTeamMode);
                }
                else
                {
                    CheckEnemiesDistances();
                    CheckVision();
                }
            }
            FootStep();
        }
        private void OnAgentStateChanged(AIBrainState from, AIBrainState to)
        {
        }
        private void OnTargetChanged(Transform from, Transform to)
        {
        }
        private void OnTargetLineOfSightChanged(bool from, bool to)
        {
            if (from == true)
            {
                if (HasATarget && TargetDistance > 5)
                    Invoke(nameof(CorrectLookAt), 3);
            }
            else
            {
                if (AgentState == AIBrainState.Following)
                    CancelInvoke(nameof(CorrectLookAt));
            }
        }
        private Vector3 GetPositionAround(Vector3 positionReference, float radius)
        {
            var v = Random.insideUnitSphere * radius;
            v.y = 0;
            v += positionReference;
            return v;
        }
        public Transform GetNearestPlayer()
        {
            if (availableTargets.Count > 0)
            {
                Transform t = null;
                float d = 1000;
                for (int i = 0; i < availableTargets.Count; i++)
                {
                    if (availableTargets[i] == null || availableTargets[i].name.Contains("(die)")) continue;
                    float dis = CommonUtil.Distance(m_Transform.localPosition, availableTargets[i].position);
                    if (dis < d)
                    {
                        d = dis;
                        t = availableTargets[i];
                    }
                }
                return t;
            }
            else { return null; }
        }
        public Transform GetTargetOnRange()
        {
            Transform t = null;
            if (availableTargets.Count <= 0) return t;
            List<Transform> inRange = new List<Transform>();
            float distance;
            for (int i = 0; i < availableTargets.Count; i++)
            {
                t = availableTargets[i];
                if (t == null || t.name.Contains("(die)")) continue;
                distance = CommonUtil.Distance(m_Transform.localPosition, t.position);
                if (distance < soldierSettings.mediumRange)
                {
                    inRange.Add(t);
                }
            }
            if (inRange.Count > 0) t = inRange[Random.Range(0, inRange.Count)];
            else t = null;
            return t;
        }
        private GamePlayer m_GameActor;
        public GamePlayer BotGameActor
        {
            get
            {
                if (m_GameActor == null) { m_GameActor = GameController.Instance.GetGamePlayer(AIName); }
                return m_GameActor;
            }
        }
        bool isNewDebug = false;
        public void SetDebugState(int stateID, bool initial = false)
        {
            if (!DebugStates) return;
            if (initial && isNewDebug)
            {
                DebugLine = $"{stateID}"; isNewDebug = true; return;
            }
            DebugLine += $"&{stateID}";
        }
        public bool Probability(float probability) { return Random.value <= probability; }
        public bool ForceFollowAtHalfHealth => AIHealth.GetHealth() < 50 && behaviorSettings.forceFollowAtHalfHealth;
        public float TargetDistance { get { return CommonUtil.Distance(m_Transform.position, TargetPosition); } }
        public bool HasATarget { get => Target != null; }
        private bool CanCover(float inTimePassed) { return ((time - CoverTime) >= inTimePassed); }
    #if UNITY_EDITOR
        private void OnDrawGizmos()
        {
            if (isDead) return;
            if (Agent != null)
            {
                Gizmos.color = Color.red;
                Gizmos.DrawWireSphere(Agent.destination, 0.3f);
                Gizmos.DrawLine(m_Transform.localPosition, Agent.destination);
                if (Agent.path != null && Agent.path.corners != null)
                {
                    Gizmos.color = Color.yellow;
                    for (int i = 0; i < Agent.path.corners.Length; i++)
                    {
                        if (i == 0)
                        {
                            continue;
                        }
                        else if (i == 1)
                        {
                            Gizmos.DrawSphere(Agent.path.corners[i], 0.2f);
                        }
                        Gizmos.DrawLine(Agent.path.corners[i - 1], Agent.path.corners[i]);
                    }
                }
            }
            if (Target != null)
            {
                Gizmos.color = playerInFront && !ObstacleBetweenTarget ? Color.green : Color.cyan;
                Gizmos.DrawLine(m_Transform.localPosition, TargetPosition);
            }
            if (m_Transform == null) return;
            Gizmos.color = Color.magenta;
            Gizmos.DrawLine(m_Transform.localPosition, LookAtPosition);
            Gizmos.DrawWireCube(LookAtPosition, Vector3.one * 0.3f);
        }
        private void OnDrawGizmosSelected()
        {
            if (!DebugStates || soldierSettings == null) return;
            if (m_Transform == null) { m_Transform = transform; }
            Gizmos.color = Color.yellow;
            CommonUtil.DrawWireArc(m_Transform.position, soldierSettings.limitRange, 360, 12, Quaternion.identity);
            Gizmos.color = Color.white;
            CommonUtil.DrawWireArc(m_Transform.position, soldierSettings.farRange, 360, 12, Quaternion.identity);
            Gizmos.color = Color.yellow;
            CommonUtil.DrawWireArc(m_Transform.position, soldierSettings.mediumRange, 360, 12, Quaternion.identity);
            Gizmos.color = Color.white;
            CommonUtil.DrawWireArc(m_Transform.position, soldierSettings.closeRange, 360, 12, Quaternion.identity);
        }
    #endif

        private void OnEvt_onLocalPlayerSpawn_OnLocalSpawn(LocalPlayerSpawnedEvent e) => OnLocalSpawn();
        private void OnEvt_onMatchStart_OnMatchStart(MatchStartedEvent e) => OnMatchStart();
        private void OnEvt_onMatchStateChanged_OnMatchStateChange(MatchStateChangedEvent e) => OnMatchStateChange(e.State);
    }
}
