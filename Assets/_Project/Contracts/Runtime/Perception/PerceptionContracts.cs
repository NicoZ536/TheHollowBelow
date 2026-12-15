using UnityEngine;

namespace HollowBelow.Contracts.Perception
{
    public enum NoiseCategory
    {
        Footstep = 0,
        Sprint = 1,
        Landing = 2,
        ObjectImpact = 3,
        Door = 4,
        Breathing = 5,
        Voice = 6,
        Machinery = 7,
        Distraction = 8,
        Scripted = 9
    }

    /// <summary>
    /// A sound that AI can hear. Published on the event bus by any system that makes gameplay-relevant noise
    /// (player footsteps, thrown objects, doors, machinery, scripted story sounds).
    /// Purely audible SFX without gameplay meaning are NOT published.
    /// Consumer: gameplay-ai perception (applies occlusion/attenuation).
    /// </summary>
    public readonly struct NoiseEvent
    {
        public NoiseEvent(Vector3 position, float radiusMeters, NoiseCategory category, int sourceId, bool fromPlayer)
        {
            Position = position;
            RadiusMeters = radiusMeters < 0f ? 0f : radiusMeters;
            Category = category;
            SourceId = sourceId;
            FromPlayer = fromPlayer;
        }

        public Vector3 Position { get; }

        /// <summary>Unoccluded audible radius in meters (calibration table in docs/systems/ai.md).</summary>
        public float RadiusMeters { get; }

        public NoiseCategory Category { get; }

        public int SourceId { get; }

        public bool FromPlayer { get; }
    }

    public enum ThreatLevel
    {
        None = 0,
        Suspicious = 1,
        Searching = 2,
        Hunting = 3
    }

    /// <summary>Highest current AI alert state toward the player. Published by the AI director on change; consumed by music/audio/UI.</summary>
    public readonly struct ThreatLevelChanged
    {
        public ThreatLevelChanged(ThreatLevel previous, ThreatLevel current)
        {
            Previous = previous;
            Current = current;
        }

        public ThreatLevel Previous { get; }

        public ThreatLevel Current { get; }
    }

    /// <summary>
    /// Nearest active enemy to the player, published by the AI director (gameplay-ai) at most 4 Hz and only when the
    /// enemy changes or the distance crosses a 1 m bucket. Consumers: story-audio (Hunter radio interference on the
    /// player's radio, music proximity), rendering (proximity effects). Enemy ids: <c>Contracts.Ids.EnemyIds</c>.
    /// </summary>
    public readonly struct NearestEnemyChanged
    {
        public NearestEnemyChanged(bool hasEnemy, string enemyId, float distanceMeters, bool hasLineOfSight)
        {
            HasEnemy = hasEnemy;
            EnemyId = enemyId ?? string.Empty;
            DistanceMeters = distanceMeters < 0f ? 0f : distanceMeters;
            HasLineOfSight = hasLineOfSight;
        }

        public bool HasEnemy { get; }

        public string EnemyId { get; }

        public float DistanceMeters { get; }

        public bool HasLineOfSight { get; }
    }

    /// <summary>Observable enemy behaviour (mirrors gameplay-ai's brain states; values are stable).</summary>
    public enum EnemyBehaviourState
    {
        Idle = 0,
        Patrol = 1,
        Investigate = 2,
        Search = 3,
        Stalk = 4,
        Chase = 5,
        Attack = 6,
        Retreat = 7,
        Disabled = 8,

        /// <summary>Standing still and listening (Listener holds its breath: no breathing/vocals).</summary>
        Listen = 9
    }

    /// <summary>
    /// Published by gameplay-ai whenever an enemy changes behaviour state (and once on spawn with Previous = Current).
    /// story-audio drives creature breathing/vocalisation layers from it (ADR-029); locomotion sounds (footsteps, impacts)
    /// are played by gameplay-ai via IAudioCueService. <see cref="Follow"/> is the enemy's audio anchor transform.
    /// </summary>
    public readonly struct EnemyStateChanged
    {
        public EnemyStateChanged(int instanceId, string archetypeId, EnemyBehaviourState previous, EnemyBehaviourState current, Transform follow)
        {
            InstanceId = instanceId;
            ArchetypeId = archetypeId ?? string.Empty;
            Previous = previous;
            Current = current;
            Follow = follow;
        }

        /// <summary>Stable for the lifetime of the enemy instance (Unity instance id).</summary>
        public int InstanceId { get; }

        /// <summary><c>Contracts.Ids.EnemyIds</c> value, e.g. "enemy.listener".</summary>
        public string ArchetypeId { get; }

        public EnemyBehaviourState Previous { get; }

        public EnemyBehaviourState Current { get; }

        public Transform Follow { get; }
    }

    /// <summary>Pacing phase of the horror loop (GDD §2.2).</summary>
    public enum TensionPhase
    {
        Calm = 0,
        BuildUp = 1,
        Peak = 2,
        Relief = 3
    }

    /// <summary>
    /// Authoritative pacing state, published by gameplay-ai's tension model on phase change (ADR-029).
    /// story-audio's HorrorDirector schedules phantom/ambiguous audio events inside the budget of the current phase;
    /// music follows phase + threat level. No other session runs its own pacing model.
    /// </summary>
    public readonly struct TensionPhaseChanged
    {
        public TensionPhaseChanged(TensionPhase previous, TensionPhase current, float intensity01)
        {
            Previous = previous;
            Current = current;
            Intensity01 = intensity01 < 0f ? 0f : (intensity01 > 1f ? 1f : intensity01);
        }

        public TensionPhase Previous { get; }

        public TensionPhase Current { get; }

        /// <summary>Continuous tension within the phase, 0..1.</summary>
        public float Intensity01 { get; }
    }
}
