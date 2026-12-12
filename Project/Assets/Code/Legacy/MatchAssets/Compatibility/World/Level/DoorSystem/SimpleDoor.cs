using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;
using Resonance.Foundation;
using Resonance.Core;
using Resonance.UI;
namespace Resonance.World
{
    public class SimpleDoor : DoorCore
    {
        private CancellationTokenSource transition;
        [SerializeField] private Transform doorPivot = null;
        [ScriptableDrawer] public DoorStateConfig doorSettings;
        public void OnRayDetectedByPlayer()
        {
            DoorCoordinator.AddUpdateDoor(this);

            string doorAction = DoorState == State.Close ? GameTexts.OpenDoor : GameTexts.CloseDoor;
            string inputName = CommonUtil.isMobile ? GameTexts.Touch : InputHandler.GetButtonName("Interact");
            InputInteractionIndicator.ShowIndication(inputName, doorAction, () =>
            {
                SwitchState();
            });
        }
        public void OnUnDetectedByPlayer()
        {
            DoorCoordinator.RemoveUpdateDoor(this);
            InputInteractionIndicator.SetActive(false);
        }
        public override void OnUpdateDoor()
        {
            if (GameInput.Interact())
            {
                SwitchState();
            }
        }

        void SwitchState()
        {
            var state = DoorState;
            if(state != State.Close)
            {
                state = State.Close;
            }
            else
            {
                state = GetOpenDirection();
            }

            DoorCoordinator.SentDoorStateToAll(this, state);
        }
        public override void SetDoorState(State newState)
        {
            DoorState = newState;

            PlayAudioBasedOnState();
            DoTransitionToState();
        }
        private State GetOpenDirection()
        {
            var player = RuntimeServices.LocalPlayerReferences;
            if (player == null) return State.Close;

            Vector3 dir = transform.position + player.Transform.forward;
            Vector3 lhs = dir - transform.position;
            float dot = Vector3.Dot(lhs, transform.forward);

            if (dot > 0.1f) return State.OpenToOutside;
            return State.OpenToInside;
        }

        public override void SetDoorStateInstantly(State newState)
        {
            DoorState = newState;

            if (doorPivot == null || doorSettings == null) return;

            if (newState == State.Close) doorPivot.localEulerAngles = doorSettings.CloseRotation;
            else if (newState == State.OpenToInside) doorPivot.localEulerAngles = doorSettings.OpenInsideRotation;
            else if (newState == State.OpenToOutside) doorPivot.localEulerAngles = doorSettings.OpenOutsideRotation;
        }

        public void PlayAudioBasedOnState()
        {
            if (doorSettings == null || AudioSource == null) return;

            var clip = doorSettings.CloseSound;
            if (DoorState != State.Close) clip = doorSettings.OpenSound;

            AudioSource.clip = clip;
            AudioSource.Play();
        }

        public void DoTransitionToState()
        {
            transition?.Cancel();
            transition?.Dispose();
            transition = CancellationTokenSource.CreateLinkedTokenSource(destroyCancellationToken);
            DoMotionToState(transition.Token).Forget();
        }

        private void OnDisable()
        {
            transition?.Cancel();
            transition?.Dispose();
            transition = null;
        }

        private async UniTask DoMotionToState(CancellationToken cancellationToken)
        {
            if (doorSettings == null) return;

            Vector3 targetDir = doorSettings.CloseRotation;
            if (DoorState == State.OpenToInside) targetDir = doorSettings.OpenInsideRotation;
            else if (DoorState == State.OpenToOutside) targetDir = doorSettings.OpenOutsideRotation;

            Quaternion origin = doorPivot.localRotation;
            Quaternion target = Quaternion.Euler(targetDir);
            float d = 0;
            float t;
            while(d <= 1)
            {
                d += Time.deltaTime / doorSettings.TransitionDuration;
                t = doorSettings.TransitionEasing.Evaluate(d);
                doorPivot.localRotation = Quaternion.Slerp(origin, target, t);
                await UniTask.Yield(PlayerLoopTiming.Update, cancellationToken);
            }
        }

        private void OnDrawGizmosSelected()
        {
            if (doorPivot == null) return;

            Gizmos.DrawWireSphere(doorPivot.position, 0.1f);
            Gizmos.DrawLine(doorPivot.position - doorPivot.up, doorPivot.position + doorPivot.up);
            Gizmos.DrawLine(transform.position, transform.position + transform.forward);
        }

        private AudioSource _audioSource = null;
        public AudioSource AudioSource
        {
            get
            {
                if (_audioSource == null) _audioSource = GetComponent<AudioSource>();
                return _audioSource;
            }
        }
    }
}
