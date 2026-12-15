using System;
using System.Collections.Generic;
using HollowBelow.AI.Brain;
using HollowBelow.AI.Horror;
using HollowBelow.Core.Events;
using HollowBelow.Core.Logging;
using HollowBelow.Gameplay;

namespace HollowBelow.AI.Director
{
    /// <summary>
    /// Orchestrates all enemies (ARCHITECTURE §10.6): time-sliced perception (max N sensor updates per frame),
    /// at most <see cref="MaxActiveEnemies"/> active brains, the aggregated threat level for music/UI/saving, and
    /// pacing pressure: during build-up it nudges idle, distant creatures towards the player's general area
    /// (a vague hint, never the exact position and never a teleport); during recovery it pulls lingering ones away.
    /// </summary>
    public sealed class AIDirector
    {
        public const int MaxActiveEnemies = 4;

        private readonly List<EnemyBrain> _brains = new List<EnemyBrain>(MaxActiveEnemies);
        private readonly Dictionary<EnemyBrain, float> _idleFarTime = new Dictionary<EnemyBrain, float>();
        private readonly IEventBus _eventBus;
        private readonly AIClock _clock;
        private readonly IRandomSource _random;
        private int _perceptionCursor;
        private ThreatTier _published;
        private ThreatTier _pendingDowngrade;
        private float _downgradeTimer;

        public AIDirector(AIClock clock, IEventBus eventBus, IRandomSource random)
        {
            _clock = clock ?? throw new ArgumentNullException(nameof(clock));
            _eventBus = eventBus;
            _random = random ?? new DeterministicRandom(1);
        }

        /// <summary>Sensor updates per frame across all enemies (performance budget: 2).</summary>
        public int PerceptionUpdatesPerFrame { get; set; } = 2;

        /// <summary>Threat must stay lower this long before the published level drops (prevents music flicker).</summary>
        public float ThreatDowngradeDelay { get; set; } = 2.5f;

        /// <summary>Current pacing phase (from the horror pacing model); null = no pacing pressure.</summary>
        public Func<PacingPhase> Pacing { get; set; }

        public float MenaceHintAfterSecondsCalm { get; set; } = 150f;

        public float MenaceHintAfterSecondsBuildUp { get; set; } = 50f;

        public float MenaceDistance { get; set; } = 28f;

        public ThreatTier CurrentThreat => _published;

        public IReadOnlyList<EnemyBrain> Enemies => _brains;

        public bool Register(EnemyBrain brain)
        {
            if (brain == null || _brains.Contains(brain))
            {
                return false;
            }

            if (_brains.Count >= MaxActiveEnemies)
            {
                Log.Warning("AI", "AIDirector: more than " + MaxActiveEnemies + " active enemies requested; '" + brain.Id + "' stays dormant.");
                return false;
            }

            brain.ExternalPerceptionScheduling = true;
            _brains.Add(brain);
            _idleFarTime[brain] = 0f;
            return true;
        }

        public void Unregister(EnemyBrain brain)
        {
            if (brain == null || !_brains.Remove(brain))
            {
                return;
            }

            brain.ExternalPerceptionScheduling = false;
            _idleFarTime.Remove(brain);
        }

        public bool TryGet(string enemyId, out EnemyBrain brain)
        {
            foreach (EnemyBrain b in _brains)
            {
                if (b.Id == enemyId)
                {
                    brain = b;
                    return true;
                }
            }

            brain = null;
            return false;
        }

        /// <summary>Forwards a gameplay noise to every active enemy (each applies its own hearing model).</summary>
        public void BroadcastNoise(in NoiseSignal noise)
        {
            for (int i = 0; i < _brains.Count; i++)
            {
                _brains[i].OnNoise(noise);
            }
        }

        /// <summary>Advances the clock, runs time-sliced perception, ticks all brains and updates threat + pacing pressure.</summary>
        public void Tick(float deltaTime)
        {
            if (deltaTime <= 0f)
            {
                return;
            }

            _clock.Advance(deltaTime);
            RunSlicedPerception();
            for (int i = 0; i < _brains.Count; i++)
            {
                _brains[i].Tick(deltaTime);
            }

            UpdateThreat(deltaTime);
            ApplyPacingPressure(deltaTime);
        }

