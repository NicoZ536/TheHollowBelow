using System;
using UnityEngine;

namespace HollowBelow.Gameplay.Player
{
    /// <summary>Comfort settings for camera motion (from SettingKeys HeadBob, ReduceMotion, CameraShakeScale).</summary>
    public struct CameraComfort
    {
        public bool HeadBobEnabled;
        public bool ReduceMotion;

        /// <summary>0..1 multiplier for shakes and impulses.</summary>
        public float ShakeScale;

        public static CameraComfort Default => new CameraComfort { HeadBobEnabled = true, ReduceMotion = false, ShakeScale = 1f };

        /// <summary>Global scale for all procedural motion (bob, sway, breathing).</summary>
        public float MotionScale => !HeadBobEnabled ? 0f : (ReduceMotion ? 0.35f : 1f);
    }

    /// <summary>Procedural camera offset for one frame: local position offset (m) and rotation offset (degrees).</summary>
    public struct CameraOffset
    {
        public Vector3 Position;

        /// <summary>x = pitch, y = yaw, z = roll in degrees.</summary>
        public Vector3 EulerDegrees;

        public static CameraOffset operator +(CameraOffset a, CameraOffset b) => new CameraOffset
        {
            Position = a.Position + b.Position,
            EulerDegrees = a.EulerDegrees + b.EulerDegrees
        };
    }

    [Serializable]
    public sealed class HeadBobConfig
    {
        [Header("Vertical dip per step (m)")]
        public float SneakVertical = 0.012f;
        public float WalkVertical = 0.022f;
        public float CrouchVertical = 0.014f;
        public float SprintVertical = 0.045f;

        [Header("Lateral sway per stride (m)")]
        public float WalkLateral = 0.012f;
        public float SprintLateral = 0.022f;

        [Header("Roll (degrees)")]
        public float WalkRoll = 0.35f;
        public float SprintRoll = 0.7f;

        [Header("Limp / landing")]
        public float LimpExtraDip = 0.03f;
        public float LandingDipPerSpeed = 0.012f;
        public float MaxLandingDip = 0.11f;
        public float LandingSpringStiffness = 120f;
        public float LandingSpringDamping = 16f;

        [Header("Idle breathing")]
        public float BreathPitchDegrees = 0.18f;
        public float BreathRateHz = 0.23f;
        public float ExhaustedBreathPitchDegrees = 0.55f;
        public float ExhaustedBreathRateHz = 0.6f;

        [Header("Concussion sway (degrees)")]
        public float MaxConcussionRoll = 1.5f;
        public float MaxConcussionYaw = 1.2f;

        public float BlendSharpness = 7f;
    }

    /// <summary>
    /// Head bob, breathing, limp, concussion sway and landing dip. Amplitudes are intentionally small and
    /// follow the movement model's step phase so the camera dips exactly when a footstep sounds.
    /// </summary>
    public sealed class HeadBobModel
    {
        private readonly HeadBobConfig _config;
        private float _vertical;
        private float _lateral;
        private float _roll;
        private float _time;
        private float _landingOffset;
        private float _landingVelocity;
        private int _stepCount;
        private float _lastPhase;

        public HeadBobModel(HeadBobConfig config)
        {
            _config = config ?? new HeadBobConfig();
        }

        /// <summary>Kick the landing spring (called with the landing speed when the player lands).</summary>
        public void OnLanded(float landingSpeed)
        {
            float dip = Mathf.Min(_config.MaxLandingDip, landingSpeed * _config.LandingDipPerSpeed);
            _landingVelocity -= dip * _config.LandingSpringStiffness * 0.12f;
        }

