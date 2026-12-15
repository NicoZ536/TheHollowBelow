using System;
using System.Collections.Generic;
using HollowBelow.AI.Perception;
using HollowBelow.Core.Events;
using HollowBelow.Gameplay.Doors;
using HollowBelow.Gameplay.Hiding;
using HollowBelow.Gameplay.Progression;

using HollowBelow.Gameplay;

namespace HollowBelow.AI.Brain
{
    /// <summary>Shared AI clock (seconds since the AI system started), advanced once per frame before any brain ticks.</summary>
    public sealed class AIClock
    {
        public float Time { get; private set; }

        public void Advance(float deltaTime)
        {
            if (deltaTime > 0f)
            {
                Time += deltaTime;
            }
        }
    }

    /// <summary>World services shared by all enemies. Optional services may be null (systems degrade gracefully).</summary>
    public sealed class EnemyEnvironment
    {
        public EnemyEnvironment(AIClock clock, IPerceptionWorld world, IPlayerSignatureSource player, Func<IDamageTarget> playerDamageable)
        {
            Clock = clock ?? throw new ArgumentNullException(nameof(clock));
            World = world ?? throw new ArgumentNullException(nameof(world));
            Player = player ?? throw new ArgumentNullException(nameof(player));
            PlayerDamageable = playerDamageable ?? (() => null);
        }

        public AIClock Clock { get; }

        public float Time => Clock.Time;

        public IPerceptionWorld World { get; }

        public IPlayerSignatureSource Player { get; }

        public Func<IDamageTarget> PlayerDamageable { get; }

        public IHidingSpotRegistry HidingSpots { get; set; }

        public IOpenableRegistry Openables { get; set; }

        public PlayerTrail Trail { get; set; }

        public IDifficultyService Difficulty { get; set; }

        public IEventBus EventBus { get; set; }

        /// <summary>Player coupling 0..1 (ICouplingState); null = 0.</summary>
        public Func<float> Coupling { get; set; }

        /// <summary>Contracts CouplingThresholds.ChoirPerceivesPlayer: the Watcher always knows where the player is.</summary>
        public const float ChoirPerceivesPlayerThreshold = 0.75f;

        public float CurrentCoupling => Coupling != null ? Coupling() : 0f;

        public float PerceptionMultiplier => Difficulty?.Current.EnemyPerceptionMultiplier ?? 1f;

        public float SpeedMultiplier => Difficulty?.Current.EnemySpeedMultiplier ?? 1f;

        public float SearchDurationMultiplier => Difficulty?.Current.EnemySearchDurationMultiplier ?? 1f;

        public float HidingSpotCheckChance => Difficulty?.Current.HidingSpotCheckChance ?? 0.5f;
    }

    /// <summary>Patrol waypoints with dwell behaviour. Random order makes routes less predictable.</summary>
    public sealed class PatrolRoute
    {
        private readonly List<Vec3> _points;

        public PatrolRoute(IEnumerable<Vec3> points, bool randomOrder)
        {
            _points = new List<Vec3>(points ?? Array.Empty<Vec3>());
            RandomOrder = randomOrder;
        }

        public bool RandomOrder { get; }

        public int Count => _points.Count;

        public Vec3 this[int index] => _points[index];

        public int NextIndex(int current, Gameplay.IRandomSource random)
        {
            if (_points.Count <= 1)
            {
                return 0;
            }

            if (!RandomOrder)
            {
                return (current + 1) % _points.Count;
            }

            // Random but never the same point twice in a row.
            int next = random.Range(0, _points.Count - 1);
            return next >= current ? next + 1 : next;
        }

        /// <summary>Point farthest from <paramref name="from"/> (retreat destination fallback).</summary>
        public bool TryGetFarthest(Vec3 from, out Vec3 point)
        {
            point = default;
            float best = -1f;
            foreach (Vec3 p in _points)
            {
                float d = (p - from).sqrMagnitude;
                if (d > best)
                {
                    best = d;
                    point = p;
                }
            }

            return best >= 0f;
        }
    }
}
