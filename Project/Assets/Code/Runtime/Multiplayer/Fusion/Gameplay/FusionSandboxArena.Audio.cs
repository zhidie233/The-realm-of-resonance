using Fusion;
using Resonance.Core;
using UnityEngine;

namespace Resonance.Multiplayer.Fusion
{
    public sealed partial class FusionSandboxArena
    {
        [SerializeField] private FootstepSet footsteps;
        [SerializeField] private AudioClip jumpAudio;
        [SerializeField] private AudioClip landAudio;
        [SerializeField] private AudioClip slideAudio;
        [SerializeField] private AudioClip[] hitAudio;
        [SerializeField] private AudioClip[] injuryAudio;
        [SerializeField] private AudioClip hitConfirmationAudio;
        [SerializeField] private AudioClip supplyAudio;
        internal AudioClip JumpAudio => jumpAudio;
        internal AudioClip LandAudio => landAudio;
        internal AudioClip SlideAudio => slideAudio;
        internal AudioClip HitConfirmationAudio => hitConfirmationAudio;
        internal bool RemoteFootsteps => matchRuntime.SyncRemoteFootsteps;
        internal float FootstepPitch => Random.Range(footsteps.pitchRange.x, footsteps.pitchRange.y);

        internal AudioClip SupplyAudio => supplyAudio;

        internal AudioClip InjuryAudio(bool fall)
        {
            var clips = fall ? injuryAudio : hitAudio;
            return clips.Length == 0 ? null : clips[Random.Range(0, clips.Length)];
        }

        internal AudioClip SurfaceStepAudio(Vector3 center)
        {
            if (!Runner.GetPhysicsScene().Raycast(center, Vector3.down, out var surface, 5f,
                WorldCollision, QueryTriggerInteraction.Ignore)) return null;
            return footsteps.GetGroupFor(surface.collider.tag).GetRandomClip();
        }
    }
}
