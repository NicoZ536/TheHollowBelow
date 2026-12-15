using System;
using System.Collections.Generic;
using HollowBelow.AI.Brain;
using HollowBelow.AI.Creatures;
using HollowBelow.AI.Perception;
using HollowBelow.Contracts.Health;
using HollowBelow.Contracts.Perception;
using HollowBelow.Core.Events;
using HollowBelow.Gameplay;
using HollowBelow.Gameplay.Doors;
using HollowBelow.Gameplay.Hiding;
using HollowBelow.Gameplay.Player.Vitals;
using UnityEngine;

namespace HollowBelow.AI.Tests
{
    /// <summary>Flat test world: walls are XZ segments blocking sight and damping sound; lighting is ambient + lit circles.</summary>
    public sealed class SimWorld : IPerceptionWorld
    {
        public readonly List<(Vector3 a, Vector3 b)> Walls = new List<(Vector3, Vector3)>();
        public readonly List<(Vector3 center, float radius, float level)> Lights = new List<(Vector3, float, float)>();
        public float Ambient = 0.05f;

        public void AddWall(float x1, float z1, float x2, float z2) => Walls.Add((new Vector3(x1, 0, z1), new Vector3(x2, 0, z2)));

        public bool HasLineOfSight(Vector3 from, Vector3 to) => CountWalls(from, to) == 0;

        public float GetSoundOcclusion(Vector3 from, Vector3 to) => Mathf.Clamp01(CountWalls(from, to) * 0.4f);

        public float GetAmbientLight(Vector3 position)
        {
            float level = Ambient;
            foreach (var l in Lights)
            {
                if (GameplayMath.FlatDistance(l.center, position) <= l.radius)
                {
                    level = Mathf.Max(level, l.level);
                }
            }

            return level;
        }

        private int CountWalls(Vector3 from, Vector3 to)
        {
            int n = 0;
            foreach (var w in Walls)
            {
                if (SegmentsIntersect(from.x, from.z, to.x, to.z, w.a.x, w.a.z, w.b.x, w.b.z))
                {
                    n++;
                }
            }

            return n;
        }

        private static bool SegmentsIntersect(float p1x, float p1y, float p2x, float p2y, float q1x, float q1y, float q2x, float q2y)
        {
            float d1 = Cross(q2x - q1x, q2y - q1y, p1x - q1x, p1y - q1y);
            float d2 = Cross(q2x - q1x, q2y - q1y, p2x - q1x, p2y - q1y);
            float d3 = Cross(p2x - p1x, p2y - p1y, q1x - p1x, q1y - p1y);
            float d4 = Cross(p2x - p1x, p2y - p1y, q2x - p1x, q2y - p1y);
            return ((d1 > 0 && d2 < 0) || (d1 < 0 && d2 > 0)) && ((d3 > 0 && d4 < 0) || (d3 < 0 && d4 > 0));
        }

        private static float Cross(float ax, float ay, float bx, float by) => ax * by - ay * bx;
    }

    /// <summary>Kinematic navigation: straight-line movement at Speed. Cannot jump positions — verifies no teleporting.</summary>
    public sealed class SimNavAgent : INavigationAgent
    {
        private Vector3 _destination;
        private bool _hasDestination;

        public SimNavAgent(Vector3 position, Vector3 forward)
        {
            Position = position;
            Forward = forward.normalized;
        }

        public Vector3 Position { get; private set; }

        public Vector3 Forward { get; private set; }

        public Vector3 Velocity { get; private set; }

        public float Speed { get; set; }

        public float MaxStepObserved { get; private set; }

        public float MaxSpeedObserved { get; private set; }

        public HashSet<Vector3> Unreachable { get; } = new HashSet<Vector3>();

        /// <summary>Physical blockers (closed doors): movement into a blocked point is refused.</summary>
        public Func<Vector3, bool> IsBlocked { get; set; }

        public bool HasPath => _hasDestination && GameplayMath.FlatDistance(Position, _destination) > 0.05f;

        public float RemainingDistance => _hasDestination ? GameplayMath.FlatDistance(Position, _destination) : 0f;

        public Vector3 Destination => _destination;

        public bool SetDestination(Vector3 destination)
        {
            _destination = new Vector3(destination.x, 0f, destination.z);
            _hasDestination = true;
            return true;
        }

        public void Stop()
        {
            _hasDestination = false;
            Velocity = Vector3.zero;
        }

        public void FaceTowards(Vector3 point, float degreesPerSecond, float deltaTime)
        {
            Vector3 dir = GameplayMath.Flatten(point - Position);
            if (dir.sqrMagnitude < 1e-4f)
            {
                return;
            }

            float current = GameplayMath.YawOf(Forward);
            float target = GameplayMath.YawOf(dir);
            Forward = GameplayMath.DirectionFromYaw(Mathf.MoveTowardsAngle(current, target, degreesPerSecond * deltaTime));
        }

        public bool TrySamplePosition(Vector3 position, float maxDistance, out Vector3 result)
        {
            result = new Vector3(position.x, 0f, position.z);
            return true;
        }

        public bool IsReachable(Vector3 destination) => !Unreachable.Contains(destination);

