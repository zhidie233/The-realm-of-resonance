using UnityEngine;
using Resonance.Foundation;
using Resonance.Multiplayer;
namespace Resonance.Actors
{
    [ExecuteInEditMode]
    public partial class PlayerIK : MonoBehaviour
    {
        public bool ControlArmsWithIK
        {
            get;
            set;
        } = true;
        public BodyIKController CustomArmsIKHandler 
        { 
            get; 
            set; 
        } = null;

        public Transform Target;
        [Header("UPPER BODY")]
        [Range(0, 1)] public float Weight;
        [Range(0, 1)] public float Body;
        [Range(0, 1)] public float Head;
        [Range(0, 1)] public float Eyes;
        [Range(0, 1)] public float Clamp;
        [Range(1, 20)] public float Lerp = 8;

        public Vector3 HandOffset;
        public Vector3 AimSightPosition = new Vector3(0.02f, 0.19f, 0.02f);

        [Header("FOOT IK")]
        [GameToggle] public bool useFootPlacement = true;
        public LayerMask FootLayers;
        [Range(0.1f, 1)] public float FootHeight = 0.43f;
        [Range(-0.5f, 0.5f)] public float TerrainOffset = 0.13f;
        public Vector3 leftKneeTarget, rightKneeTarget;
        public Vector3 leftFeetRotationOffset, rightFeetRotationOffset;
        [GameToggle] public bool debugFootGizmos = true;

        public bool IsCustomHeadTarget { get; set; } = false;

        private Transform RightFeed;
        private Transform LeftFeed;
        private float lFootIKWeight, rFootIKWeight = 0;
        private Animator animator;
        private Vector3 targetPosition;
        private float rightArmIKRotationWeight = 1;
        private float leftArmIkWight = 1;
        private float rightArmIKPositionWeight = 0;
        private Transform m_headTransform, rightUpperArm;
        private PlayerAnimations PlayerAnimation;
        private float deltaTime = 0;
        private Transform m_headTarget;
        private Transform m_leftArmRef;
        private Transform oldLHTarget;
        private RaycastHit footRaycast;
        private Quaternion footIKRotation = Quaternion.identity;
        [HideInInspector] public int editor_previewMode = 0;
        [HideInInspector] public float editor_weight = 1;

        protected virtual void Awake()
        {
            Init();
        }

        public void Init()
        {
            if (playerReferences == null) return;

            PlayerAnimation = playerReferences.playerAnimations;
            animator = playerReferences.PlayerAnimator;
            m_leftArmRef = playerReferences.leftArmTarget.transform;
            if (HeadLookTarget == null) HeadLookTarget = Target;

            m_headTransform = animator.GetBoneTransform(HumanBodyBones.Head);
            rightUpperArm = animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
            if (useFootPlacement)
            {
                LeftFeed = animator.GetBoneTransform(HumanBodyBones.LeftFoot);
                RightFeed = animator.GetBoneTransform(HumanBodyBones.RightFoot);
            }

            editor_previewMode = 0;
            editor_weight = 0;
        }
        void OnAnimatorIK(int layer)
        {
            if (HeadLookTarget == null || animator == null)
                return;

            deltaTime = Time.deltaTime;

            if (layer == 0) BottomBody();
            else if (layer == 1) UpperBody();
        }
        void BottomBody()
        {
            animator.SetLookAtWeight(Weight, Body, Head, Eyes, Clamp);
            targetPosition = Vector3.Slerp(targetPosition, HeadLookTarget.position, deltaTime * 8);
            animator.SetLookAtPosition(targetPosition);

            if (useFootPlacement && (PlayerAnimation.IsGrounded && PlayerAnimation.LocalVelocity.magnitude <= 0.1f) || editor_previewMode == 1)
            {
                LegsIK();
            }
            else
            {
                animator.SetIKPositionWeight(AvatarIKGoal.LeftFoot, 0);
                animator.SetIKRotationWeight(AvatarIKGoal.LeftFoot, 0);
                animator.SetIKPositionWeight(AvatarIKGoal.RightFoot, 0);
                animator.SetIKRotationWeight(AvatarIKGoal.RightFoot, 0);
            }
        }
        void UpperBody()
        {
            if (CustomArmsIKHandler != null)
            {
                CustomArmsIKHandler.OnUpdate();
            }
            else if (LeftHandTarget != null && ControlArmsWithIK)
            {
                ArmsIK();
            }
            else
            {
                ResetWeightIK();
            }
        }
        void ResetWeightIK()
        {
            leftArmIkWight = 0;
            rightArmIKRotationWeight = 0;
            animator.SetIKPositionWeight(AvatarIKGoal.RightHand, 0.0f);
            animator.SetIKPositionWeight(AvatarIKGoal.LeftHand, 0.0f);
            animator.SetIKRotationWeight(AvatarIKGoal.RightHand, 0);
            animator.SetIKRotationWeight(AvatarIKGoal.LeftHand, 0);
        }

