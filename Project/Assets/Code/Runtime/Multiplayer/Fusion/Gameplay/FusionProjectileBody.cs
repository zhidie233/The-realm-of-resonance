using UnityEngine;

namespace Resonance.Multiplayer.Fusion
{
    internal sealed class FusionProjectileBody : MonoBehaviour
    {
        internal Rigidbody Body { get; private set; }
        internal bool Launched { get; private set; }
        internal bool HasContact { get; private set; }
        internal ContactPoint Contact { get; private set; }
        private Vector3 initialVelocity;
        private Collider shooter;
        private bool explodeOnContact;
        private bool ignoreProjectiles;

        internal void Bind(Rigidbody body, Vector3 velocity, Collider owner, bool onContact, bool ignoreProjectiles)
        {
            Body = body;
            initialVelocity = velocity;
            shooter = owner;
            explodeOnContact = onContact;
            this.ignoreProjectiles = ignoreProjectiles;
        }

        private void Start()
        {
            if (shooter != null)
                Physics.IgnoreCollision(GetComponent<Collider>(), shooter);
            Body.velocity = initialVelocity;
            Launched = true;
        }

        private void OnCollisionEnter(Collision collision)
        {
            if (!explodeOnContact || HasContact || collision.collider == shooter ||
                (ignoreProjectiles && collision.collider.CompareTag("Projectile"))) return;
            Contact = collision.GetContact(0);
            HasContact = true;
        }
    }
}
