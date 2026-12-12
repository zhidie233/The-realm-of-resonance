using UnityEngine;
namespace Resonance.Core
{

    public class PooledInstanceDisabler : MonoBehaviour
    {

        public bool Pooled = true;
        public float lifeTime = 5.0f;
        internal Transform PoolOwner { get; set; }

    	void OnEnable()
        {
            Invoke(nameof(Disable), lifeTime);
        }

        private void OnDisable()
        {
            CancelInvoke();
        }

        void Disable()
        {
            if (Pooled && PoolOwner != null)
            {
                transform.SetParent(PoolOwner);
                gameObject.SetActive(false);
            }
            else
            {
                Destroy(gameObject);
            }
        }
    }
}
