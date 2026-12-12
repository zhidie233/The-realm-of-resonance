using System.Collections.Generic;
using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif
using Resonance.Foundation;
using Resonance.Core;
namespace Resonance.Actors
{

    public class HitBoxManager : MonoBehaviour
    {
        public List<HitBox> hitBoxes = new List<HitBox>();
        public bool managerPerSegments = true;
        public PlayerHealthManagerBase healthManager;
        public void OnHit(DamageInfo damageData, HitBox hitbox)
        {
            if(healthManager != null)
            healthManager.DoDamage(damageData);
        }
        public void SetupHitboxes(Animator animator)
        {
            hitBoxes.Clear();
            List<Collider> colliders = new List<Collider>();
            colliders.AddRange(transform.GetComponentsInChildren<Collider>());

            if (colliders.Count > 0)
            {
                CreateHitBox(HumanBodyBones.LeftUpperLeg, animator);
                CreateHitBox(HumanBodyBones.LeftLowerLeg, animator);
                CreateHitBox(HumanBodyBones.RightUpperLeg, animator);
                CreateHitBox(HumanBodyBones.RightLowerLeg, animator);
                CreateHitBox(HumanBodyBones.Spine, animator);
                CreateHitBox(HumanBodyBones.LeftUpperArm, animator);
                CreateHitBox(HumanBodyBones.LeftLowerArm, animator);
                CreateHitBox(HumanBodyBones.Head, animator);
                CreateHitBox(HumanBodyBones.RightUpperArm, animator);
                CreateHitBox(HumanBodyBones.RightLowerArm, animator);
            }
            else
            {
                Debug.LogWarning("该玩家尚未启用布娃娃。");
            }
        }

        void CreateHitBox(HumanBodyBones bone, Animator animator)
        {
            HitBoxInfo box = new HitBoxInfo();
            Collider col = animator.GetBoneTransform(bone).GetComponent<Collider>();
            if (col == null) { Debug.LogWarning("骨骼 " + bone + " 没有碰撞体。"); return; }

            col.gameObject.layer = LayerMask.NameToLayer("Player");
            col.gameObject.tag = RuntimeServices.HITBOX_TAG;
            box.Bone = bone;
            box.collider = col;
            if (bone == HumanBodyBones.Head) { box.DamageMultiplier = 5; }

            var bp = col.GetComponent<HitBox>();
            if (bp == null) { bp = col.gameObject.AddComponent<HitBox>(); }

            bp.hitBoxManager = this;
            bp.hitBoxInfo = box;
    #if UNITY_EDITOR
            EditorUtility.SetDirty(col);
            EditorUtility.SetDirty(col.gameObject);
    #endif
            hitBoxes.Add(bp);
        }
    }

}