        public void Step(float deltaTime)
        {
            if (!HasPath)
            {
                Velocity = Vector3.zero;
                return;
            }

            Vector3 before = Position;
            Vector3 next = Vector3.MoveTowards(Position, _destination, Speed * deltaTime);
            if (IsBlocked != null && IsBlocked(next))
            {
                Velocity = Vector3.zero;
                return;
            }

            Position = next;
            Vector3 moved = Position - before;
            Velocity = moved / deltaTime;
            if (moved.sqrMagnitude > 1e-6f)
            {
                Forward = GameplayMath.Flatten(moved).normalized;
            }

            MaxStepObserved = Mathf.Max(MaxStepObserved, moved.magnitude);
            MaxSpeedObserved = Mathf.Max(MaxSpeedObserved, Speed);
        }
    }

    public sealed class SimPlayer : IPlayerSignatureSource
    {
        public PlayerSignature Signature = new PlayerSignature
        {
            Position = Vector3.zero,
            EyePosition = new Vector3(0f, 1.65f, 0f),
            Forward = Vector3.forward,
            FlashlightDirection = Vector3.forward,
            IsAlive = true,
            CameraFovDegrees = 70f
        };

        public PlayerVitals Vitals { get; } = new PlayerVitals(null, null, null);

        public bool Exists = true;

        public void SetPosition(Vector3 p)
        {
            Signature.Position = p;
            Signature.EyePosition = p + Vector3.up * 1.65f;
        }

        public void Look(Vector3 direction)
        {
            Signature.Forward = GameplayMath.Flatten(direction).normalized;
            Signature.FlashlightDirection = direction.normalized;
        }

        public bool TryGetSignature(out PlayerSignature signature)
        {
            Signature.IsAlive = Vitals.IsAlive;
            signature = Signature;
            return Exists;
        }
    }

    /// <summary>One enemy + world + player, stepped at 30 Hz.</summary>
    public sealed class AIScenario
    {
        public const float Dt = 1f / 30f;

        public AIScenario(CreatureProfile profile, Vector3 enemyPosition, Vector3 enemyForward, IEnumerable<Vector3> route = null, int seed = 7)
        {
            Bus = new EventBus();
            Clock = new AIClock();
            World = new SimWorld();
            Player = new SimPlayer();
            Agent = new SimNavAgent(enemyPosition, enemyForward);
            Hiding = new HidingSpotRegistry();
            Doors = new OpenableRegistry();
            Trail = new PlayerTrail();
            Environment = new EnemyEnvironment(Clock, World, Player, () => Player.Vitals)
            {
                EventBus = Bus,
                HidingSpots = Hiding,
                Openables = Doors,
                Trail = Trail
            };
            Brain = new EnemyBrain("enemy.test", profile, CreatureBehaviour.Create(profile.Kind), Agent, Environment, null,
                new DeterministicRandom(seed), new PatrolRoute(route, false), enemyPosition);
            Bus.Subscribe<NoiseEvent>(n => Brain.OnNoise(n));
            Agent.IsBlocked = p =>
            {
                foreach (OpenableModel door in Doors.All)
                {
                    if (!door.IsPassable && GameplayMath.FlatDistance(p, door.Position) < 0.6f)
                    {
                        return true;
                    }
                }

                return false;
            };
            Bus.Subscribe<StressImpulse>(s => StressReceived += s.Amount01);
        }

        public EventBus Bus { get; }

        public AIClock Clock { get; }

        public SimWorld World { get; }

        public SimPlayer Player { get; }

        public SimNavAgent Agent { get; }

        public HidingSpotRegistry Hiding { get; }

        public OpenableRegistry Doors { get; }

        public PlayerTrail Trail { get; }

        public EnemyEnvironment Environment { get; }

        public EnemyBrain Brain { get; }

        public float StressReceived { get; private set; }

        public void Noise(Vector3 position, float radius, NoiseCategory category = NoiseCategory.Footstep, bool fromPlayer = true) =>
            Bus.Publish(new NoiseEvent(position, radius, category, 99, fromPlayer));

        /// <summary>Runs until the predicate is true or the time is up. Returns elapsed seconds or -1.</summary>
        public float RunUntil(Func<bool> condition, float maxSeconds, Action perStep = null)
        {
            float t = 0f;
            while (t < maxSeconds)
            {
                Step(perStep);
                t += Dt;
                if (condition())
                {
                    return t;
                }
            }

            return -1f;
        }

        public void Run(float seconds, Action perStep = null)
        {
            int steps = Mathf.CeilToInt(seconds / Dt);
            for (int i = 0; i < steps; i++)
            {
                Step(perStep);
            }
        }

        private void Step(Action perStep)
        {
            perStep?.Invoke();
            Clock.Advance(Dt);
            Trail.Record(Player.Signature.Position, Clock.Time, false);
            foreach (OpenableModel door in Doors.All)
            {
                door.Tick(Dt);
            }

            foreach (HidingSpotModel spot in Hiding.All)
            {
                spot.Tick(Dt, 0f, out _);
            }

            Brain.Tick(Dt);
            Agent.Step(Dt);
            Player.Vitals.Tick(Dt);
        }
    }
}
