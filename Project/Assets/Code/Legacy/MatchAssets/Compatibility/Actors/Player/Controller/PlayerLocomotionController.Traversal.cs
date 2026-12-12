using System;
using Cysharp.Threading.Tasks;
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
        public void DoDrop()
        {
            if (isGrounded)
            {
                return;
            }
            State = PlayerState.Dropping;
        }
        void OnDropping()
        {
            float tilt = Mathf.InverseLerp(0, 90, mouseLook.VerticalAngle);
            tilt = Mathf.Clamp01(tilt);
            if (mouseLook.VerticalAngle <= 0 || mouseLook.VerticalAngle >= 180) tilt = 0;
            desiredMove = headRoot.forward * Mathf.Clamp01(_input.y);
            if (desiredMove.y > 0) desiredMove.y = 0;
            float dropSpeed = Mathf.Lerp(EffectiveGravity * dropTiltSpeedRange.x, EffectiveGravity * dropTiltSpeedRange.y, tilt);
            targetDirection = Physics.gravity * dropSpeed * Time.fixedDeltaTime;
            targetDirection += desiredMove * dropControlSpeed;
            m_CollisionFlags = _characterController.Move(targetDirection * Time.fixedDeltaTime);
        }
        public void DoGliding()
        {
            if (isGrounded)
            {
                return;
            }
            State = PlayerState.Gliding;
        }
        void OnGliding()
        {
            desiredMove = (_transform.forward * _input.y) + (_transform.right * _input.x);
            float airControlMult = AirControlMultiplier * 5;
            float gravity = EffectiveGravity * 15;
            targetDirection = Physics.gravity * gravity * Time.fixedDeltaTime;
            targetDirection.x = (desiredMove.x * speed) * airControlMult;
            targetDirection.z = (desiredMove.z * speed) * airControlMult;
            m_CollisionFlags = _characterController.Move(targetDirection * Time.fixedDeltaTime);
        }
        void OnClimbing()
        {
            _ladderDriver.TryStepClimb(
                _input,
                climbSpeed,
                EffectiveJumpSpeed,
                jumpPressed,
                _transform,
                _characterController,
                ref targetDirection,
                () =>
                {
                    isControllable = false;
                    MoveTo(_ladder.GetNearestExitPosition(_transform), () =>
                    {
                        var exited = _ladder;
                        SetActiveClimbing(false);
                        ReleaseLadder(exited);
                        isControllable = true;
                        EventBus.Publish(new PlayerLandedEvent(0.5f));
                    }).Forget();
                },
                (exited) =>
                {
                    SetActiveClimbing(false);
                    ReleaseLadder(exited);
                    targetDirection = -_transform.forward * 20;
                    targetDirection.y = EffectiveJumpSpeed;
                    lastJumpTime = Time.time;
                    jumpPressed = false;
                    _jump = false;
                });
        }
        private void ReleaseLadder(ClimbableLadder ladder)
        {
            if (ladder == null) return;
            ladder.JumpOut();
            if (ladder.hideWeapons) playerReferences.gunManager.ReleaseWeapons(false);
        }

        private void GetInput(out float outputSpeed)
        {
            if (!isControllable)
            {
                _input = Vector2.zero;
                outputSpeed = 0;
                return;
            }
            HorizontalInput = GameInput.Horizontal;
            VerticalInput = GameInput.Vertical;
            if (State == PlayerState.Sliding)
            {
                VerticalInput = 1;
                HorizontalInput = 0;
            }
            _input.Set(HorizontalInput, VerticalInput);
            float inputMagnitude = _input.magnitude;
            if (State == PlayerState.Dropping || State == PlayerState.Gliding) { outputSpeed = 0; return; }
            if (State != PlayerState.Climbing && State != PlayerState.Sliding)
            {
                if (inputMagnitude > 0 && State != PlayerState.Crouching)
                {
                    if (VelocityMagnitude > 0)
                    {
                        float forwardVelocity = GetLocalVelocity().z;
                        if (!CommonUtil.isMobile)
                        {
                            if (GameInput.Run() && forwardVelocity > 0.1f)
                            {
                                if (runToAimBehavior == PlayerRunToAimBehavior.AimWhileRunning)
                                    State = PlayerState.Running;
                                else if (runToAimBehavior == PlayerRunToAimBehavior.StopRunning)
                                    State = isAiming ? PlayerState.Walking : PlayerState.Running;
                            }
                            else if (canStealthMode && GameInput.Stealth() && VelocityMagnitude > 0.1f)
                            {
                                State = PlayerState.Stealth;
                            }
                            else
                            {
                                State = PlayerState.Walking;
                            }
                        }
                        else
                        {
                            if (VerticalInput > 1 && forwardVelocity > 0.1f)
                            {
                                State = PlayerState.Running;
                            }
                            else if (canStealthMode && VerticalInput > 0.05f && VerticalInput <= 0.15f)
                            {
                                State = PlayerState.Stealth;
                            }
                            else
                            {
                                State = PlayerState.Walking;
                            }
                        }
                    }
                    else
                    {
                        if (State != PlayerState.Jumping)
                        {
                            State = PlayerState.Idle;
                        }
                    }
                }
                else if (_characterController.isGrounded)
                {
                    if (State != PlayerState.Jumping && State != PlayerState.Crouching)
                    {
                        State = PlayerState.Idle;
                    }
                }
            }
            if (Crouching)
            {
                outputSpeed = (State == PlayerState.Crouching) ? crouchSpeed : runSpeed;
                if (State == PlayerState.Sliding)
                {
                    outputSpeed += 1;
                }
            }
            else
            {
                outputSpeed = (State == PlayerState.Running && _characterController.isGrounded) ? runSpeed : WalkSpeed;
                if (State == PlayerState.Stealth)
                {
                    outputSpeed = stealthSpeed;
                }
            }
            if (inputMagnitude > 1)
            {
                _input.Normalize();
            }
            if (RunFovEffect)
            {
                float rf = LocomotionSpeedCalculator.ComputeSprintFovTarget(State == PlayerState.Running, _characterController.isGrounded, runFOVAmount);
                RunFov = Mathf.Lerp(RunFov, rf, Time.deltaTime * 6);
            }
        }
    }
}
