using System;
using UnityEngine;

namespace HollowBelow.Contracts.Health
{
    public enum DamageType
    {
        Blunt = 0,
        Laceration = 1,
        Bite = 2,
        Fall = 3,
        Burn = 4,
        Electric = 5,
        Toxic = 6,
        Crush = 7,

        /// <summary>Scripted/story deaths (e.g. finale sequences).</summary>
        Scripted = 8
    }

    [Flags]
    public enum InjuryFlags
    {
        None = 0,
        Bleeding = 1 << 0,
        Fracture = 1 << 1,
        Concussion = 1 << 2,
        Burn = 1 << 3
    }

    public readonly struct DamageInfo
    {
        public DamageInfo(float amount, DamageType type, Vector3 point, Vector3 direction, int sourceId)
        {
            Amount = amount < 0f ? 0f : amount;
            Type = type;
            Point = point;
            Direction = direction;
            SourceId = sourceId;
        }

        /// <summary>Health points (player max health = 100).</summary>
        public float Amount { get; }

        public DamageType Type { get; }

        public Vector3 Point { get; }

        public Vector3 Direction { get; }

        /// <summary>Instance id of the damage source, 0 for environment.</summary>
        public int SourceId { get; }
    }

    /// <summary>
    /// Anything that can take damage. Player implementation: gameplay-ai.
    /// World hazards (world-environment) and enemies (gameplay-ai) call it.
    /// </summary>
    public interface IDamageable
    {
        bool IsAlive { get; }

        void ApplyDamage(in DamageInfo info);
    }

    /// <summary>Published by the player vitals system whenever health, stress or injuries change noticeably.</summary>
    public readonly struct PlayerVitalsChanged
    {
        public PlayerVitalsChanged(float health01, float stress01, InjuryFlags injuries)
        {
            Health01 = health01;
            Stress01 = stress01;
            Injuries = injuries;
        }

        public float Health01 { get; }

        /// <summary>Psychological stress 0..1 (drives perception distortions, breathing noise, audio).</summary>
        public float Stress01 { get; }

        public InjuryFlags Injuries { get; }
    }

    /// <summary>Additive stress impulse from story/world/AI (e.g. jump scare, corpse discovery).</summary>
    public readonly struct StressImpulse
    {
        public StressImpulse(float amount01, string reasonId)
        {
            Amount01 = amount01;
            ReasonId = reasonId ?? string.Empty;
        }

        /// <summary>Positive raises, negative lowers stress.</summary>
        public float Amount01 { get; }

        public string ReasonId { get; }
    }

    public readonly struct PlayerDied
    {
        public PlayerDied(DamageType cause, int sourceId)
        {
            Cause = cause;
            SourceId = sourceId;
        }

        public DamageType Cause { get; }

        public int SourceId { get; }
    }
}
