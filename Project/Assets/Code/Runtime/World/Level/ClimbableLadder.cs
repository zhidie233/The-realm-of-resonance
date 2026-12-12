using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif
using Resonance.Foundation;
namespace Resonance.World
{

    public class ClimbableLadder : MonoBehaviour
    {

        public enum LadderStatus
        {
            None,
            Attaching,
            Climbing,
            Detaching,
        }

        [GameToggle] public bool hideWeapons = true;
        [Tooltip("攀爬位置相对梯子变换的偏移（x、z）")]
        public Vector3 climbOffset;
        [Tooltip("攀爬时玩家的朝向，由黄色箭头 Gizmo 指示")]
        public Vector3 lookDirection = new Vector3(0, -1, 0);

        [Header("References")]
        [SerializeField] private BoxCollider TopCollider = null;
        [SerializeField] private BoxCollider BottomCollider = null;

        public LadderStatus Status
        {
            get;
            set;
        } = LadderStatus.None;

        public bool Exiting
        {
            get;
            set;
        } = false;

        private float LastTime = 0;
        private Vector3 topLimit, bottomLimit;
        const float BOUND_OFFSET = 0.1f;

        public void SetUpBounds(float playerHeight)
        {
            Vector3 offset = GetClimbingOffset();
            offset.y = 0;
            bottomLimit = BottomCollider.transform.position + offset;
            float relativeDis = MathHelpers.Distance(bottomLimit, TopCollider.transform.position) - playerHeight * 0.5f;
            topLimit = bottomLimit + transform.forward * relativeDis;

            Status = LadderStatus.Attaching;
        }

        public void WatchLimits(Vector3 playerPosition)
        {
            if (Status == LadderStatus.Climbing && (playerPosition.y > topLimit.y || playerPosition.y < bottomLimit.y))
                Status = LadderStatus.Detaching;
        }

        public Vector3 GetAttachPosition(Collider trigger, float playerHeight)
        {
            Vector3 basePos = BottomCollider.transform.position;
            float offset = BOUND_OFFSET;
            if (IsTopTrigger(trigger))
            {
                float relativeDis = MathHelpers.Distance(basePos, TopCollider.transform.position) - (playerHeight * 0.75f);
                basePos = basePos + transform.forward * relativeDis;
                offset = -0.55f;
            }

            basePos = basePos - GetClimbingOffset();
            basePos.y += offset;
            attpos = basePos;
            return basePos;
        }
        Vector3 attpos;
        public Vector3 GetNearestExitPosition(Transform player)
        {
            Vector3 playerPos = player.position;
            float topDis = MathHelpers.Distance(playerPos, TopCollider.transform.position);
            float bottomDis = MathHelpers.Distance(playerPos, BottomCollider.transform.position);

            if (topDis < bottomDis) return TopCollider.transform.position;

            return BottomCollider.transform.position;
        }

        public Vector3 GetLookDirection()
        {
            return transform.TransformDirection(lookDirection);
        }

        public void JumpOut()
        {
            LastTime = Time.time;
            Status = LadderStatus.None;
            Exiting = false;
        }

        private Vector3 GetClimbingOffset() => transform.InverseTransformDirection(climbOffset);

        public bool IsBottomTrigger(Collider col) => BottomCollider == col;
        public bool IsTopTrigger(Collider col) => TopCollider == col;

        public bool CanUse
        {
            get
            {
                return ((Time.time - LastTime) > 1.5f);
            }
        }

        private void OnDrawGizmos()
        {                     
            var matrix = Gizmos.matrix;
            Gizmos.color = Color.yellow;
            if (BottomCollider != null)
            {
                 Gizmos.matrix = BottomCollider.transform.localToWorldMatrix;
                 Gizmos.DrawWireCube(BottomCollider.center, BottomCollider.size);

                 Gizmos.color = Color.red;

                 Gizmos.matrix = matrix;
    #if UNITY_EDITOR
                Handles.color = Color.red;
                Handles.RectangleHandleCap(0, BottomCollider.transform.position, transform.rotation, 0.2f, EventType.Repaint);
                Handles.color = Color.white;
    #endif
            }
            Gizmos.DrawCube(attpos, Vector3.one * 0.2f);
            Gizmos.color = Color.yellow;
            if (TopCollider != null)
            {
                Gizmos.matrix = TopCollider.transform.localToWorldMatrix;
                Gizmos.DrawWireCube(TopCollider.center, TopCollider.size);

                Gizmos.color = Color.red;

                Gizmos.matrix = matrix;

    #if UNITY_EDITOR
                Handles.color = Color.red;
                Handles.RectangleHandleCap(0, TopCollider.transform.position, transform.rotation, 0.2f, EventType.Repaint);
                Handles.color = Color.white;
    #endif
            }
        }

        private void OnDrawGizmosSelected()
        {
            if (TopCollider == null || BottomCollider == null) return;

            Gizmos.color = Color.yellow;

            Vector3 bottomPos = BottomCollider.transform.position;
            bottomPos -= GetClimbingOffset();
            float relativeDis = (MathHelpers.Distance(bottomPos, TopCollider.transform.position) - 1.5f);
            Vector3 upDir = transform.forward * relativeDis;
            Gizmos.DrawRay(bottomPos, upDir);

            Vector3 upPos = bottomPos + upDir;
            Vector3 middle = Vector3.Lerp(bottomPos, upPos, 0.5f);

    #if UNITY_EDITOR
            Handles.color = Color.yellow;
            Handles.ArrowHandleCap(0, middle, Quaternion.LookRotation(transform.TransformDirection(lookDirection)), 1, EventType.Repaint);
            Handles.color = Color.white;
    #endif

            Gizmos.color = Color.white;
        }
    }
}
