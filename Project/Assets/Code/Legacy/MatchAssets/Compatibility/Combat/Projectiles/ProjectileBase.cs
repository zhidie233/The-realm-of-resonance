using UnityEngine;
using Resonance.Core;
namespace Resonance.Combat
{
    public abstract class ProjectileBase : NetworkActorBehaviour
    {
        public abstract void InitProjectile(ShotData data);
    }
}
