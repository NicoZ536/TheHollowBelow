using System;
using HollowBelow.Contracts.Health;
using HollowBelow.Contracts.Perception;
using UnityEngine;

namespace HollowBelow.AI
{
    [Serializable]
    public sealed class SensesConfig
    {
        [Header("Sight")]
        public bool SightEnabled = true;
        public float SightRange = 18f;

        /// <summary>Range at which an unlit, non-moving player is still seen.</summary>
        public float DarkVisionRange = 5f;

        /// <summary>Inside this range and the view cone the player is detected almost instantly.</summary>
        public float NearSightRange = 3.5f;
        public float FieldOfViewDegrees = 110f;
        public float PeripheralFieldOfViewDegrees = 170f;
        public float PeripheralFactor = 0.35f;
        public float EyeHeight = 1.7f;

        [Header("Hearing")]
        public float HearingMultiplier = 1f;

        /// <summary>Per NoiseCategory multipliers (index = (int)NoiseCategory). Missing entries count as 1.</summary>
        public float[] CategoryMultipliers = Array.Empty<float>();
        public float HearingThreshold = 0.05f;

        [Header("Light")]
        public bool NoticesLight = true;
        public float LightNoticeRange = 25f;
        public float BeamConeDegrees = 22f;

        [Header("Touch")]
        public float TouchRange = 1.1f;

        public float CategoryMultiplier(NoiseCategory category)
        {
            int i = (int)category;
            return CategoryMultipliers != null && i < CategoryMultipliers.Length && CategoryMultipliers[i] > 0f ? CategoryMultipliers[i] : 1f;
        }
    }

    [Serializable]
    public sealed class AwarenessConfig
    {
        /// <summary>Suspicion gained per second at full visibility.</summary>
        public float SightGainPerSecond = 1.8f;
        public float SoundGainFactor = 0.6f;
        public float LightGain = 0.35f;
        public float DoorGain = 0.4f;
        public float TouchGain = 1f;

        /// <summary>Highest suspicion sounds alone can cause (unless SoundCanConfirm).</summary>
        public float SoundCap = 0.85f;
        public bool SoundCanConfirm;

        public float DecayDelaySeconds = 3f;
        public float DecayPerSecond = 0.07f;

        public float SuspiciousThreshold = 0.2f;
        public float AlarmedThreshold = 0.55f;
    }

    [Serializable]
    public sealed class AttackPattern
    {
        public string Id = "strike";
        public float Range = 1.8f;
        public float WindupSeconds = 0.5f;
        public float RecoverySeconds = 0.8f;
        public float Damage = 25f;
        public DamageType DamageType = DamageType.Laceration;
        public float StressImpulse = 0.25f;
        public float CameraImpulse = 0.7f;

        /// <summary>Number of hits in the combo (each with its own windup).</summary>
        public int Hits = 1;

        /// <summary>Only allowed while the player does not look at the creature (Watcher).</summary>
        public bool RequiresUnobserved;

        /// <summary>Can pull the player out of a hiding spot.</summary>
        public bool CanGrabFromHiding;
    }

    /// <summary>
    /// Complete numeric description of a creature. Creature behaviour classes add logic; the profile holds tuning.
    /// </summary>
    [Serializable]
    public sealed class CreatureProfile
    {
        public CreatureKind Kind;
        public SensesConfig Senses = new SensesConfig();
        public AwarenessConfig Awareness = new AwarenessConfig();

        [Header("Speeds (m/s)")]
        public float PatrolSpeed = 1.2f;
        public float InvestigateSpeed = 1.6f;
        public float SearchSpeed = 1.9f;
        public float StalkSpeed = 1.5f;
        public float ChaseSpeed = 4.3f;
        public float RetreatSpeed = 3f;

        /// <summary>±fraction of slow speed variation (organic pacing).</summary>
        public float SpeedVariation = 0.12f;

        [Header("Timing (s)")]
        public float LoseSightSeconds = 4f;
        public float SearchDurationSeconds = 40f;
        public float RetreatRestSeconds = 25f;
        public float PatrolDwellMin = 2f;
        public float PatrolDwellMax = 7f;

        [Header("Search")]
        public float SearchRadius = 10f;
        public int SearchPoints = 6;
        public bool TracksTrail;
        public float TrailMaxAgeSeconds = 30f;
        public bool ChecksHidingSpots = true;

        [Header("Doors")]
        public bool CanOpenDoors = true;
        public float DoorBreakForcePerHit;
        public float DoorBreakInterval = 1.2f;

        [Header("Combat")]
        public AttackPattern Attack = new AttackPattern();

        /// <summary>Director may guide this creature towards the player's general area.</summary>
        public bool DirectorControlled = true;

        public float SpeedFor(EnemyStateId state)
        {
            switch (state)
            {
                case EnemyStateId.Patrol:
                    return PatrolSpeed;
                case EnemyStateId.Investigate:
                    return InvestigateSpeed;
                case EnemyStateId.Search:
                    return SearchSpeed;
                case EnemyStateId.Stalk:
                    return StalkSpeed;
                case EnemyStateId.Chase:
                    return ChaseSpeed;
                case EnemyStateId.Retreat:
                    return RetreatSpeed;
                default:
                    return 0f;
            }
        }