        public CameraOffset Evaluate(PlayerMovementModel movement, float actualPlanarSpeed, bool grounded, in CameraComfort comfort, float deltaTime)
        {
            _time += deltaTime;
            float scale = comfort.MotionScale;

            float phase = movement.StepPhase;
            if (phase + 0.5f < _lastPhase)
            {
                _stepCount++;
            }

            _lastPhase = phase;

            float targetVertical = 0f, targetLateral = 0f, targetRoll = 0f;
            bool moving = grounded && actualPlanarSpeed > 0.1f && movement.Gait != MovementGait.Idle;
            if (moving)
            {
                GetAmplitudes(movement, out float vertical, out float lateral, out float roll);
                float speedFactor = Mathf.Clamp01(actualPlanarSpeed / Mathf.Max(0.1f, movement.Config.WalkSpeed));
                float limp = movement.Impairment.Limp01;
                float dip = vertical * speedFactor + (movement.IsInjuredStep ? _config.LimpExtraDip * limp : 0f);

                // Lowest at foot contact (phase 0), highest mid-step.
                targetVertical = -dip * 0.5f * (1f + Mathf.Cos(phase * Mathf.PI * 2f));

                // Lateral weight shift alternates every step (period = two steps).
                float side = (_stepCount & 1) == 0 ? 1f : -1f;
                float sway = Mathf.Sin(phase * Mathf.PI) * side;
                targetLateral = sway * lateral * speedFactor;
                targetRoll = -sway * roll * speedFactor * (1f + limp);
            }

            float sharp = _config.BlendSharpness;
            _vertical = GameplayMath.Damp(_vertical, targetVertical, sharp * 2f, deltaTime);
            _lateral = GameplayMath.Damp(_lateral, targetLateral, sharp, deltaTime);
            _roll = GameplayMath.Damp(_roll, targetRoll, sharp, deltaTime);

            // Damped spring for landing dip (independent of comfort scale except reduce motion).
            float accel = -_config.LandingSpringStiffness * _landingOffset - _config.LandingSpringDamping * _landingVelocity;
            _landingVelocity += accel * deltaTime;
            _landingOffset += _landingVelocity * deltaTime;
            _landingOffset = Mathf.Clamp(_landingOffset, -_config.MaxLandingDip, _config.MaxLandingDip);

            bool exhausted = movement.IsExhausted;
            float breathAmp = exhausted ? _config.ExhaustedBreathPitchDegrees : _config.BreathPitchDegrees;
            float breathRate = exhausted ? _config.ExhaustedBreathRateHz : _config.BreathRateHz;
            float breath = Mathf.Sin(_time * breathRate * Mathf.PI * 2f) * breathAmp;

            float sway01 = movement.Impairment.Sway01;
            float concussionRoll = (Mathf.PerlinNoise(_time * 0.21f, 3.7f) - 0.5f) * 2f * _config.MaxConcussionRoll * sway01;
            float concussionYaw = (Mathf.PerlinNoise(9.1f, _time * 0.17f) - 0.5f) * 2f * _config.MaxConcussionYaw * sway01;

            float landingScale = comfort.ReduceMotion ? 0.4f : 1f;
            return new CameraOffset
            {
                Position = new Vector3(_lateral * scale, _vertical * scale + _landingOffset * landingScale, 0f),
                EulerDegrees = new Vector3(breath * Mathf.Max(scale, 0.5f), concussionYaw * Mathf.Max(scale, 0.3f), (_roll * scale) + concussionRoll * Mathf.Max(scale, 0.3f))
            };
        }

        private void GetAmplitudes(PlayerMovementModel movement, out float vertical, out float lateral, out float roll)
        {
            switch (movement.Gait)
            {
                case MovementGait.Sprint:
                    vertical = _config.SprintVertical;
                    lateral = _config.SprintLateral;
                    roll = _config.SprintRoll;
                    return;
                case MovementGait.Sneak:
                    vertical = _config.SneakVertical;
                    lateral = _config.WalkLateral * 0.6f;
                    roll = _config.WalkRoll * 0.6f;
                    return;
                default:
                    bool crouched = movement.Stance == PlayerStance.Crouching;
                    vertical = crouched ? _config.CrouchVertical : _config.WalkVertical;
                    lateral = _config.WalkLateral;
                    roll = _config.WalkRoll;
                    return;
            }
        }
    }

    /// <summary>
    /// Short camera shakes (impacts, nearby creature roars, explosions). Multiple impulses blend;
    /// the result is clamped so stacked impulses never produce nauseating motion.
    /// </summary>
    public sealed class CameraImpulseModel
    {
        private const int MaxImpulses = 4;
        private readonly float[] _intensity = new float[MaxImpulses];
        private readonly float[] _duration = new float[MaxImpulses];
        private readonly float[] _elapsed = new float[MaxImpulses];
        private readonly float[] _seed = new float[MaxImpulses];
        private int _seedCounter;

        public float MaxAngleDegrees { get; set; } = 2.5f;

        public float FrequencyHz { get; set; } = 11f;

        public int ActiveCount
        {
            get
            {
                int n = 0;
                for (int i = 0; i < MaxImpulses; i++)
                {
                    if (_duration[i] > 0f)
                    {
                        n++;
                    }
                }

                return n;
            }
        }