        public Transform HeadLookTarget
        {
            get
            {
                if (m_headTarget == null)
                {
                    m_headTarget = Target;
                    IsCustomHeadTarget = false;
                }
                return m_headTarget;
            }
            set
            {
                if (value == null)
                {
                    m_headTarget = Target;
                    IsCustomHeadTarget = false;
                }
                else
                {
                    m_headTarget = value;
                    IsCustomHeadTarget = true;
                }
            }
        }
        private bool inPointMode
        {
            get
            {
                return (PlayerSync.FPState != PlayerFPState.Running && PlayerSync.FPState != PlayerFPState.Reloading);
            }
        }

        private Transform LeftHandTarget
        {
            get
            {
                if (Application.isPlaying)
                {
                    if (PlayerSync != null && PlayerSync.CurrentGun != null)
                    {
                        CompareLeftArmTarget(PlayerSync.CurrentGun.LeftHandPosition);
                        return PlayerSync.CurrentGun.LeftHandPosition;
                    }
                }
                else
                {
                    if (PlayerSync != null && playerReferences.playerAnimations != null && playerReferences.EditorSelectedGun)
                    {
                        if (m_leftArmRef == null) m_leftArmRef = playerReferences.leftArmTarget.transform;

                        CompareLeftArmTarget(playerReferences.EditorSelectedGun.LeftHandPosition);
                        return playerReferences.EditorSelectedGun.LeftHandPosition;
                    }
                }
                return null;
            }
        }

        private void CompareLeftArmTarget(Transform laTarget)
        {
            if (oldLHTarget != laTarget)
            {
                oldLHTarget = laTarget;
                while (playerReferences.leftArmTarget.sourceCount > 0)
                    playerReferences.leftArmTarget.RemoveSource(0);

                if (playerReferences.leftArmTarget != null && oldLHTarget != null)
                {
                    playerReferences.leftArmTarget.transform.position = oldLHTarget.position;
                    playerReferences.leftArmTarget.transform.rotation = oldLHTarget.rotation;
                    playerReferences.leftArmTarget.AddSource(new UnityEngine.Animations.ConstraintSource()
                    {
                        sourceTransform = oldLHTarget,
                        weight = 1
                    });
                }
            }
        }

    #if UNITY_EDITOR
        private void OnDrawGizmos()
        {
            if (animator == null) { animator = GetComponent<Animator>(); }
            if (m_headTransform == null) { m_headTransform = animator.GetBoneTransform(HumanBodyBones.Head); }
            if (m_headTransform != null)
            {
                Gizmos.color = Color.yellow;
                Vector3 hf = m_headTransform.TransformPoint(AimSightPosition);
                Gizmos.DrawLine(m_headTransform.position, hf);
                Gizmos.DrawSphere(hf, 0.015f);
            }
            FootGizmos();
        }

        void FootGizmos()
        {
            if (!debugFootGizmos) return;

            if (LeftFeed == null) LeftFeed = animator.GetBoneTransform(HumanBodyBones.LeftFoot);
            if (RightFeed == null) RightFeed = animator.GetBoneTransform(HumanBodyBones.RightFoot);

            Vector3 leftPosition = LeftFeed.position;
            Vector3 rightPosition = RightFeed.position;
            Vector3 upStart = Vector3.up * FootHeight;

            Gizmos.color = Color.red;

            Gizmos.DrawWireSphere(leftPosition, 0.1f);
            Gizmos.DrawWireSphere(rightPosition, 0.1f);

            Vector3 lStartLine = leftPosition + upStart;
            Vector3 rStartLine = rightPosition + upStart;
            float distance = FootHeight * 2;
            Vector3 lineDirection = Vector3.down * distance;

            Gizmos.DrawRay(lStartLine, lineDirection);
            Gizmos.DrawRay(rStartLine, lineDirection);

            Transform leftKnee = animator.GetBoneTransform(HumanBodyBones.LeftLowerLeg);
            if (leftKnee != null)
            {
                Vector3 hintPos = transform.TransformPoint(leftKneeTarget);
                UnityEditor.Handles.DrawDottedLine(leftKnee.position, hintPos, 3f);
                Gizmos.DrawWireSphere(hintPos, 0.07f);
            }

            leftKnee = animator.GetBoneTransform(HumanBodyBones.RightLowerLeg);
            if (leftKnee != null)
            {
                Vector3 hintPos = transform.TransformPoint(rightKneeTarget);
                UnityEditor.Handles.DrawDottedLine(leftKnee.position, hintPos, 3f);
                Gizmos.DrawWireSphere(hintPos, 0.07f);
            }
        }
    #endif

        private PlayerRig m_playerReferences;
        private PlayerRig playerReferences
        {
            get
            {
                if (m_playerReferences == null) m_playerReferences = transform.GetComponentInParent<PlayerRig>();
                return m_playerReferences;
            }
        }

        private PlayerNetworkHandler PlayerSync
        {
            get
            {
                if (playerReferences != null)
                    return playerReferences.playerNetwork;

                return null;
            }
        }
    }
}
