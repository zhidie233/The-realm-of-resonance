using Fusion;
using Resonance.Domain.Actors;
using UnityEngine;

namespace Resonance.Multiplayer.Fusion
{
    public sealed partial class FusionSandboxActor
    {
        [Networked] public int ConfirmedHits { get; private set; }
        [Networked] private NetworkBool LastHealthHitWasFall { get; set; }
        [Networked] private int SupplyPickups { get; set; }
        [Networked] private Vector3 LastSupplyPosition { get; set; }
        private AudioSource actionSource;
        private AudioSource movementSource;
        private AudioSource footstepSource;
        private bool soundStateReady;
        private LocomotionMode previousSoundMode;
        private Vector3 previousSoundPosition;
        private float stepDistance;
        private bool wasAlive;
        private int observedHealthHits;
        private int observedHits;
        private int observedPickups;

        internal void RecordHitSound() => ConfirmedHits++;

        private void InitializeAudio()
        {
            actionSource = gameObject.AddComponent<AudioSource>();
            actionSource.playOnAwake = false;

            movementSource = gameObject.AddComponent<AudioSource>();
            movementSource.playOnAwake = false;

            footstepSource = gameObject.AddComponent<AudioSource>();
            footstepSource.playOnAwake = false;
            footstepSource.spatialBlend = 1f;
            footstepSource.spatialize = true;
            footstepSource.rolloffMode = AudioRolloffMode.Linear;
            footstepSource.minDistance = 3.75f;
            footstepSource.maxDistance = 75f;
        }

        private void PlayActorAudio(AudioClip clip)
        {
            if (clip != null) actionSource.PlayOneShot(clip);
        }

        private void RenderActorAudio()
        {
            var position = transform.position;
            var mode = MovementMode;
            bool alive = Health > 0;
            if (soundStateReady)
            {
                if (!IsBot && observedHealthHits != HealthHits)
                {
                    var clip = Arena.InjuryAudio(LastHealthHitWasFall);
                    if (clip != null) AudioSource.PlayClipAtPoint(clip, position, 1f);
                }
                if (HasInputAuthority && observedHits != ConfirmedHits)
                    PlayActorAudio(Arena.HitConfirmationAudio);
                if (HasInputAuthority && observedPickups != SupplyPickups)
                    AudioSource.PlayClipAtPoint(Arena.SupplyAudio, LastSupplyPosition, 1f);

                if (alive && wasAlive && (HasInputAuthority || Arena.RemoteFootsteps))
                    PlayMovementAudio(mode, position - previousSoundPosition);
                else
                    stepDistance = 0;
            }

            soundStateReady = true;
            previousSoundMode = mode;
            previousSoundPosition = position;
            wasAlive = alive;
            observedHealthHits = HealthHits;
            observedHits = ConfirmedHits;
            observedPickups = SupplyPickups;
        }

        private void PlayMovementAudio(LocomotionMode mode, Vector3 displacement)
        {
            if (displacement.sqrMagnitude > 9f)
            {
                stepDistance = 0;
                return;
            }

            if (HasInputAuthority)
            {
                bool wasAirborne = IsAirborne(previousSoundMode);
                bool airborne = IsAirborne(mode);
                if (mode == LocomotionMode.Slide && previousSoundMode != LocomotionMode.Slide)
                    PlayMovementClip(Arena.SlideAudio, 0.7f);
                else if (airborne && !wasAirborne && displacement.y > 0.01f)
                    PlayMovementClip(Arena.JumpAudio, 1f);
                else if (wasAirborne && !airborne && mode != LocomotionMode.Ladder)
                    PlayMovementClip(Arena.LandAudio, 1f);
            }

            if (mode != LocomotionMode.Grounded && mode != LocomotionMode.Crouch)
            {
                stepDistance = 0;
                return;
            }
            float distance = new Vector2(displacement.x, displacement.z).magnitude;
            if (distance < 0.005f) return;
            stepDistance += distance;
            float speed = distance / Mathf.Max(0.001f, Time.deltaTime);
            float interval = mode == LocomotionMode.Crouch ? 0.54f :
                speed > Arena.Movement.walk * 1.15f ? 0.34f : 0.44f;
            if (stepDistance < Mathf.Max(0.65f, speed * interval)) return;
            stepDistance = 0;
            var step = Arena.SurfaceStepAudio(transform.position);
            if (step == null) return;
            footstepSource.clip = step;
            footstepSource.pitch = Arena.FootstepPitch;
            footstepSource.volume = mode == LocomotionMode.Crouch || IsStealth ? 0.03f : 0.3f;
            footstepSource.Play();
        }

        private void PlayMovementClip(AudioClip clip, float volume)
        {
            movementSource.clip = clip;
            movementSource.volume = volume;
            movementSource.Play();
        }

        private static bool IsAirborne(LocomotionMode mode) =>
            mode == LocomotionMode.Airborne || mode == LocomotionMode.LowGravity;
    }
}
