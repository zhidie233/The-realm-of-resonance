using UnityEngine;
using System.Collections.Generic;
using Resonance.Foundation;
using Resonance.Core;
using Resonance.Multiplayer;
namespace Resonance.Actors
{

    public class PlayerRagdoll : MonoBehaviour
    {
        public struct RagdollInfo
        {
            public Vector3 ForcePosition;
            public Vector3 Velocity;
            public bool IsFromExplosion;
            public bool AutoDestroy;
            public Transform RightHandChild;
        }

        [GameToggle] public bool ApplyVelocityToRagdoll = true;
        public PlayerRig playerReferences;
        public Transform RightHand;
        public Transform PelvisBone;
        public Collider[] playerColliders;
        public List<Rigidbody> rigidbodies = new List<Rigidbody>();

        private Collider[] allPlayerCollider;

        void Awake()
        {
            if (rigidbodies.Count > 0)
            {
                SetKinematic();
            }
        }
        public void SetLocalRagdoll(RagdollInfo info)
        {
            if (RightHand != null && info.RightHandChild != null)
            {
                Vector3 RootPos = info.RightHandChild.localPosition;
                info.RightHandChild.parent = RightHand;
                info.RightHandChild.localPosition = RootPos;
            }
            Ragdolled(info);
        }
        public void SetKinematic(bool kinematic = true)
        {
            if (rigidbodies == null || rigidbodies.Count <= 0)
                return;

            foreach (Rigidbody r in rigidbodies)
            {
                if (r == null) continue;
                r.isKinematic = kinematic;
            }
        }
        public void Ragdolled(RagdollInfo info)
        {
            gameObject.SetActive(true);
            if (!info.AutoDestroy)
            {
                playerReferences.PlayerAnimator.speed = 5;
                playerReferences.playerAnimations.UpdateAnimatorParameters();
                for (int i = 0; i < 4; i++)
                    playerReferences.PlayerAnimator.Update(1);
            }
            Destroy(playerReferences.playerAnimations);
            this.transform.parent = null;

            playerReferences.PlayerAnimator.enabled = false;
            SetActiveRagdollPhysics(true);
            foreach (Rigidbody r in rigidbodies)
            {
                if (r == null) continue;

                r.isKinematic = false;
                r.useGravity = true;
                if (ApplyVelocityToRagdoll)
                {
                    r.velocity = info.AutoDestroy ? playerReferences.PlayerAnimator.velocity : info.Velocity;
                }
                if (info.IsFromExplosion)
                {
                    r.AddExplosionForce(875, info.ForcePosition, 7);
                }
            }

            if (info.AutoDestroy) Destroy(gameObject, ProjectConfigRoot.Instance.respawnDelay);
        }
        public void IgnorePlayerCollider()
        {
            GameObject p = GameController.Instance.LocalPlayer;
            if (p == null) return;

            Collider Player = p.GetComponent<Collider>();
            if (Player != null)
            {
                for (int i = 0; i < playerColliders.Length; i++)
                {
                    var col = playerColliders[i];
                    if (col == null) continue;

                    Physics.IgnoreCollision(col, Player);
                }
            }
        }
        public void SetActiveRagdollPhysics(bool active)
        {
            for (int i = 0; i < playerColliders.Length; i++)
            {
                if (playerColliders[i] == null) continue;

                playerColliders[i].enabled = active;
            }
            foreach (var item in rigidbodies)
            {
                if (item == null) continue;

                item.isKinematic = !active;
            }
        }
        public void IgnoreColliders(Collider[] list, bool ignore)
        {
            if (allPlayerCollider == null || allPlayerCollider.Length <= 0)
            {
                allPlayerCollider = transform.GetComponentsInChildren<Collider>();
            }
            for (int e = 0; e < list.Length; e++)
            {
                if (list[e] == null) continue;

                for (int i = 0; i < allPlayerCollider.Length; i++)
                {
                    if (allPlayerCollider[i] != null)
                    {
                        Physics.IgnoreCollision(allPlayerCollider[i], list[e], ignore);
                    }
                }
            }
        }

        [ContextMenu("Setup")]
        public void SetUpHitBoxes()
        {   
            GetRigidbodies();
            GetRequireBones();
        }

        void GetRigidbodies()
        {
            rigidbodies.Clear();
            rigidbodies.AddRange(transform.GetComponentsInChildren<Rigidbody>());
            playerColliders = transform.GetComponentsInChildren<Collider>();
        }

        public void GetRequireBones()
        {
            RightHand = playerReferences.PlayerAnimator.GetBoneTransform(HumanBodyBones.RightHand);
            PelvisBone = playerReferences.PlayerAnimator.GetBoneTransform(HumanBodyBones.Hips);
        }
    }
}
