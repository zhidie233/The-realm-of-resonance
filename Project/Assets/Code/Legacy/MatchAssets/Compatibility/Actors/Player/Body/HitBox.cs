using UnityEngine;
using Resonance.Core;
namespace Resonance.Actors
{

    public class HitBox : MonoBehaviour, IGameDamageable
    {   
        public HitBoxInfo hitBoxInfo;
        public HitBoxManager hitBoxManager;

        public void ReceiveDamage(DamageInfo damageData)
        {
            damageData.Damage = Mathf.FloorToInt(damageData.Damage * hitBoxInfo.DamageMultiplier);
            damageData.isHeadShot = hitBoxInfo.Bone == HumanBodyBones.Head;

            hitBoxManager?.OnHit(damageData, this);
        }
    }
}