        public void Add(float intensity01, float durationSeconds)
        {
            if (intensity01 <= 0f || durationSeconds <= 0f)
            {
                return;
            }

            // Replace the free slot, otherwise the weakest remaining impulse.
            int slot = -1;
            float weakest = float.MaxValue;
            for (int i = 0; i < MaxImpulses; i++)
            {
                if (_duration[i] <= 0f)
                {
                    slot = i;
                    break;
                }

                float remaining = _intensity[i] * (1f - _elapsed[i] / _duration[i]);
                if (remaining < weakest)
                {
                    weakest = remaining;
                    slot = i;
                }
            }

            _intensity[slot] = Mathf.Clamp01(intensity01);
            _duration[slot] = durationSeconds;
            _elapsed[slot] = 0f;
            _seed[slot] = (_seedCounter++ % 97) * 13.37f;
        }

        public CameraOffset Evaluate(in CameraComfort comfort, float deltaTime)
        {
            Vector3 euler = Vector3.zero;
            for (int i = 0; i < MaxImpulses; i++)
            {
                if (_duration[i] <= 0f)
                {
                    continue;
                }

                _elapsed[i] += deltaTime;
                if (_elapsed[i] >= _duration[i])
                {
                    _duration[i] = 0f;
                    continue;
                }

                float t = _elapsed[i] / _duration[i];
                float envelope = (1f - t) * (1f - t);
                float amp = _intensity[i] * envelope * MaxAngleDegrees;
                float time = _elapsed[i] * FrequencyHz;
                euler.x += (Mathf.PerlinNoise(_seed[i], time) - 0.5f) * 2f * amp;
                euler.y += (Mathf.PerlinNoise(time, _seed[i] + 5.1f) - 0.5f) * 2f * amp * 0.6f;
                euler.z += (Mathf.PerlinNoise(_seed[i] + 11.3f, time + 2.2f) - 0.5f) * 2f * amp * 0.8f;
            }

            float scale = Mathf.Clamp01(comfort.ShakeScale) * (comfort.ReduceMotion ? 0.5f : 1f);
            float max = MaxAngleDegrees;
            euler = new Vector3(Mathf.Clamp(euler.x, -max, max), Mathf.Clamp(euler.y, -max, max), Mathf.Clamp(euler.z, -max, max)) * scale;
            return new CameraOffset { Position = Vector3.zero, EulerDegrees = euler };
        }
    }

    /// <summary>First-person look: yaw/pitch with clamping, inversion and optional constraints (hiding spots, seats).</summary>
    public sealed class LookModel
    {
        private bool _hasYawConstraint;
        private float _yawCenter;
        private float _yawHalfRange;

        public float Yaw { get; private set; }

        public float Pitch { get; private set; }

        public float MinPitch { get; set; } = -85f;

        public float MaxPitch { get; set; } = 85f;

        public float Sensitivity { get; set; } = 1f;

        public bool InvertY { get; set; }

        public bool HasYawConstraint => _hasYawConstraint;

        public void SetRotation(float yaw, float pitch)
        {
            Yaw = Mathf.Repeat(yaw, 360f);
            Pitch = Mathf.Clamp(pitch, MinPitch, MaxPitch);
            ApplyConstraint();
        }

        /// <summary>Limits yaw to center ± halfRange (e.g. peeking out of a locker).</summary>
        public void ConstrainYaw(float centerYaw, float halfRangeDegrees)
        {
            _hasYawConstraint = true;
            _yawCenter = centerYaw;
            _yawHalfRange = Mathf.Clamp(halfRangeDegrees, 0f, 180f);
            ApplyConstraint();
        }

        public void ClearYawConstraint() => _hasYawConstraint = false;

        /// <summary>Applies a look delta in degrees (device scaling happens in the input reader).</summary>
        public void Apply(Vector2 deltaDegrees)
        {
            float dy = InvertY ? deltaDegrees.y : -deltaDegrees.y;
            Yaw = Mathf.Repeat(Yaw + deltaDegrees.x * Sensitivity, 360f);
            Pitch = Mathf.Clamp(Pitch + dy * Sensitivity, MinPitch, MaxPitch);
            ApplyConstraint();
        }

        private void ApplyConstraint()
        {
            if (!_hasYawConstraint)
            {
                return;
            }

            float delta = Mathf.DeltaAngle(_yawCenter, Yaw);
            if (Mathf.Abs(delta) > _yawHalfRange)
            {
                Yaw = Mathf.Repeat(_yawCenter + Mathf.Sign(delta) * _yawHalfRange, 360f);
            }
        }
    }
}
