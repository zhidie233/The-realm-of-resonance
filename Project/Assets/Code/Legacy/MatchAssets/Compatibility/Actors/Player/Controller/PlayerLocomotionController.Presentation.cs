using Cysharp.Threading.Tasks;
using System;
using DG.Tweening;
using UnityEngine;
using Resonance.Foundation;
using Resonance.Domain.Actors;
using Resonance.Core;
using Resonance.Match;
using Resonance.World;
using Resonance.UI;
using Resonance.Multiplayer;
namespace Resonance.Actors
{

    public partial class PlayerLocomotionController
    {
        public void Stop()
        {
            _input = Vector2.zero;
            moveDirection = Vector3.zero;
            desiredMove = Vector3.zero;
            targetDirection = Vector3.zero;
            State = PlayerState.Idle;
        }
        public void PlayFootStepSound()
        {
            if (State == PlayerState.Sliding || footstep == null) return;
            if (!_characterController.isGrounded && !isClimbing)
                return;
            if (!isClimbing)
            {
                if (State == PlayerState.Stealth || State == PlayerState.Crouching)
                {
                    footstep?.SetVolumeMultiplier(footstep.stealthModeVolumeMultiplier);
                }
                else footstep?.SetVolumeMultiplier(1f);
                footstep?.DetectAndPlaySurface();
            }
            else
            {
                footstep?.PlayStepForTag("Generic");
            }
        }
        public void PlatformJump(float force)
        {
            hasPlatformJump = true;
            PlatformJumpForce = force;
            JumpImmune = true;
        }
        public void UpdateMouseLook()
        {
            mouseLook.Update();
            if (GameInput.InputFocus != GameInputFocus.Player) return;
            if (!isClimbing)
            {
                mouseLook.UpdateLook(_transform, headRoot);
            }
            else
            {
                mouseLook.UpdateLook(_transform, headRoot, _ladder);
            }
        }
        private void CheckStates()
        {
            if (lastState == State) return;
            OnStateChanged(lastState, State);
            lastState = State;
        }
        private void PlayLandingSound(float vol = 1)
        {
            vol = Mathf.Clamp(vol, 0.05f, 1);
            _audioSource.clip = landSound;
            _audioSource.volume = vol;
            _audioSource.Play();
        }
        private void PlayJumpSound()
        {
            _audioSource.volume = 1;
            _audioSource.clip = jumpSound;
            _audioSource.Play();
        }
        public bool IsHeadHampered() => StanceDriver.IsHeadObstructed(_transform, _characterController);
        void OnRoundEnd()
        {
            Finish = true;
            isControllable = false;
            Stop();
        }
        void OnChangeWeapon(int id)
        {
            isAiming = false;
            var currentWeapon = playerReferences.gunManager.GetCurrentWeapon();
            if (currentWeapon != null)
            {
                WeaponWeight = currentWeapon.WeaponWeight;
            }
            else
            {
                WeaponWeight = 0;
            }
        }
        void OnMatchStart()
        {
            isControllable = true;
        }
        void OnGameSettingsChanged() => mouseLook.FetchSettings();
        void OnAimChange(bool aim)
        {
            isAiming = aim;
            mouseLook.OnAimChange(aim);
        }
        private void SetActiveClimbing(bool active)
        {
            if (!active) _ladderDriver.Detach();
            State = isClimbing ? PlayerState.Climbing : PlayerState.Idle;
            if (isClimbing) InputInteractionIndicator.ShowIndication(InputHandler.GetButtonName("Jump"), GameTexts.JumpOffLadder);
            else InputInteractionIndicator.SetActiveIfSame(false, GameTexts.JumpOffLadder);
        }
        private async UniTask MoveTo(Vector3 position, Action onFinish)
        {
            if (_transform == null) _transform = transform;
            float t = 0;
            Vector3 from = _transform.localPosition;
            _characterController.enabled = false;
            while (t < 1)
            {
                t += Time.deltaTime / 0.5f;
                _transform.localPosition = Vector3.Lerp(from, position, t);
                await UniTask.Yield(PlayerLoopTiming.Update, destroyCancellationToken);
            }
            _characterController.enabled = true;
            onFinish?.Invoke();
        }
        private void CheckLadderTrigger(Collider other)
        {
            if (isClimbing || other.transform.parent == null)
                return;
            var ladder = other.GetComponentInParent<ClimbableLadder>();
            if (ladder == null || !ladder.CanUse)
                return;
            Stop();
            _ladderDriver.Attach(ladder);
            ladder.SetUpBounds(_characterController.height);
            if (ladder.hideWeapons) playerReferences.gunManager.BlockWeaponTable();
            bool wasControllable = isControllable;
            isControllable = false;
            JumpImmune = true;
            jumpPressed = false;
            SetActiveClimbing(true);
            Vector3 startPos = ladder.GetAttachPosition(other, _characterController.height);
            overrideNextLandEvent = true;
            MoveTo(startPos, () =>
            {
                isControllable = wasControllable;
                ladder.Status = ClimbableLadder.LadderStatus.Climbing;
            }).Forget();
        }
        void OnTriggerEnter(Collider other)
        {
            if (!photonView.IsMine) return;
            CheckLadderTrigger(other);
        }
        private void OnControllerColliderHit(ControllerColliderHit hit)
        {
            surfaceNormal = hit.normal;
            surfacePoint = hit.point;
        }
        internal float _speed = 0;
        public float speed
        {
            get
            {
                return _speed;
            }
            set
            {
                _speed = Attributes.Evaluate(GameplayAttribute.MovementSpeed,
                    LocomotionSpeedCalculator.ComputeEffectiveSpeed(value, WeaponWeight, State == PlayerState.Stealth));
            }
        }
        public float GetCurrentSpeed()
        {
            return speed;
        }
        public float GetSpeedOnState(PlayerState playerState, bool includeModifiers = false)
        {
            if (playerState == PlayerState.Dropping) return dropTiltSpeedRange.y;
            float baseSpeed = playerState == PlayerState.Running ? runSpeed
                : playerState == PlayerState.Crouching ? crouchSpeed : WalkSpeed;
            if (!includeModifiers) return baseSpeed;
            return Attributes.Evaluate(GameplayAttribute.MovementSpeed, baseSpeed - WeaponWeight);
        }
        public PlayerRunToAimBehavior GetRunToAimBehavior()
        {
            return runToAimBehavior;
        }
        public MouseLook GetMouseLook()
        {
            return mouseLook;
        }
        public Footstep GetFootStep()
        {
            return footstep;
        }
        public float GetSprintFov()
        {
            return RunFov;
        }
        public float GetHeadBobMagnitudes(bool vertical)
        {
            if (vertical) return headVerticalBobMagnitude;
            return headBobMagnitude;
        }
        public Vector3 GetLocalVelocity() => _transform.InverseTransformDirection(Velocity);
        public Vector3 MovementDirection => targetDirection;
        public bool isGrounded { get { return _characterController.isGrounded; } }
        [SerializeField]
        public class LerpControlledBob
        {
            public float BobDuration;
            public float BobAmount;
            private float _offset = 0f;
            private Tween bob;
            public float Offset()
            {
                return _offset;
            }
            public void Start()
            {
                Stop();
                bob = DOTween.To(() => _offset, value => _offset = value, BobAmount, BobDuration)
                    .SetEase(Ease.Linear).SetLoops(2, LoopType.Yoyo).SetUpdate(UpdateType.Fixed);
            }

            public void Stop()
            {
                bob?.Kill();
                _offset = 0f;
            }
        }

        private void HandleRoundEnded(RoundEndedEvent e) => OnRoundEnd();
        private void HandleWeaponSwitched(WeaponSwitchedEvent e) => OnChangeWeapon(e.WeaponId);
        private void HandleMatchStarted(MatchStartedEvent e) => OnMatchStart();
        private void HandleGameSettingsChanged(GameSettingsChangedEvent e) => OnGameSettingsChanged();
        private void HandleLocalAimChanged(LocalAimChangedEvent e) => OnAimChange(e.IsAiming);
    }
}
