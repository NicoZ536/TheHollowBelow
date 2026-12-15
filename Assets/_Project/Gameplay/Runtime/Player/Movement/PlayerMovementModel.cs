using UnityEngine;

namespace HollowBelow.Gameplay.Player
{
    /// <summary>
    /// Engine-independent first-person locomotion rules: stance, gait selection, acceleration, stamina,
    /// stride timing and the noise the player makes. The engine controller feeds input + physical state and
    /// applies the resulting planar velocity / capsule height through its CharacterController.
    /// </summary>
    public sealed class PlayerMovementModel
    {
        private readonly MovementConfig _config;

        private bool _crouchToggled;
        private bool _sprintToggled;
        private float _sinceStaminaUse = 999f;
        private float _strideDistance;
        private bool _nextFootLeft;
        private bool _currentStepInjured;
        private Vector2 _localVelocity;

        public PlayerMovementModel(MovementConfig config)
        {
            _config = config ?? new MovementConfig();
            Stamina01 = 1f;
            CurrentHeight = _config.StandingHeight;
            Impairment = MovementImpairment.None;
        }

        public MovementConfig Config => _config;

        /// <summary>Accessibility/controls: crouch toggles instead of hold.</summary>
        public bool CrouchToggleMode { get; set; } = true;

        /// <summary>Accessibility/controls: sprint toggles instead of hold.</summary>
        public bool SprintToggleMode { get; set; }

        public MovementImpairment Impairment { get; set; }

        public PlayerStance Stance { get; private set; }

        public MovementGait Gait { get; private set; }

        public float Stamina01 { get; private set; }

        /// <summary>True after stamina hit zero until it recovers past the threshold. No sprint/jump, slower walk.</summary>
        public bool IsExhausted { get; private set; }

        /// <summary>Smoothed capsule height (m).</summary>
        public float CurrentHeight { get; private set; }

        public float EyeHeight => CurrentHeight - _config.EyeOffsetFromTop;

        /// <summary>Desired planar velocity in local space (x = right, y = forward), m/s.</summary>
        public Vector2 LocalVelocity => _localVelocity;

        /// <summary>Progress 0..1 through the current step (0 = foot contact). Shared with the head bob so bob and steps match.</summary>
        public float StepPhase { get; private set; }

        /// <summary>True while the current step is taken with the injured leg (longer dip, shorter step).</summary>
        public bool IsInjuredStep => _currentStepInjured;

        public bool NextFootIsLeft => _nextFootLeft;

        /// <summary>Continuous breathing noise radius (0 when quiet). Published by the engine at a low rate.</summary>
        public float BreathNoiseRadius => IsExhausted ? _config.ExhaustedBreathNoise : 0f;

        /// <summary>Forces a stance (cutscenes, hiding spots, load). Ignores head room checks.</summary>
        public void ForceStance(PlayerStance stance, bool instant)
        {
            Stance = stance;
            _crouchToggled = stance == PlayerStance.Crouching;
            if (instant)
            {
                CurrentHeight = _config.StanceHeight(stance);
            }
        }

        public void RestoreStamina(float stamina01)
        {
            Stamina01 = Mathf.Clamp01(stamina01);
            IsExhausted = false;
        }

        /// <summary>Clears velocity and stride (teleport, entering a hiding spot, input lock).</summary>
        public void Halt()
        {
            _localVelocity = Vector2.zero;
            _strideDistance = 0f;
            StepPhase = 0f;
            Gait = MovementGait.Idle;
            _sprintToggled = false;
        }

