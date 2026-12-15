using System;
using UnityEngine;

namespace HollowBelow.Gameplay.Player
{
    public enum PlayerStance
    {
        Standing = 0,
        Crouching = 1
    }

    public enum MovementGait
    {
        Idle = 0,

        /// <summary>Deliberately slow, quiet walking (sneak key held).</summary>
        Sneak = 1,
        Walk = 2,
        Sprint = 3
    }

    /// <summary>Per-frame input already mapped from devices. Built by the engine input reader.</summary>
    public struct MovementInput
    {
        /// <summary>x = strafe right, y = forward. Magnitude &lt;= 1 (analog sticks give partial values).</summary>
        public Vector2 Move;

        public bool SprintHeld;

        /// <summary>Edge: sprint pressed this frame (used in toggle mode).</summary>
        public bool SprintPressed;

        public bool CrouchHeld;

        /// <summary>Edge: crouch pressed this frame (used in toggle mode).</summary>
        public bool CrouchPressed;

        public bool SneakHeld;

        public bool JumpPressed;
    }

    /// <summary>Physical state reported by the character controller of the previous frame.</summary>
    public struct MovementEnvironment
    {
        public bool IsGrounded;

        /// <summary>False when there is no head room to stand up (ceiling check from the engine).</summary>
        public bool CanStand;

        /// <summary>Actual horizontal speed after collisions, m/s. Drives stride/footsteps so walking into walls is silent.</summary>
        public float ActualPlanarSpeed;

        /// <summary>Loudness multiplier of the current floor (metal grating 1.4, concrete 1, carpet/dirt 0.6, water 1.3).</summary>
        public float SurfaceNoiseMultiplier;

        /// <summary>True on the frame the controller touched ground after being airborne.</summary>
        public bool JustLanded;

        /// <summary>Downward speed at the moment of landing (positive m/s).</summary>
        public float LandingSpeed;

        public static MovementEnvironment GroundedDefault(float actualPlanarSpeed) => new MovementEnvironment
        {
            IsGrounded = true,
            CanStand = true,
            ActualPlanarSpeed = actualPlanarSpeed,
            SurfaceNoiseMultiplier = 1f
        };
    }

    /// <summary>Movement restrictions from injuries, status effects and scripted states. Produced by <see cref="Vitals.PlayerVitals"/>.</summary>
    public struct MovementImpairment
    {
        public float SpeedMultiplier;
        public bool CanSprint;
        public bool CanJump;

        /// <summary>0..1, asymmetric gait (fracture).</summary>
        public float Limp01;

        /// <summary>0..1, unsteady camera/heading (concussion).</summary>
        public float Sway01;

        public float StaminaRegenMultiplier;

        public static MovementImpairment None => new MovementImpairment
        {
            SpeedMultiplier = 1f,
            CanSprint = true,
            CanJump = true,
            Limp01 = 0f,
            Sway01 = 0f,
            StaminaRegenMultiplier = 1f
        };

        public static MovementImpairment Combine(in MovementImpairment a, in MovementImpairment b) => new MovementImpairment
        {
            SpeedMultiplier = a.SpeedMultiplier * b.SpeedMultiplier,
            CanSprint = a.CanSprint && b.CanSprint,
            CanJump = a.CanJump && b.CanJump,
            Limp01 = Mathf.Max(a.Limp01, b.Limp01),
            Sway01 = Mathf.Max(a.Sway01, b.Sway01),
            StaminaRegenMultiplier = a.StaminaRegenMultiplier * b.StaminaRegenMultiplier
        };
    }

    /// <summary>A footstep produced this frame. The engine turns it into an audio cue and (if loud enough) a NoiseEvent.</summary>
    public readonly struct FootstepInfo
    {
        public FootstepInfo(bool leftFoot, float noiseRadius, float loudness01, MovementGait gait, bool isLanding)
        {
            LeftFoot = leftFoot;
            NoiseRadius = noiseRadius;
            Loudness01 = loudness01;
            Gait = gait;
            IsLanding = isLanding;
        }

        public bool LeftFoot { get; }

        /// <summary>Meters an unoccluded listener can hear it (AI hearing input).</summary>
        public float NoiseRadius { get; }

        /// <summary>Audio volume hint 0..1.</summary>
        public float Loudness01 { get; }

        public MovementGait Gait { get; }

        public bool IsLanding { get; }
    }

    /// <summary>Tunable movement values. Serializable so the engine layer can expose them in the inspector.</summary>
    [Serializable]
    public sealed class MovementConfig
    {
        [Header("Speeds (m/s)")]
        public float WalkSpeed = 1.85f;
        public float SneakSpeed = 1.05f;
        public float CrouchSpeed = 1.15f;
        public float CrouchSneakSpeed = 0.7f;
        public float SprintSpeed = 4.1f;
        public float BackwardMultiplier = 0.7f;
        public float StrafeMultiplier = 0.85f;
        public float ExhaustedMultiplier = 0.85f;

        [Header("Acceleration (m/s²)")]
        public float Acceleration = 9f;
        public float Deceleration = 12f;
        public float AirControl = 0.15f;

        [Header("Body")]
        public float StandingHeight = 1.8f;
        public float CrouchingHeight = 1.15f;
        public float EyeOffsetFromTop = 0.12f;
        public float StanceChangeSharpness = 9f;

        [Header("Jump")]
        public float JumpHeight = 0.42f;
        public float Gravity = 9.81f;
        public float JumpStaminaCost = 0.12f;

        [Header("Stamina (normalized 0..1)")]
        public float SprintDrainPerSecond = 0.11f;
        public float RegenPerSecond = 0.16f;
        public float RegenDelaySeconds = 1.1f;
        public float ExhaustionRecoverThreshold = 0.35f;

        [Header("Stride (m per step)")]
        public float SneakStride = 0.55f;
        public float WalkStride = 0.72f;
        public float CrouchStride = 0.5f;
        public float SprintStride = 1.15f;

        [Header("Noise radius (m, on neutral floor)")]
        public float SneakNoise = 1.5f;
        public float CrouchNoise = 1.2f;
        public float CrouchSneakNoise = 0.6f;
        public float WalkNoise = 7f;
        public float SprintNoise = 16f;
        public float JumpNoise = 3f;
        public float LandingNoisePerSpeed = 2.4f;
        public float MaxLandingNoise = 20f;

        /// <summary>Breathing noise while exhausted (heard by sensitive creatures only).</summary>
        public float ExhaustedBreathNoise = 4f;

        public float StanceHeight(PlayerStance stance) => stance == PlayerStance.Crouching ? CrouchingHeight : StandingHeight;

        public float JumpVelocity => Mathf.Sqrt(2f * Gravity * Mathf.Max(0f, JumpHeight));
    }
}
