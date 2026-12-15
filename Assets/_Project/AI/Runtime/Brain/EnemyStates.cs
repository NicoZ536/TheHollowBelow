using System.Collections.Generic;
using HollowBelow.AI.Perception;
using HollowBelow.Gameplay;
using UnityEngine;

namespace HollowBelow.AI.Brain
{
    /// <summary>Base class of the enemy state behaviours. States only steer via the brain/agent; transitions are decided by the brain.</summary>
    public abstract class EnemyState
    {
        public abstract EnemyStateId Id { get; }

        /// <summary>The state has completed its purpose (search exhausted, investigation done, retreat rested).</summary>
        public bool IsFinished { get; protected set; }

        /// <summary>Re-enter even if the brain stays in this state (e.g. new search center).</summary>
        public bool RequestRestart { get; set; }

        public virtual void Enter(EnemyBrain brain)
        {
            IsFinished = false;
        }

        public abstract void Tick(EnemyBrain brain, float deltaTime);

        public virtual void Exit(EnemyBrain brain)
        {
        }

        /// <summary>Looks around in place: turns to random headings with pauses (used while dwelling).</summary>
        protected sealed class LookAround
        {
            private float _timer;
            private Vector3 _focus;

            public void Begin(EnemyBrain brain)
            {
                _timer = 0f;
                PickFocus(brain);
                brain.Presentation.PlayGesture("look_around");
            }

            public void Tick(EnemyBrain brain, float deltaTime)
            {
                _timer -= deltaTime;
                if (_timer <= 0f)
                {
                    PickFocus(brain);
                }

                brain.Agent.FaceTowards(_focus, 120f, deltaTime);
            }

            private void PickFocus(EnemyBrain brain)
            {
                _timer = brain.Random.Range(0.8f, 1.8f);
                float yaw = GameplayMath.YawOf(brain.Agent.Forward) + brain.Random.Range(-110f, 110f);
                _focus = brain.Agent.Position + GameplayMath.DirectionFromYaw(yaw) * 3f;
            }
        }
    }

    public sealed class IdleState : EnemyState
    {
        private float _duration;
        private float _gestureTimer;

        public override EnemyStateId Id => EnemyStateId.Idle;

        public override void Enter(EnemyBrain brain)
        {
            base.Enter(brain);
            brain.Agent.Stop();
            _duration = brain.Random.Range(4f, 10f);
            _gestureTimer = brain.Random.Range(2f, 5f);
        }

        public override void Tick(EnemyBrain brain, float deltaTime)
        {
            _gestureTimer -= deltaTime;
            if (_gestureTimer <= 0f)
            {
                _gestureTimer = brain.Random.Range(3f, 7f);
                brain.Presentation.PlayGesture("idle_variant");
            }

            if (brain.StateTime >= _duration)
            {
                IsFinished = true;
            }
        }
    }

    /// <summary>Walks a route with random dwell times, small positional variation and occasional detours.</summary>
    public sealed class PatrolState : EnemyState
    {
        private readonly LookAround _look = new LookAround();
        private int _index = -1;
        private bool _dwelling;
        private float _dwellTimer;
        private Vector3 _target;

        public override EnemyStateId Id => EnemyStateId.Patrol;

        public override void Enter(EnemyBrain brain)
        {
            base.Enter(brain);
            if (brain.Route.Count == 0)
            {
                IsFinished = true;
                return;
            }

            // Resume at the closest waypoint instead of always restarting the route.
            if (_index < 0 || brain.PreviousState != EnemyStateId.Patrol)
            {
                float best = float.MaxValue;
                for (int i = 0; i < brain.Route.Count; i++)
                {
                    float d = (brain.Route[i] - brain.Agent.Position).sqrMagnitude;
                    if (d < best)
                    {
                        best = d;
                        _index = i;
                    }
                }
            }

            GoTo(brain, _index);
        }