        /// <summary>Advances the model by one frame.</summary>
        /// <param name="footstep">Set when a foot touched the ground this frame (step or landing).</param>
        /// <param name="jumpVelocity">Upward velocity to apply when a jump starts this frame, otherwise 0.</param>
        public void Tick(in MovementInput input, in MovementEnvironment env, float deltaTime, out FootstepInfo? footstep, out float jumpVelocity)
        {
            footstep = null;
            jumpVelocity = 0f;
            if (deltaTime <= 0f)
            {
                return;
            }

            UpdateStance(input, env);
            Vector2 move = Vector2.ClampMagnitude(input.Move, 1f);
            bool hasMoveInput = move.sqrMagnitude > 0.0025f;
            UpdateSprintIntent(input, move, hasMoveInput);

            bool canSprint = Impairment.CanSprint && !IsExhausted && Stamina01 > 0f && move.y > 0.5f && env.IsGrounded;
            bool sprinting = _sprintToggled && canSprint;
            if (sprinting && Stance == PlayerStance.Crouching)
            {
                // Sprinting from a crouch stands the player up when there is room; otherwise no sprint.
                if (env.CanStand)
                {
                    Stance = PlayerStance.Standing;
                    _crouchToggled = false;
                }
                else
                {
                    sprinting = false;
                }
            }

            Gait = !hasMoveInput ? MovementGait.Idle
                : sprinting ? MovementGait.Sprint
                : input.SneakHeld ? MovementGait.Sneak
                : MovementGait.Walk;

            Vector2 target = ComputeTargetVelocity(move, hasMoveInput);
            float rate = (target.sqrMagnitude >= _localVelocity.sqrMagnitude ? _config.Acceleration : _config.Deceleration)
                         * (env.IsGrounded ? 1f : _config.AirControl);
            _localVelocity = MoveTowards(_localVelocity, target, rate * deltaTime);

            UpdateStamina(sprinting && env.ActualPlanarSpeed > 0.5f, deltaTime);

            if (input.JumpPressed && env.IsGrounded && Stance == PlayerStance.Standing && Impairment.CanJump
                && !IsExhausted && Stamina01 >= _config.JumpStaminaCost * 0.5f)
            {
                jumpVelocity = _config.JumpVelocity;
                SpendStamina(_config.JumpStaminaCost);
            }

            float targetHeight = _config.StanceHeight(Stance);
            CurrentHeight = GameplayMath.Damp(CurrentHeight, targetHeight, _config.StanceChangeSharpness, deltaTime);
            if (Mathf.Abs(CurrentHeight - targetHeight) < 0.002f)
            {
                CurrentHeight = targetHeight;
            }

            if (env.JustLanded)
            {
                footstep = CreateLandingStep(env);
                _strideDistance = 0f;
                StepPhase = 0f;
                return;
            }

            if (env.IsGrounded)
            {
                footstep = AdvanceStride(env, deltaTime);
            }
        }

        private void UpdateStance(in MovementInput input, in MovementEnvironment env)
        {
            bool wantsCrouch;
            if (CrouchToggleMode)
            {
                if (input.CrouchPressed)
                {
                    _crouchToggled = !_crouchToggled;
                }

                wantsCrouch = _crouchToggled;
            }
            else
            {
                wantsCrouch = input.CrouchHeld;
            }

            if (wantsCrouch)
            {
                Stance = PlayerStance.Crouching;
            }
            else if (Stance == PlayerStance.Crouching && env.CanStand)
            {
                Stance = PlayerStance.Standing;
            }
            else if (Stance == PlayerStance.Crouching && CrouchToggleMode)
            {
                // Blocked by the ceiling: keep the toggle consistent with the actual stance.
                _crouchToggled = true;
            }
        }

        private void UpdateSprintIntent(in MovementInput input, Vector2 move, bool hasMoveInput)
        {
            if (SprintToggleMode)
            {
                if (input.SprintPressed)
                {
                    _sprintToggled = !_sprintToggled;
                }

                // Toggle sprint ends when the player stops or turns away from forward.
                if (!hasMoveInput || move.y < 0.3f)
                {
                    _sprintToggled = false;
                }
            }
            else
            {
                _sprintToggled = input.SprintHeld;
            }

            if (input.CrouchPressed && Stance == PlayerStance.Standing)
            {
                _sprintToggled = false;
            }
        }

        private Vector2 ComputeTargetVelocity(Vector2 move, bool hasMoveInput)
        {
            if (!hasMoveInput)
            {
                return Vector2.zero;
            }

            float speed;
            bool crouched = Stance == PlayerStance.Crouching;
            switch (Gait)
            {
                case MovementGait.Sprint:
                    speed = _config.SprintSpeed;
                    break;
                case MovementGait.Sneak:
                    speed = crouched ? _config.CrouchSneakSpeed : _config.SneakSpeed;
                    break;
                default:
                    speed = crouched ? _config.CrouchSpeed : _config.WalkSpeed;
                    break;
            }

            if (IsExhausted)
            {
                speed *= _config.ExhaustedMultiplier;
            }

            speed *= Mathf.Max(0f, Impairment.SpeedMultiplier);

            // Direction-dependent speed: backwards and sideways movement is slower, like a real body.
            Vector2 dir = move.normalized;
            float directional = dir.y >= 0f
                ? Mathf.Lerp(_config.StrafeMultiplier, 1f, dir.y)
                : Mathf.Lerp(_config.StrafeMultiplier, _config.BackwardMultiplier, -dir.y);

            return move * (speed * directional);
        }

