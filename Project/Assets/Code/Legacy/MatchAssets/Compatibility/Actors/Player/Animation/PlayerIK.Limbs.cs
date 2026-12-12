using UnityEngine;
using Resonance.Foundation;
using Resonance.Multiplayer;
namespace Resonance.Actors
{
    public partial class PlayerIK
    {
        void ArmsIK()
        {
            float weight = (inPointMode) ? 1 : 0;
            float lweight = (PlayerSync.FPState != PlayerFPState.Running && PlayerSync.FPState != PlayerFPState.Reloading) ? 1 : 0;
            rightArmIKRotationWeight = Mathf.Lerp(rightArmIKRotationWeight, lweight, deltaTime * 6);
            leftArmIkWight = Mathf.Lerp(leftArmIkWight, weight, deltaTime * 6);

            animator.SetIKRotation(AvatarIKGoal.LeftHand, m_leftArmRef.rotation);
            animator.SetIKPosition(AvatarIKGoal.LeftHand, m_leftArmRef.position);

            if (rightArmIKRotationWeight > 0)
            {
                Quaternion lookAt = Quaternion.LookRotation(targetPosition - rightUpperArm.position);
                lookAt *= Quaternion.Euler(HandOffset);
                animator.SetIKRotation(AvatarIKGoal.RightHand, lookAt);
            }

            float rpw = (PlayerSync.FPState == PlayerFPState.Aiming || PlayerSync.FPState == PlayerFPState.FireAiming) ? 0.5f : 0;
            rightArmIKPositionWeight = Mathf.Lerp(rightArmIKPositionWeight, rpw, deltaTime * 7);
    #if UNITY_EDITOR
            if (!Application.isPlaying)
            {
                if (editor_previewMode == 1) rightArmIKPositionWeight = editor_weight;
            }
    #endif
            Vector3 relativeAimPosition = m_headTransform.TransformPoint(AimSightPosition);
            animator.SetIKPosition(AvatarIKGoal.RightHand, relativeAimPosition);

            animator.SetIKRotationWeight(AvatarIKGoal.RightHand, rightArmIKRotationWeight);
            animator.SetIKPositionWeight(AvatarIKGoal.RightHand, rightArmIKPositionWeight);

            animator.SetIKPositionWeight(AvatarIKGoal.LeftHand, leftArmIkWight);
            animator.SetIKRotationWeight(AvatarIKGoal.LeftHand, leftArmIkWight);
        }
        void LegsIK()
        {
            Vector3 leftPosition = LeftFeed.position;
            Vector3 rightPosition = RightFeed.position;
            Vector3 upStart = Vector3.up * FootHeight;
            float detectionRange = FootHeight * 2;

            if (Physics.Raycast(leftPosition + upStart, Vector3.down, out footRaycast, detectionRange, FootLayers))
            {
                leftPosition.y = footRaycast.point.y + TerrainOffset;

                footIKRotation = Quaternion.LookRotation(Vector3.ProjectOnPlane(transform.forward, footRaycast.normal), footRaycast.normal);
                footIKRotation *= Quaternion.Euler(leftFeetRotationOffset);

                animator.SetIKPosition(AvatarIKGoal.LeftFoot, leftPosition);
                animator.SetIKRotation(AvatarIKGoal.LeftFoot, footIKRotation);

                animator.SetIKHintPosition(AvatarIKHint.LeftKnee, transform.TransformPoint(leftKneeTarget));

                lFootIKWeight = Mathf.Lerp(lFootIKWeight, 1, deltaTime * 10);
            }
            else
            {
                lFootIKWeight = Mathf.Lerp(lFootIKWeight, 0, deltaTime * 4);
            }

            if (Physics.Raycast(rightPosition + upStart, Vector3.down, out footRaycast, detectionRange, FootLayers))
            {
                rightPosition.y = footRaycast.point.y + TerrainOffset;

                footIKRotation = Quaternion.LookRotation(Vector3.ProjectOnPlane(transform.forward, footRaycast.normal), footRaycast.normal);
                footIKRotation *= Quaternion.Euler(rightFeetRotationOffset);

                animator.SetIKPosition(AvatarIKGoal.RightFoot, rightPosition);
                animator.SetIKRotation(AvatarIKGoal.RightFoot, footIKRotation);

                animator.SetIKHintPosition(AvatarIKHint.RightKnee, transform.TransformPoint(rightKneeTarget));

                rFootIKWeight = Mathf.Lerp(rFootIKWeight, 1, deltaTime * 10);
            }
            else
            {
                rFootIKWeight = Mathf.Lerp(rFootIKWeight, 0, deltaTime * 0);
            }

            animator.SetIKPositionWeight(AvatarIKGoal.LeftFoot, lFootIKWeight);
            animator.SetIKRotationWeight(AvatarIKGoal.LeftFoot, lFootIKWeight);
            animator.SetIKHintPositionWeight(AvatarIKHint.LeftKnee, lFootIKWeight);
            animator.SetIKPositionWeight(AvatarIKGoal.RightFoot, rFootIKWeight);
            animator.SetIKRotationWeight(AvatarIKGoal.RightFoot, rFootIKWeight);
            animator.SetIKHintPositionWeight(AvatarIKHint.RightKnee, rFootIKWeight);
        }
    }
}