        public override void Tick(EnemyBrain brain, float deltaTime)
        {
            if (brain.Route.Count == 0)
            {
                return;
            }

            if (_dwelling)
            {
                _look.Tick(brain, deltaTime);
                _dwellTimer -= deltaTime;
                if (_dwellTimer <= 0f)
                {
                    _dwelling = false;
                    // Occasional detour to a random nearby point keeps routes from feeling scripted.
                    if (brain.Random.Chance(0.2f) && brain.Agent.TrySamplePosition(RandomRing(brain, 3f, 7f), 2f, out Vector3 detour))
                    {
                        _target = detour;
                        brain.MoveTo(_target, EnemyStateId.Patrol);
                        return;
                    }

                    GoTo(brain, brain.Route.NextIndex(_index, brain.Random));
                }

                return;
            }

            brain.MoveTo(_target, EnemyStateId.Patrol);
            if (brain.HasArrived(0.5f))
            {
                _dwelling = true;
                _dwellTimer = brain.Random.Range(brain.Profile.PatrolDwellMin, brain.Profile.PatrolDwellMax);
                brain.Agent.Stop();
                _look.Begin(brain);
            }
        }

        private void GoTo(EnemyBrain brain, int index)
        {
            _index = index;
            Vector3 waypoint = brain.Route[index];
            Vector3 offset = new Vector3(brain.Random.Range(-0.7f, 0.7f), 0f, brain.Random.Range(-0.7f, 0.7f));
            _target = brain.Agent.TrySamplePosition(waypoint + offset, 1f, out Vector3 sampled) ? sampled : waypoint;
            brain.MoveTo(_target, EnemyStateId.Patrol);
        }

        private static Vector3 RandomRing(EnemyBrain brain, float min, float max)
        {
            float yaw = brain.Random.Range(0f, 360f);
            return brain.Agent.Position + GameplayMath.DirectionFromYaw(yaw) * brain.Random.Range(min, max);
        }
    }

    /// <summary>Goes to where something was noticed, then looks around. New, stronger clues redirect it.</summary>
    public sealed class InvestigateState : EnemyState
    {
        private readonly LookAround _look = new LookAround();
        private Vector3 _target;
        private bool _looking;
        private float _lookTimer;
        private float _stimulusTime;

        public override EnemyStateId Id => EnemyStateId.Investigate;

        public override void Enter(EnemyBrain brain)
        {
            base.Enter(brain);
            Retarget(brain);
            brain.Presentation.PlayVocal("curious", brain.Awareness.Suspicion01);
        }

        public override void Tick(EnemyBrain brain, float deltaTime)
        {
            if (brain.Awareness.HasPendingStimulus && brain.Awareness.PendingStimulus.Time > _stimulusTime)
            {
                Retarget(brain);
            }

            if (_looking)
            {
                _look.Tick(brain, deltaTime);
                _lookTimer -= deltaTime;
                if (_lookTimer <= 0f)
                {
                    IsFinished = true;
                    brain.Awareness.CalmDown(brain.Profile.Awareness.SuspiciousThreshold * 0.9f);
                }

                return;
            }

            brain.MoveTo(_target, EnemyStateId.Investigate);
            if (brain.HasArrived(1f))
            {
                brain.Agent.Stop();
                _looking = true;
                _lookTimer = brain.Random.Range(2f, 4.5f);
                _look.Begin(brain);
            }
        }

        private void Retarget(EnemyBrain brain)
        {
            Stimulus s = brain.Awareness.PendingStimulus;
            brain.Awareness.ConsumePendingStimulus();
            _stimulusTime = s.Time;
            Vector3 raw = brain.Awareness.HasLastKnownPosition && s.Kind == StimulusKind.Sight ? brain.Awareness.LastKnownPosition : s.Position;
            _target = brain.Agent.TrySamplePosition(raw, 3f, out Vector3 sampled) ? sampled : raw;
            _looking = false;
            IsFinished = false;
        }
    }

    /// <summary>Systematic search around the last known position (see <see cref="SearchPlanner"/>). Gives up after a while.</summary>
    public sealed class SearchState : EnemyState
    {
        private readonly Queue<SearchPoint> _points = new Queue<SearchPoint>();
        private readonly LookAround _look = new LookAround();
        private SearchPoint _current;
        private bool _hasCurrent;
        private bool _dwelling;
        private float _dwellTimer;
        private float _duration;
        private Vector3 _center;
        private float _radius;
        private float _lastStimulusTime;
        private int _rebuilds;

        public override EnemyStateId Id => EnemyStateId.Search;

        public int RemainingPoints => _points.Count + (_hasCurrent ? 1 : 0);

        public SearchPoint? CurrentPoint => _hasCurrent ? _current : (SearchPoint?)null;

