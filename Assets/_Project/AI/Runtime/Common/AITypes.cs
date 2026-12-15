using UnityEngine;

namespace HollowBelow.AI
{
    /// <summary>Observable enemy states (also drive animation, audio and the threat level).</summary>
    public enum EnemyStateId
    {
        Idle = 0,
        Patrol = 1,
        Investigate = 2,
        Search = 3,
        Stalk = 4,
        Chase = 5,
        Attack = 6,
        Retreat = 7,
        Disabled = 8
    }

    public enum CreatureKind
    {
        Listener = 0,
        Watcher = 1,
        Hunter = 2
    }

    public enum StimulusKind
    {
        Sight = 0,
        Sound = 1,

        /// <summary>Flashlight beam or a light switched on/off.</summary>
        Light = 2,

        /// <summary>A door changed since the creature last saw it.</summary>
        Door = 3,

        /// <summary>Fresh trail (footprints, blood) of the player.</summary>
        Trail = 4,

        /// <summary>Physical contact (bumping into it).</summary>
        Touch = 5,

        /// <summary>Hint from the AI director or a story command (no certainty about the player).</summary>
        Hint = 6
    }

    /// <summary>Something an enemy perceived. Strength 0..1 reflects certainty/intensity.</summary>
    public readonly struct Stimulus
    {
        public Stimulus(StimulusKind kind, Vector3 position, float strength01, float time, bool fromPlayer)
        {
            Kind = kind;
            Position = position;
            Strength01 = strength01 < 0f ? 0f : (strength01 > 1f ? 1f : strength01);
            Time = time;
            FromPlayer = fromPlayer;
        }

        public StimulusKind Kind { get; }

        public Vector3 Position { get; }

        public float Strength01 { get; }

        public float Time { get; }

        public bool FromPlayer { get; }
    }

    /// <summary>Everything AI senses need to know about the player in one snapshot (built once per perception tick).</summary>
    public struct PlayerSignature
    {
        public Vector3 Position;
        public Vector3 EyePosition;

        /// <summary>Horizontal look direction of the camera.</summary>
        public Vector3 Forward;
        public Vector3 Velocity;
        public bool IsCrouching;
        public bool IsHidden;
        public string HidingSpotId;
        public bool FlashlightOn;
        public float FlashlightIntensity01;
        public Vector3 FlashlightDirection;
        public bool IsAlive;

        /// <summary>Vertical camera field of view in degrees (horizontal is wider).</summary>
        public float CameraFovDegrees;

        /// <summary>Body center used for line-of-sight checks.</summary>
        public Vector3 Chest => new Vector3(Position.x, Position.y + (IsCrouching ? 0.7f : 1.15f), Position.z);
    }

    public interface IPlayerSignatureSource
    {
        bool TryGetSignature(out PlayerSignature signature);
    }

    /// <summary>Physics/lighting queries implemented by the engine (raycasts, light probes). Domain code never touches Unity physics.</summary>
    public interface IPerceptionWorld
    {
        /// <summary>True if nothing opaque blocks the segment (creatures and the player are ignored).</summary>
        bool HasLineOfSight(Vector3 from, Vector3 to);

        /// <summary>0 = open air, 1 = heavily occluded (several walls/closed doors) for sound propagation.</summary>
        float GetSoundOcclusion(Vector3 from, Vector3 to);

        /// <summary>Ambient light level 0..1 at a position (without the player's flashlight).</summary>
        float GetAmbientLight(Vector3 position);
    }

    /// <summary>
    /// Navigation abstraction over NavMeshAgent. Deliberately has no teleport: enemies can only move along paths.
    /// (Spawning/warping is done by the engine when the enemy is created, never by the brain.)
    /// </summary>
    public interface INavigationAgent
    {
        Vector3 Position { get; }

        Vector3 Forward { get; }

        Vector3 Velocity { get; }

        /// <summary>Maximum movement speed (m/s) set by the brain every tick.</summary>
        float Speed { get; set; }

        bool SetDestination(Vector3 destination);

        /// <summary>True while a path is being computed or followed.</summary>
        bool HasPath { get; }

        float RemainingDistance { get; }

        void Stop();

        /// <summary>Rotates in place towards a point (looking around, facing the player while frozen).</summary>
        void FaceTowards(Vector3 point, float degreesPerSecond, float deltaTime);

        /// <summary>Closest navigable point within <paramref name="maxDistance"/>.</summary>
        bool TrySamplePosition(Vector3 position, float maxDistance, out Vector3 result);

        /// <summary>True if a complete path exists.</summary>
        bool IsReachable(Vector3 destination);
    }

    /// <summary>Animation/audio/VFX side of an enemy (engine). The brain reports, the presentation decides how it looks and sounds.</summary>
    public interface IEnemyPresentation
    {
        void OnStateChanged(EnemyStateId previous, EnemyStateId current);

        /// <summary>Creature-specific pose/gesture ("listen", "freeze", "sniff", "look_around", "roar", "bash", "drag_out").</summary>
        void PlayGesture(string gestureId);

        void OnAttackPhase(string patternId, AttackPhase phase);

        /// <summary>Creature voice/sfx (cue suffix, e.g. "click", "roar"); the engine maps it to a cue id per creature.</summary>
        void PlayVocal(string vocalId, float intensity01);

        /// <summary>0..1 agitation for continuous effects (breathing rate, click frequency).</summary>
        void SetAgitation(float agitation01);
    }

    public enum AttackPhase
    {
        Windup = 0,
        Hit = 1,
        Miss = 2,
        Recovery = 3
    }

    /// <summary>Null object for tests and headless simulation.</summary>
    public sealed class NullEnemyPresentation : IEnemyPresentation
    {
        public static readonly NullEnemyPresentation Instance = new NullEnemyPresentation();

        public void OnStateChanged(EnemyStateId previous, EnemyStateId current)
        {
        }

        public void PlayGesture(string gestureId)
        {
        }

        public void OnAttackPhase(string patternId, AttackPhase phase)
        {
        }

        public void PlayVocal(string vocalId, float intensity01)
        {
        }

        public void SetAgitation(float agitation01)
        {
        }
    }
}
