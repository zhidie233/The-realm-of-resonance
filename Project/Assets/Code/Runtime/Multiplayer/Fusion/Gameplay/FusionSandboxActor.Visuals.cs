using Fusion;
using Resonance.Domain.Actors;
using PlayerState = Resonance.Foundation.PlayerState;
using UnityEngine;

namespace Resonance.Multiplayer.Fusion
{
    public sealed partial class FusionSandboxActor
    {
        private static readonly int VerticalParameter = Animator.StringToHash("Vertical");
        private static readonly int HorizontalParameter = Animator.StringToHash("Horizontal");
        private static readonly int SpeedParameter = Animator.StringToHash("Speed");
        private static readonly int GroundedParameter = Animator.StringToHash("isGround");
        private static readonly int CrouchParameter = Animator.StringToHash("Crouch");
        private static readonly int BodyParameter = Animator.StringToHash("BodyState");

        private GameObject bodyModel;
        private FusionWeaponModels bodyWeapons;
        private Animator bodyAnimator;
        private Rigidbody[] bodyRigidbodies;
        private Collider[] bodyColliders;
        private bool bodyIsRagdoll;
        private MeshRenderer capsuleRenderer;
        private Vector3 bodyOffset;
        private Vector3 lastBodyPosition;
        private Vector3 bodyVelocity;
        internal Vector2 PlanarVelocity => new Vector2(bodyVelocity.x, bodyVelocity.z);
        private int visualTeam = -1;
        private Renderer[] bodyRenderers;
        private bool bodyHidden;
        private int ActorBodyIndex => Team == 3 ? 2 : Team == 2 ? 1 : 0;

        private void UpdateBody()
        {
            if (visualTeam != Team)
            {
                Destroy(bodyModel);
                bodyIsRagdoll = false;
                CreateBodyVisual();
            }
            if (bodyModel != null)
            {
                bodyModel.transform.localPosition = bodyOffset + Vector3.down * BodyHalfHeight;
                UpdateBodyHitboxes();
            }
        }

        public override void Render()
        {
            if (ArenaObject == null || !Arena.UsesMap) return;
            if (HasInputAuthority) Arena.RegisterLocalActor(this);
            UpdateBody();
            if (Runner.GameMode != GameMode.Server)
            {
                RenderWeaponPresentation();
                RenderActorAudio();
            }
            bool dead = Health == 0;
            bool visible = dead || !HasInputAuthority || !Arena.UsesFirstPersonCamera;
            if (capsuleRenderer != null) capsuleRenderer.enabled = bodyModel == null && visible;
            if (bodyModel == null) return;

            if (bodyHidden == visible)
            {
                bodyHidden = !visible;
                foreach (var renderer in bodyRenderers) renderer.forceRenderingOff = bodyHidden;
            }
            if (visible && bodyWeapons != null)
                bodyWeapons.Equip(WeaponsHiddenOnLadder || dead && runtime.DiscardWeaponOnDeath
                    ? -1 : CurrentWeapon?.PresentationId ?? -1);
            var displacement = transform.position - lastBodyPosition;
            lastBodyPosition = transform.position;
            if (dead != bodyIsRagdoll) SetBodyRagdoll(dead);
            if (dead) return;
            if (bodyAnimator == null || bodyAnimator.runtimeAnimatorController == null) return;

            var velocity = Time.deltaTime > 0 && displacement.sqrMagnitude < 9
                ? transform.InverseTransformDirection(displacement / Time.deltaTime)
                : Vector3.zero;
            bodyVelocity = Vector3.Lerp(bodyVelocity, velocity, Mathf.Clamp01(Time.deltaTime * 12));
            UpdateBodyAnimator();
        }

        private void CreateBodyVisual()
        {
            visualTeam = Team;
            capsuleRenderer = GetComponent<MeshRenderer>();
            lastBodyPosition = transform.position;
            var prefab = Arena.FindActorVisual(Team, runtime);
            if (prefab == null) return;

            bodyModel = Instantiate(prefab, transform, false);
            bodyHidden = false;
            bodyRenderers = bodyModel.GetComponentsInChildren<Renderer>(true);
            bodyOffset = bodyModel.transform.localPosition;
            bodyWeapons = bodyModel.GetComponent<FusionWeaponModels>();
            bodyAnimator = bodyModel.GetComponentInChildren<Animator>(true);
            bodyRigidbodies = bodyModel.GetComponentsInChildren<Rigidbody>(true);
            bodyColliders = bodyModel.GetComponentsInChildren<Collider>(true);
            BindBodyHitboxes(bodyModel);
            if (bodyAnimator == null) return;
            bodyAnimator.runtimeAnimatorController = Arena.FindActorAnimator(IsBot);
            bodyAnimator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            bodyAnimator.applyRootMotion = false;
            bodyAnimator.fireEvents = false;
        }

        private void SetBodyRagdoll(bool active)
        {
            bodyIsRagdoll = active;
            if (bodyAnimator != null) bodyAnimator.enabled = !active;

            foreach (var body in bodyRigidbodies)
            {
                if (active)
                {
                    body.isKinematic = false;
                    body.velocity = transform.TransformDirection(bodyVelocity);
                }
                else
                {
                    body.velocity = Vector3.zero;
                    body.isKinematic = true;
                }
            }

            var capsule = GetComponent<Collider>();
            foreach (var collider in bodyColliders)
            {
                collider.enabled = active;
                if (active && capsule != null) Physics.IgnoreCollision(collider, capsule);
            }

            if (!active && bodyAnimator != null) bodyAnimator.Rebind();
        }

        private void UpdateBodyAnimator()
        {
            float speed = PlanarVelocity.magnitude;
            float walk = Mathf.Max(0.1f, Arena.Movement.walk);
            var state = IsStealth && speed >= 0.15f ? PlayerState.Stealth : ResolveBodyState(MovementMode, speed, walk);
            bodyAnimator.SetFloat(VerticalParameter, Mathf.Clamp(bodyVelocity.z / walk, -1, 1));
            bodyAnimator.SetFloat(HorizontalParameter, Mathf.Clamp(bodyVelocity.x / walk, -1, 1));
            bodyAnimator.SetFloat(SpeedParameter, speed);
            bodyAnimator.SetBool(GroundedParameter, state != PlayerState.Jumping && state != PlayerState.Climbing);
            if (IsBot) bodyAnimator.SetBool(CrouchParameter, CrouchedBody);
            else bodyAnimator.SetInteger(BodyParameter, (int)state);
        }

        private static PlayerState ResolveBodyState(LocomotionMode mode, float speed, float walk) => mode switch
        {
            LocomotionMode.Ladder => PlayerState.Climbing,
            LocomotionMode.Crouch => PlayerState.Crouching,
            LocomotionMode.Slide => PlayerState.Sliding,
            LocomotionMode.Airborne or LocomotionMode.LowGravity => PlayerState.Jumping,
            _ when speed < 0.15f => PlayerState.Idle,
            _ when speed > walk * 1.2f => PlayerState.Running,
            _ => PlayerState.Walking,
        };
    }
}