        public override void Enter(EnemyBrain brain)
        {
            base.Enter(brain);
            _duration = brain.Profile.SearchDurationSeconds * brain.Environment.SearchDurationMultiplier;
            _rebuilds = 0;
            _radius = brain.Profile.SearchRadius;
            Build(brain);
            brain.Presentation.PlayVocal("search", 0.6f);
        }

        public override void Tick(EnemyBrain brain, float deltaTime)
        {
            // Fresh evidence moves the search (without resetting the give-up timer completely).
            if (brain.Awareness.HasPendingStimulus && brain.Awareness.PendingStimulus.Time > _lastStimulusTime + 0.5f
                && brain.Awareness.PendingStimulus.Strength01 >= 0.3f)
            {
                _duration = Mathf.Max(_duration, brain.StateTime + brain.Profile.SearchDurationSeconds * 0.5f);
                Build(brain);
            }

            if (brain.StateTime >= _duration)
            {
                GiveUp(brain);
                return;
            }

            if (!_hasCurrent)
            {
                if (_points.Count == 0)
                {
                    if (_rebuilds >= 2)
                    {
                        GiveUp(brain);
                        return;
                    }

                    _radius *= 1.4f;
                    _rebuilds++;
                    brain.SearchPlanner.Build(brain, _center, Vector3.zero, _radius, _points);
                    // The center itself was already checked.
                    if (_points.Count > 0 && _points.Peek().Kind == SearchPointKind.LastKnownPosition)
                    {
                        _points.Dequeue();
                    }

                    if (_points.Count == 0)
                    {
                        GiveUp(brain);
                        return;
                    }
                }

                _current = _points.Dequeue();
                _hasCurrent = true;
                _dwelling = false;
            }

            if (_dwelling)
            {
                _look.Tick(brain, deltaTime);
                _dwellTimer -= deltaTime;
                if (_dwellTimer <= 0f)
                {
                    _hasCurrent = false;
                }

                return;
            }

            brain.MoveTo(_current.Position, EnemyStateId.Search);
            if (brain.HasArrived(_current.Kind == SearchPointKind.Trail ? 1.2f : 0.7f))
            {
                Arrive(brain);
            }
        }

        private void Arrive(EnemyBrain brain)
        {
            brain.Agent.Stop();
            if (_current.Kind == SearchPointKind.HidingSpot && _current.Spot != null)
            {
                brain.Presentation.PlayGesture("check_hiding");
                if (_current.Spot.Search(brain.Time))
                {
                    brain.PlayerFoundIn = _current.Spot;
                    brain.Presentation.PlayGesture("drag_out");
                    _hasCurrent = false;
                    return;
                }
            }

            if (_current.DwellSeconds <= 0f)
            {
                _hasCurrent = false;
                return;
            }

            _dwelling = true;
            _dwellTimer = _current.DwellSeconds;
            _look.Begin(brain);
        }

        private void Build(EnemyBrain brain)
        {
            AwarenessModel awareness = brain.Awareness;
            if (awareness.HasPendingStimulus)
            {
                _lastStimulusTime = awareness.PendingStimulus.Time;
            }

            _center = awareness.HasLastKnownPosition ? awareness.LastKnownPosition
                : (awareness.HasPendingStimulus ? awareness.PendingStimulus.Position : brain.Agent.Position);
            awareness.ConsumePendingStimulus();
            brain.SearchPlanner.Build(brain, _center, awareness.LastKnownVelocity, _radius, _points);
            _hasCurrent = false;
        }

        private void GiveUp(EnemyBrain brain)
        {
            IsFinished = true;
            _points.Clear();
            _hasCurrent = false;
            brain.Awareness.CalmDown(0.12f);
            brain.Presentation.PlayVocal("give_up", 0.3f);
        }
    }

    /// <summary>Pursuit: heads for where the player will be (short prediction), falls back to the last known position.</summary>
    public sealed class ChaseState : EnemyState
    {
        private float _repathTimer;

        public override EnemyStateId Id => EnemyStateId.Chase;

        public override void Enter(EnemyBrain brain)
        {
            base.Enter(brain);
            _repathTimer = 0f;
            if (brain.PreviousState != EnemyStateId.Attack)
            {
                brain.Presentation.PlayVocal("alert", 1f);
                brain.Presentation.PlayGesture("detect");
            }
        }