        public static ThreatTier ThreatOf(EnemyStateId state)
        {
            switch (state)
            {
                case EnemyStateId.Chase:
                case EnemyStateId.Attack:
                    return ThreatTier.Hunting;
                case EnemyStateId.Search:
                    return ThreatTier.Searching;
                case EnemyStateId.Investigate:
                case EnemyStateId.Stalk:
                    return ThreatTier.Suspicious;
                default:
                    return ThreatTier.None;
            }
        }

        private void RunSlicedPerception()
        {
            if (_brains.Count == 0)
            {
                return;
            }

            // Oldest perception first, round-robin as tie breaker: every enemy is refreshed at least every
            // ceil(count / updatesPerFrame) frames.
            int updates = Math.Min(PerceptionUpdatesPerFrame, _brains.Count);
            for (int u = 0; u < updates; u++)
            {
                EnemyBrain oldest = null;
                int oldestIndex = 0;
                for (int k = 0; k < _brains.Count; k++)
                {
                    int i = (_perceptionCursor + k) % _brains.Count;
                    EnemyBrain b = _brains[i];
                    if (oldest == null || b.PerceptionAge > oldest.PerceptionAge)
                    {
                        oldest = b;
                        oldestIndex = i;
                    }
                }

                oldest.RunPerception();
                _perceptionCursor = (oldestIndex + 1) % _brains.Count;
            }
        }

        private void UpdateThreat(float deltaTime)
        {
            ThreatTier highest = ThreatTier.None;
            for (int i = 0; i < _brains.Count; i++)
            {
                ThreatTier t = ThreatOf(_brains[i].State);
                if (t > highest)
                {
                    highest = t;
                }
            }

            if (highest > _published)
            {
                Publish(highest);
                _downgradeTimer = 0f;
                return;
            }

            if (highest == _published)
            {
                _downgradeTimer = 0f;
                return;
            }

            if (highest != _pendingDowngrade)
            {
                _pendingDowngrade = highest;
                _downgradeTimer = 0f;
            }

            _downgradeTimer += deltaTime;
            if (_downgradeTimer >= ThreatDowngradeDelay)
            {
                Publish(highest);
                _downgradeTimer = 0f;
            }
        }

        private void Publish(ThreatTier tier)
        {
            ThreatTier previous = _published;
            _published = tier;
            _eventBus?.Publish(new ThreatTierChanged(previous, tier));
        }

        private void ApplyPacingPressure(float deltaTime)
        {
            if (Pacing == null)
            {
                return;
            }

            PacingPhase phase = Pacing();
            for (int i = 0; i < _brains.Count; i++)
            {
                EnemyBrain brain = _brains[i];
                if (!brain.Profile.DirectorControlled || !brain.HasPlayer || brain.IsChaseSequence)
                {
                    continue;
                }

                bool calmState = brain.State == EnemyStateId.Patrol || brain.State == EnemyStateId.Idle;
                float distance = brain.DistanceToPlayer;

                if (phase == PacingPhase.Recovery)
                {
                    // Give the player room to breathe: a nearby creature that is not engaged withdraws.
                    if (calmState && distance < 15f)
                    {
                        brain.RequestRetreat();
                    }

                    _idleFarTime[brain] = 0f;
                    continue;
                }

                float threshold = phase == PacingPhase.BuildUp ? MenaceHintAfterSecondsBuildUp : (phase == PacingPhase.Calm ? MenaceHintAfterSecondsCalm : float.PositiveInfinity);
                if (!calmState || distance < MenaceDistance)
                {
                    _idleFarTime[brain] = 0f;
                    continue;
                }

                float idle = _idleFarTime[brain] + deltaTime;
                if (idle < threshold)
                {
                    _idleFarTime[brain] = idle;
                    continue;
                }

                _idleFarTime[brain] = 0f;
                Vec3 around = brain.Player.Position + GameplayMath.DirectionFromYaw(_random.Range(0f, 360f)) * _random.Range(8f, 18f);
                if (brain.Agent.TrySamplePosition(around, 4f, out Vec3 hint) && brain.Agent.IsReachable(hint))
                {
                    brain.Hint(hint, 0.35f);
                }
            }
        }
    }
}
