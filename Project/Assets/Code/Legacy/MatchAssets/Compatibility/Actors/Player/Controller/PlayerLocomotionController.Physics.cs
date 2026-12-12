using System;
using System.Collections;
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
        void MovementInput()
        {
            jumpPressed |= GameInput.Jump();
            if (State == PlayerState.Sliding)
            {
                slideForce -= Time.deltaTime * slideFriction;
                speed = slideForce;
                if (GameInput.Jump())
                {
                    State = PlayerState.Jumping;
                    _jump = true;
                }
                else return;
            }
            if (CommonUtil.isMobile) return;
            if (!_jump && State != PlayerState.Crouching && (Time.time - lastJumpTime) > JumpMinRate)
            {
                _jump = GameInput.Jump();
            }
            if (State != PlayerState.Jumping && State != PlayerState.Climbing)
            {
                if (forcedCrouch) return;
                if (KeepToCrouch)
                {
                    Crouching = GameInput.Crouch();
                    if (Crouching != lastCrouchState)
                    {
                        OnCrouchChanged();
                        lastCrouchState = Crouching;
                    }
                }
                else
                {
                    if (GameInput.Crouch(GameInputType.Down))
                    {
                        Crouching = !Crouching;
                        OnCrouchChanged();
                    }
                }
            }
        }
        void GroundDetection()
        {
            if (!_previouslyGrounded && _characterController.isGrounded)
            {
                OnLand();
            }
            else if (_previouslyGrounded && !_characterController.isGrounded)
            {
                _airborneTracker.PostGroundVerticalPos = _transform.position.y;
                if (!_airborneTracker.IsFalling)
                {
                    _airborneTracker.IsFalling = true;
                    _airborneTracker.FallingTime = Time.time;
                }
            }
            if (_airborneTracker.IsFalling)
            {
                _airborneTracker.UpdateVerticalDirection(_transform.position.y);
            }
            if (!_characterController.isGrounded && !_jumping && _previouslyGrounded)
            {
                targetDirection.y = 0f;
            }
            if (forcedCrouch)
            {
                if ((Time.frameCount % 10) == 0)
                {
                    if (!IsHeadHampered())
                    {
                        forcedCrouch = false;
                        State = PlayerState.Idle;
                    }
                }
            }
            _previouslyGrounded = _characterController.isGrounded;
        }
        private void MoveGrounded()
        {
            OnSurface();
            moveDirection.y = -m_StickToGroundForce;
            _airborneTracker.HasTouchedGround = true;
            if (_jump || hasPlatformJump) DoJump();
        }

        void OnSurface()
        {
            desiredMove.Set(_input.x, 0.0f, _input.y);
            desiredMove = _transform.TransformDirection(desiredMove);
            Physics.SphereCastNonAlloc(_transform.localPosition, capsuleRadius, Vector3.down, SurfaceRay, _characterController.height * 0.5f, Physics.AllLayers, QueryTriggerInteraction.Ignore);
            desiredMove = Vector3.ProjectOnPlane(desiredMove, SurfaceRay[0].normal);
            targetDirection.x = desiredMove.x * speed;
            targetDirection.z = desiredMove.z * speed;
            SlopeControl();
        }
        void OnAir(float gravity)
        {
            desiredMove = (_transform.forward * Mathf.Clamp01(_input.y)) + (_transform.right * _input.x);
            desiredMove += momentum;
            targetDirection += Physics.gravity * gravity * Time.fixedDeltaTime;
            targetDirection.x = (desiredMove.x * speed) * AirControlMultiplier;
            targetDirection.z = (desiredMove.z * speed) * AirControlMultiplier;
            momentum = Vector3.Lerp(momentum, Vector3.zero, Time.fixedDeltaTime * momentumDecaySpeed);
        }
        void OnLand()
        {
            if (isClimbing) return;
            if (!overrideNextLandEvent)
            {
                m_JumpBob.Start();
                _airborneTracker.IsFalling = false;
                float fallDistance = _airborneTracker.EvaluateFall(
                    _transform.position.y,
                    FallDamage,
                    SafeFallDistance,
                    DeathFallDistance,
                    playerReferences.playerHealthManager,
                    PlayLandingSound,
                    f => EventBus.Publish(new PlayerLandedEvent(f)));
                if (fallDistance > 0.05f) EventBus.Publish(new PlayerLandedEvent(fallDistance));
            }
            else overrideNextLandEvent = false;
            _airborneTracker.ResetOnLand(_transform.position.y);
            targetDirection.y = 0f;
            _jumping = false;
            _characterController.stepOffset = defaultStepOffset;
            if (State != PlayerState.Crouching)
                State = PlayerState.Idle;
        }
        void OnCrouchChanged()
        {
            if (Crouching)
            {
                State = PlayerState.Crouching;
                Services.Hud.PlayerUI.PlayerStateIcon.sprite = CrouchIcon;
                if (canSlide && VelocityMagnitude > WalkSpeed && GetLocalVelocity().z > 0.1f)
                {
                    DoSlide();
                }
            }
            else
            {
                if (!IsHeadHampered())
                {
                    State = PlayerState.Idle;
                    Services.Hud.PlayerUI.PlayerStateIcon.sprite = StandIcon;
                }
                else forcedCrouch = true;
            }
        }
        public void DoCrouchTransition()
        {
            _stanceDriver.BeginCrouchTransition(this, _characterController, CameraRoot, defaultCameraRPosition, defaultHeight, crouchHeight, crouchTransitionSpeed, State == PlayerState.Sliding);
        }
        public void DoJump()
        {
            momentum = desiredMove * jumpMomentumBooster;
            moveDirection.y = (hasPlatformJump) ? PlatformJumpForce : EffectiveJumpSpeed;
            targetDirection.y = moveDirection.y;
            PlayJumpSound();
            _jump = false;
            _jumping = true;
            hasPlatformJump = false;
            if (State == PlayerState.Sliding) mouseLook.SetTiltAngle(0);
            Crouching = false;
            State = PlayerState.Jumping;
            lastJumpTime = Time.time;
            _characterController.stepOffset = 0;
            m_CollisionFlags = _characterController.Move(moveDirection * Time.deltaTime);
        }
        public void DoSlide()
        {
            if ((Time.time - lastSlideTime) < slideTime * slideCoolDown) return;
            if (_jumping) return;
            Vector3 startPosition = (_transform.position - feetPositionOffset) + (_transform.forward * _characterController.radius);
            if (Physics.Linecast(startPosition, startPosition + _transform.forward)) return;
            State = PlayerState.Sliding;
            slideForce = slideSpeed;
            speed = slideSpeed;
            mouseLook.SetTiltAngle(slideCameraTiltAngle);
            if (slideSound != null)
            {
                _audioSource.clip = slideSound;
                _audioSource.volume = 0.7f;
                _audioSource.Play();
            }
            mouseLook.UseOnlyCameraRotation();
            this.InvokeAfter(slideTime, () =>
            {
                if (Crouching && !CommonUtil.isMobile)
                    State = PlayerState.Crouching;
                else if (State != PlayerState.Jumping)
                    State = PlayerState.Idle;
                Crouching = false;
                DoCrouchTransition();
                lastSlideTime = Time.time;
                mouseLook.SetTiltAngle(0);
                mouseLook.PortBodyOrientationToCamera();
            });
        }
        void SlopeControl()
        {
            float angle = Vector3.Angle(Vector3.up, surfaceNormal);
            if (angle <= _characterController.slopeLimit || angle >= 75) return;
            Vector3 direction = Vector3.up - surfaceNormal * Vector3.Dot(Vector3.up, surfaceNormal);
            float speed = slideSpeed + 1 + Time.deltaTime;
            targetDirection += direction * -speed;
            targetDirection.y = targetDirection.y - surfacePoint.y;
        }
    }
}