        private void UpdateStamina(bool drained, float deltaTime)
        {
            if (drained)
            {
                SpendStamina(_config.SprintDrainPerSecond * deltaTime);
            }
            else
            {
                _sinceStaminaUse += deltaTime;
                if (_sinceStaminaUse >= _config.RegenDelaySeconds)
                {
                    float regen = _config.RegenPerSecond * Mathf.Max(0f, Impairment.StaminaRegenMultiplier);
                    if (Gait == MovementGait.Walk)
                    {
                        regen *= 0.7f;
                    }

                    Stamina01 = Mathf.Min(1f, Stamina01 + regen * deltaTime);
                }
            }

            if (IsExhausted && Stamina01 >= _config.ExhaustionRecoverThreshold)
            {
                IsExhausted = false;
            }
        }

        private void SpendStamina(float amount)
        {
            Stamina01 = Mathf.Max(0f, Stamina01 - amount);
            _sinceStaminaUse = 0f;
            if (Stamina01 <= 0f)
            {
                IsExhausted = true;
                _sprintToggled = false;
            }
        }

        private FootstepInfo? AdvanceStride(in MovementEnvironment env, float deltaTime)
        {
            float speed = Mathf.Max(0f, env.ActualPlanarSpeed);
            if (speed < 0.1f || Gait == MovementGait.Idle)
            {
                // Settle the phase back towards contact so the bob comes to rest naturally.
                StepPhase = Mathf.MoveTowards(StepPhase, StepPhase > 0.5f ? 1f : 0f, deltaTime * 2f) % 1f;
                _strideDistance = StepPhase * CurrentStride();
                return null;
            }

            float stride = CurrentStride();
            _strideDistance += speed * deltaTime;
            if (_strideDistance < stride)
            {
                StepPhase = _strideDistance / stride;
                return null;
            }

            _strideDistance -= stride;
            bool left = _nextFootLeft;
            _nextFootLeft = !_nextFootLeft;

            // Limp: the injured (right) leg takes short, heavy steps.
            _currentStepInjured = Impairment.Limp01 > 0.05f && !_nextFootLeft;
            StepPhase = Mathf.Clamp01(_strideDistance / CurrentStride());

            float radius = GaitNoise() * Mathf.Max(0f, env.SurfaceNoiseMultiplier);
            if (Impairment.Limp01 > 0.05f && !left)
            {
                radius *= 1f + 0.3f * Impairment.Limp01; // dragging foot scrapes the floor
            }

            float loudness = Mathf.Clamp01(radius / _config.SprintNoise);
            return new FootstepInfo(left, radius, loudness, Gait, false);
        }

        private float CurrentStride()
        {
            float stride;
            switch (Gait)
            {
                case MovementGait.Sprint:
                    stride = _config.SprintStride;
                    break;
                case MovementGait.Sneak:
                    stride = _config.SneakStride;
                    break;
                default:
                    stride = Stance == PlayerStance.Crouching ? _config.CrouchStride : _config.WalkStride;
                    break;
            }

            if (_currentStepInjured)
            {
                stride *= Mathf.Lerp(1f, 0.6f, Impairment.Limp01);
            }

            return Mathf.Max(0.2f, stride);
        }

        private float GaitNoise()
        {
            bool crouched = Stance == PlayerStance.Crouching;
            switch (Gait)
            {
                case MovementGait.Sprint:
                    return _config.SprintNoise;
                case MovementGait.Sneak:
                    return crouched ? _config.CrouchSneakNoise : _config.SneakNoise;
                case MovementGait.Walk:
                    return crouched ? _config.CrouchNoise : _config.WalkNoise;
                default:
                    return 0f;
            }
        }

        private FootstepInfo CreateLandingStep(in MovementEnvironment env)
        {
            float radius = Mathf.Clamp(env.LandingSpeed * _config.LandingNoisePerSpeed, _config.JumpNoise, _config.MaxLandingNoise)
                           * Mathf.Max(0f, env.SurfaceNoiseMultiplier);
            if (Stance == PlayerStance.Crouching)
            {
                radius *= 0.6f;
            }

            return new FootstepInfo(_nextFootLeft, radius, Mathf.Clamp01(radius / _config.MaxLandingNoise), Gait, true);
        }

        private static Vector2 MoveTowards(Vector2 current, Vector2 target, float maxDelta)
        {
            Vector2 delta = target - current;
            float distance = delta.magnitude;
            if (distance <= maxDelta || distance < 1e-6f)
            {
                return target;
            }

            return current + delta / distance * maxDelta;
        }
    }
}