        public static float[] Categories(float footstep, float sprint, float landing, float impact, float door, float breathing, float voice, float machinery, float distraction, float scripted) =>
            new[] { footstep, sprint, landing, impact, door, breathing, voice, machinery, distraction, scripted };

        /// <summary>Blind, hyper-acute hearing, slow and deliberate, lunges at sounds.</summary>
        public static CreatureProfile DefaultListener() => new CreatureProfile
        {
            Kind = CreatureKind.Listener,
            Senses = new SensesConfig
            {
                SightEnabled = false,
                NoticesLight = false,
                HearingMultiplier = 1.8f,
                CategoryMultipliers = Categories(1.3f, 1.2f, 1.2f, 1.4f, 1f, 2.5f, 1.5f, 0.6f, 1.6f, 1f),
                HearingThreshold = 0.03f,
                TouchRange = 0.7f
            },
            Awareness = new AwarenessConfig { SoundGainFactor = 0.9f, SoundCanConfirm = true, SoundCap = 1f, DecayDelaySeconds = 4f, DecayPerSecond = 0.09f },
            PatrolSpeed = 0.8f,
            InvestigateSpeed = 1.0f,
            SearchSpeed = 1.1f,
            StalkSpeed = 0.9f,
            ChaseSpeed = 4.6f,
            RetreatSpeed = 2f,
            LoseSightSeconds = 3f,
            SearchDurationSeconds = 25f,
            SearchRadius = 5f,
            SearchPoints = 4,
            TracksTrail = false,
            ChecksHidingSpots = false,
            CanOpenDoors = true,
            Attack = new AttackPattern { Id = "grab", Range = 1.6f, WindupSeconds = 0.55f, RecoverySeconds = 1.6f, Damage = 45f, DamageType = DamageType.Bite, StressImpulse = 0.4f, CameraImpulse = 0.9f, CanGrabFromHiding = false }
        };

        /// <summary>Moves only unobserved, watches from darkness, attacks from behind, retreats from light.</summary>
        public static CreatureProfile DefaultWatcher() => new CreatureProfile
        {
            Kind = CreatureKind.Watcher,
            Senses = new SensesConfig
            {
                SightRange = 26f,
                DarkVisionRange = 14f,
                NearSightRange = 6f,
                FieldOfViewDegrees = 150f,
                PeripheralFieldOfViewDegrees = 220f,
                HearingMultiplier = 0.6f,
                NoticesLight = true
            },
            Awareness = new AwarenessConfig { SightGainPerSecond = 1.2f, DecayDelaySeconds = 8f, DecayPerSecond = 0.04f },
            PatrolSpeed = 1.4f,
            InvestigateSpeed = 2.2f,
            SearchSpeed = 2.5f,
            StalkSpeed = 5f,
            ChaseSpeed = 5f,
            RetreatSpeed = 5.5f,
            SpeedVariation = 0.05f,
            LoseSightSeconds = 10f,
            SearchDurationSeconds = 60f,
            SearchRadius = 14f,
            TracksTrail = false,
            ChecksHidingSpots = false,
            CanOpenDoors = true,
            RetreatRestSeconds = 45f,
            Attack = new AttackPattern { Id = "embrace", Range = 1.5f, WindupSeconds = 0.35f, RecoverySeconds = 0.5f, Damage = 55f, DamageType = DamageType.Blunt, StressImpulse = 0.6f, CameraImpulse = 1f, RequiresUnobserved = true }
        };

        /// <summary>Aggressive pursuer: sight + hearing, fast chases, breaks doors, tracks trails.</summary>
        public static CreatureProfile DefaultHunter() => new CreatureProfile
        {
            Kind = CreatureKind.Hunter,
            Senses = new SensesConfig
            {
                SightRange = 22f,
                DarkVisionRange = 6f,
                NearSightRange = 4f,
                FieldOfViewDegrees = 120f,
                HearingMultiplier = 1.2f,
                NoticesLight = true
            },
            Awareness = new AwarenessConfig { SightGainPerSecond = 2.2f, DecayDelaySeconds = 4f, DecayPerSecond = 0.06f },
            PatrolSpeed = 1.5f,
            InvestigateSpeed = 2.4f,
            SearchSpeed = 2.6f,
            StalkSpeed = 1.6f,
            ChaseSpeed = 4.4f,
            RetreatSpeed = 3.2f,
            LoseSightSeconds = 5f,
            SearchDurationSeconds = 45f,
            SearchRadius = 12f,
            SearchPoints = 7,
            TracksTrail = true,
            TrailMaxAgeSeconds = 40f,
            ChecksHidingSpots = true,
            CanOpenDoors = true,
            DoorBreakForcePerHit = 1f,
            DoorBreakInterval = 1.1f,
            Attack = new AttackPattern { Id = "strike_combo", Range = 2f, WindupSeconds = 0.45f, RecoverySeconds = 0.9f, Damage = 22f, DamageType = DamageType.Laceration, Hits = 2, StressImpulse = 0.3f, CameraImpulse = 0.8f, CanGrabFromHiding = true }
        };
    }
}
