using DG.Tweening;
using Resonance.Core;
using Resonance.Foundation;
using Resonance.Multiplayer.Fusion;
using UnityEngine;

namespace Resonance.UI
{
    public sealed class FusionSpectatorCamera : MonoBehaviour
    {
        [SerializeField] private FusionSandboxArena arena;
        [SerializeField] private float cameraSensitivity;
        [SerializeField] private float climbSpeed;
        [SerializeField] private float normalMoveSpeed;
        [SerializeField] private float slowMoveFactor;
        [SerializeField] private float fastMoveFactor;

        private float yaw;
        private float pitch;
        private Vector3 authoredPosition;
        private Quaternion authoredRotation;
        private bool wasSpectating;
        private Tween resetPose;

        private void Awake()
        {
            authoredPosition = transform.localPosition;
            authoredRotation = transform.localRotation;
        }

        private void Update()
        {
            bool spectating = arena.LocalIsSpectator;
            if (spectating != wasSpectating)
            {
                wasSpectating = spectating;
                resetPose?.Kill();
                if (!spectating)
                {
                    resetPose = DOTween.Sequence()
                        .Append(transform.DOLocalMove(authoredPosition, 0.5f).SetEase(Ease.Linear))
                        .Join(transform.DOLocalRotateQuaternion(authoredRotation, 0.5f).SetEase(Ease.Linear))
                        .SetLink(gameObject);
                }
            }
            if (!spectating || arena.LocalMenuOpen || arena.LocalChatOpen) return;
            if (InputHandler.isButtonDown("Jump")) GameCursor.SetLocked(!GameCursor.IsLocked);
            if (!GameCursor.IsLocked) return;

            float elapsed = Time.deltaTime;
            yaw += GameInputDevices.GetAxis("Mouse X") * cameraSensitivity * elapsed;
            pitch = Mathf.Clamp(pitch + GameInputDevices.GetAxis("Mouse Y") * cameraSensitivity * elapsed, -90f, 90f);
            transform.localRotation = Quaternion.AngleAxis(yaw, Vector3.up) * Quaternion.AngleAxis(pitch, Vector3.left);
            float factor = 1;
            if (GameInputDevices.GetKey(KeyCode.LeftShift) || GameInputDevices.GetKey(KeyCode.RightShift))
                factor = fastMoveFactor;
            else if (GameInputDevices.GetKey(KeyCode.LeftControl) || GameInputDevices.GetKey(KeyCode.RightControl))
                factor = slowMoveFactor;
            float climb = (GameInputDevices.GetKey(KeyCode.Q) ? 1 : 0) - (GameInputDevices.GetKey(KeyCode.E) ? 1 : 0);
            transform.position += (transform.forward * InputHandler.VerticalAxis +
                transform.right * InputHandler.HorizontalAxis) * (normalMoveSpeed * factor * elapsed) +
                transform.up * (climb * climbSpeed * elapsed);
        }
    }
}