        public override void Tick(EnemyBrain brain, float deltaTime)
        {
            _repathTimer -= deltaTime;
            if (_repathTimer > 0f)
            {
                return;
            }

            _repathTimer = 0.2f;
            AwarenessModel awareness = brain.Awareness;
            Vector3 target = awareness.LastKnownPosition;
            if (awareness.HasVisual || brain.IsChaseSequence)
            {
                Vector3 position = brain.HasPlayer ? brain.Player.Position : awareness.LastKnownPosition;
                Vector3 velocity = brain.HasPlayer ? GameplayMath.Flatten(brain.Player.Velocity) : Vector3.zero;
                float distance = Vector3.Distance(brain.Agent.Position, position);
                float lead = Mathf.Min(0.8f, distance / Mathf.Max(1f, brain.Profile.ChaseSpeed));
                target = position + velocity * lead;
            }
            else
            {
                // Lost sight: carry on in the direction the player was heading for a moment.
                target += GameplayMath.Flatten(awareness.LastKnownVelocity) * 0.6f;
            }

            if (brain.Agent.TrySamplePosition(target, 2.5f, out Vector3 sampled))
            {
                target = sampled;
            }

            brain.MoveTo(target, EnemyStateId.Chase);
            if (brain.IsChaseSequence)
            {
                brain.Agent.Speed = brain.CurrentMoveSpeed(EnemyStateId.Chase) * RubberBand(brain.DistanceToPlayer);
            }
        }

        /// <summary>Scripted chases stay tense but fair: catch up when far, ease off when very close.</summary>
        public static float RubberBand(float distance)
        {
            if (float.IsInfinity(distance))
            {
                return 1f;
            }

            if (distance > 15f)
            {
                return 1.25f;
            }

            if (distance < 4f)
            {
                return 0.88f;
            }

            return 1f;
        }
    }

    /// <summary>Windup → hit check (per combo hit) → recovery. The player can dodge by leaving the range before the hit.</summary>
    public sealed class AttackState : EnemyState
    {
        private enum Phase
        {
            Windup,
            Recovery
        }

        private Phase _phase;
        private float _timer;
        private int _hitsDone;
        private bool _anyHit;

        public override EnemyStateId Id => EnemyStateId.Attack;

        public bool LastAttackHit => _anyHit;

        public override void Enter(EnemyBrain brain)
        {
            base.Enter(brain);
            brain.Agent.Stop();
            _phase = Phase.Windup;
            _timer = brain.Profile.Attack.WindupSeconds;
            _hitsDone = 0;
            _anyHit = false;
            brain.Presentation.OnAttackPhase(brain.Profile.Attack.Id, AttackPhase.Windup);
        }

        public override void Tick(EnemyBrain brain, float deltaTime)
        {
            AttackPattern pattern = brain.Profile.Attack;
            if (brain.HasPlayer && _phase == Phase.Windup)
            {
                brain.Agent.FaceTowards(brain.Player.Position, 360f, deltaTime);
            }

            _timer -= deltaTime;
            if (_timer > 0f)
            {
                return;
            }

            if (_phase == Phase.Windup)
            {
                bool hit = brain.TryHitPlayer(pattern);
                _anyHit |= hit;
                _hitsDone++;
                brain.Presentation.OnAttackPhase(pattern.Id, hit ? AttackPhase.Hit : AttackPhase.Miss);
                if (hit && _hitsDone < Mathf.Max(1, pattern.Hits) && brain.HasPlayer && brain.Player.IsAlive)
                {
                    _timer = pattern.WindupSeconds * 0.7f;
                    brain.Presentation.OnAttackPhase(pattern.Id, AttackPhase.Windup);
                    return;
                }

                _phase = Phase.Recovery;
                _timer = pattern.RecoverySeconds * (hit ? 1f : 1.3f);
                brain.Presentation.OnAttackPhase(pattern.Id, AttackPhase.Recovery);
                return;
            }

            IsFinished = true;
            brain.PlayerFoundIn = null;
            brain.Behaviour.OnAttackFinished(brain, _anyHit);
        }
    }

    /// <summary>Withdraws to its lair, rests out of sight, then returns to normal behaviour.</summary>
    public sealed class RetreatState : EnemyState
    {
        private bool _resting;
        private float _restTimer;
        private Vector3 _target;

        public override EnemyStateId Id => EnemyStateId.Retreat;

