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
}