        public override void Enter(EnemyBrain brain)
        {
            base.Enter(brain);
            _resting = false;
            _target = brain.HomePosition;
            if (brain.HasPlayer && Vector3.Distance(_target, brain.Player.Position) < 10f && brain.Route.TryGetFarthest(brain.Player.Position, out Vector3 far))
            {
                _target = far;
            }

            brain.Presentation.PlayVocal("retreat", 0.5f);
        }

        public override void Tick(EnemyBrain brain, float deltaTime)
        {
            if (_resting)
            {
                _restTimer -= deltaTime;
                if (_restTimer <= 0f)
                {
                    IsFinished = true;
                    brain.RetreatRequested = false;
                }

                return;
            }

            brain.MoveTo(_target, EnemyStateId.Retreat);
            if (brain.HasArrived(1f))
            {
                brain.Agent.Stop();
                _resting = true;
                _restTimer = brain.Profile.RetreatRestSeconds;
                brain.Awareness.Reset();
                brain.Presentation.PlayGesture("rest");
            }
        }

        public override void Exit(EnemyBrain brain)
        {
            if (IsFinished)
            {
                brain.RetreatRequested = false;
            }
        }
    }

    public sealed class DisabledState : EnemyState
    {
        public override EnemyStateId Id => EnemyStateId.Disabled;

        public override void Enter(EnemyBrain brain)
        {
            base.Enter(brain);
            brain.Agent.Stop();
            brain.Presentation.PlayGesture("disabled");
        }

        public override void Tick(EnemyBrain brain, float deltaTime)
        {
            brain.Agent.Stop();
        }

        public override void Exit(EnemyBrain brain)
        {
            brain.Presentation.PlayGesture("recover");
            brain.Awareness.CalmDown(brain.Profile.Awareness.SuspiciousThreshold);
        }
    }

    /// <summary>
    /// Shadowing the player from a distance band, preferring positions the player cannot see.
    /// Creatures decide when stalking turns into a chase.
    /// </summary>
    public class StalkState : EnemyState
    {
        private float _repositionTimer;

        public override EnemyStateId Id => EnemyStateId.Stalk;

        public float MinDistance { get; set; } = 9f;

        public float MaxDistance { get; set; } = 16f;

        public override void Enter(EnemyBrain brain)
        {
            base.Enter(brain);
            _repositionTimer = 0f;
        }

        public override void Tick(EnemyBrain brain, float deltaTime)
        {
            if (!brain.HasPlayer)
            {
                return;
            }

            _repositionTimer -= deltaTime;
            if (_repositionTimer > 0f && brain.Agent.HasPath)
            {
                return;
            }

            _repositionTimer = brain.Random.Range(2f, 3.5f);
            if (TryFindStalkPosition(brain, MinDistance, MaxDistance, out Vector3 target))
            {
                brain.MoveTo(target, EnemyStateId.Stalk);
            }
            else
            {
                brain.Agent.Stop();
                brain.Agent.FaceTowards(brain.Player.Position, 90f, deltaTime);
            }
        }

        /// <summary>Samples candidate points around the player and scores them: unseen by the player, within the band, short move.</summary>
        public static bool TryFindStalkPosition(EnemyBrain brain, float minDistance, float maxDistance, out Vector3 best)
        {
            best = default;
            float bestScore = float.MinValue;
            PlayerSignature player = brain.Player;
            float behindYaw = GameplayMath.YawOf(player.Forward) + 180f;
            for (int i = 0; i < 10; i++)
            {
                float yaw = behindYaw + brain.Random.Range(-120f, 120f);
                float distance = brain.Random.Range(minDistance, maxDistance);
                Vector3 candidate = player.Position + GameplayMath.DirectionFromYaw(yaw) * distance;
                if (!brain.Agent.TrySamplePosition(candidate, 2f, out Vector3 onNav) || !brain.Agent.IsReachable(onNav))
                {
                    continue;
                }

                bool visible = PlayerView.CanPlayerSee(player, onNav + Vector3.up * 1.2f, brain.Environment.World);
                float band = 1f - Mathf.Abs(Vector3.Distance(onNav, player.Position) - (minDistance + maxDistance) * 0.5f) / maxDistance;
                float travel = Vector3.Distance(onNav, brain.Agent.Position);
                float score = (visible ? -2f : 1f) + band - travel * 0.03f;
                if (score > bestScore)
                {
                    bestScore = score;
                    best = onNav;
                }
            }

            return bestScore > float.MinValue;
        }
    }
}
