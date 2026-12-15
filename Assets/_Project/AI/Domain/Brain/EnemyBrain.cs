using System;
using System.Collections.Generic;
using HollowBelow.AI.Creatures;
using HollowBelow.AI.Perception;
using HollowBelow.Gameplay;
using HollowBelow.Gameplay.Doors;
using HollowBelow.Gameplay.Hiding;

namespace HollowBelow.AI.Brain
{
    public readonly struct EnemyStateChanged
    {
        public EnemyStateChanged(string enemyId, CreatureKind kind, EnemyStateId previous, EnemyStateId current, Vec3 position)
        {
            EnemyId = enemyId ?? string.Empty;
            Kind = kind;
            Previous = previous;
            Current = current;
            Position = position;
        }

        public string EnemyId { get; }

        public CreatureKind Kind { get; }

        public EnemyStateId Previous { get; }

        public EnemyStateId Current { get; }

        public Vec3 Position { get; }
    }

    /// <summary>
    /// The decision core of one enemy: senses → awareness → state selection (with creature-specific filtering) →
    /// state behaviour issuing navigation commands. The brain can only move the body through <see cref="INavigationAgent"/>
    /// paths; there is no teleporting.
    /// </summary>
    public sealed class EnemyBrain
    {
        public const float PerceptionInterval = 0.1f;

        private readonly Queue<NoiseSignal> _noises = new Queue<NoiseSignal>();
        private readonly Dictionary<EnemyStateId, EnemyState> _states = new Dictionary<EnemyStateId, EnemyState>();
        private readonly List<OpenableModel> _doorBuffer = new List<OpenableModel>();
        private readonly float _noiseSeed;
        private float _perceptionTimer;
        private float _disabledTimer;
        private bool _disabledPermanent;
        private float _doorTimer;
        private bool _hadVisualLastTick;
        private float _observedTime;
        private EnemyState _current;
        private Vec3 _moveTarget;
        private bool _moveIssued;
        private bool _moveBlocked;
        private float _stationaryTime;

        public EnemyBrain(string id, CreatureProfile profile, CreatureBehaviour behaviour, INavigationAgent agent, EnemyEnvironment environment,
            IEnemyPresentation presentation, IRandomSource random, PatrolRoute route, Vec3 homePosition)
        {
            Id = id ?? string.Empty;
            Profile = profile ?? throw new ArgumentNullException(nameof(profile));
            Behaviour = behaviour ?? throw new ArgumentNullException(nameof(behaviour));
            Agent = agent ?? throw new ArgumentNullException(nameof(agent));
            Environment = environment ?? throw new ArgumentNullException(nameof(environment));
            Presentation = presentation ?? NullEnemyPresentation.Instance;
            Random = random ?? new DeterministicRandom(StableHash.Fnv1a(Id));
            SourceId = StableHash.Fnv1a("enemy." + Id);
            Route = route ?? new PatrolRoute(null, false);
            HomePosition = homePosition;
            Awareness = new AwarenessModel(profile.Awareness);
            DoorMemory = new DoorMemory();
            _noiseSeed = Random.Range(0f, 100f);

            Register(new IdleState());
            Register(new PatrolState());
            Register(new InvestigateState());
            Register(new SearchState());
            Register(new ChaseState());
            Register(new AttackState());
            Register(new RetreatState());
            Register(new DisabledState());
            Register(behaviour.CreateStalkState() ?? new StalkState());

            Behaviour.Attach(this);
            _current = _states[EnemyStateId.Idle];
            _current.Enter(this);
        }

        public string Id { get; }

        /// <summary>Stable numeric id used as DamageSpec/NoiseSignal source.</summary>
        public int SourceId { get; }

        public CreatureProfile Profile { get; }

        public CreatureBehaviour Behaviour { get; }

        public INavigationAgent Agent { get; }

        public EnemyEnvironment Environment { get; }

        public IEnemyPresentation Presentation { get; }

        public IRandomSource Random { get; }

        public PatrolRoute Route { get; set; }

        /// <summary>Lair / rest position for retreats.</summary>
        public Vec3 HomePosition { get; set; }

        public AwarenessModel Awareness { get; }

        public DoorMemory DoorMemory { get; }

        public EnemyStateId State => _current.Id;

        public EnemyStateId PreviousState { get; private set; }

        /// <summary>Seconds in the current state.</summary>
        public float StateTime { get; private set; }

        public float Time => Environment.Time;

        public bool HasPlayer { get; private set; }

        /// <summary>Last player snapshot (valid when <see cref="HasPlayer"/>).</summary>
        public PlayerSignature Player { get; private set; }

        /// <summary>The player currently looks at this creature (and could see it).</summary>
        public bool IsObservedByPlayer { get; private set; }

        /// <summary>Continuous seconds the player has been looking at this creature.</summary>
        public float ObservedSeconds => _observedTime;

        /// <summary>Distance to the player (infinite if unknown).</summary>
        public float DistanceToPlayer => HasPlayer ? Vec3.Distance(Agent.Position, Player.Position) : float.PositiveInfinity;

        public bool IsDisabled => _disabledPermanent || _disabledTimer > 0f;

        /// <summary>Story chase sequence: keeps chasing regardless of sight, with rubber-band pacing.</summary>
        public bool IsChaseSequence { get; private set; }

        /// <summary>Set by the search when the player was pulled out of a hiding spot; consumed by the attack.</summary>
        public HidingSpotModel PlayerFoundIn { get; set; }

        /// <summary>Retreat requested by behaviour/story; cleared when the retreat completes.</summary>
        public bool RetreatRequested { get; set; }

        public Vec3 EyePosition => Agent.Position + Vec3.up * Profile.Senses.EyeHeight;

        internal SearchPlanner SearchPlanner { get; } = new SearchPlanner();

        public event Action<EnemyBrain, EnemyStateId, EnemyStateId> StateChanged;

        /// <summary>When true the AI director time-slices perception (<see cref="RunPerception"/>) instead of the brain itself.</summary>
        public bool ExternalPerceptionScheduling { get; set; }

        /// <summary>Seconds since the senses last ran.</summary>
        public float PerceptionAge => _perceptionTimer;

        /// <summary>Runs the senses now, integrating over the time since the last run.</summary>
        public void RunPerception()
        {
            float dt = Math.Max(_perceptionTimer, 0.001f);
            _perceptionTimer = 0f;
            Perceive(dt);
        }

        // ---------------------------------------------------------------- commands (story, director, engine)

        /// <summary>Queues a heard noise (from the event bus); processed on the next perception tick.</summary>
        public void OnNoise(in NoiseSignal noise)
        {
            if (noise.SourceId == SourceId && !noise.FromPlayer)
            {
                return; // own footsteps and doors
            }

            if (_noises.Count < 16)
            {
                _noises.Enqueue(noise);
            }
        }

        /// <summary>Director/story hint: something worth checking near a position (no certainty).</summary>
        public void Hint(Vec3 position, float strength01)
        {
            Awareness.ReportStimulus(new Stimulus(StimulusKind.Hint, position, strength01, Time, false));
        }

        public void Disable(float seconds)
        {
            if (seconds <= 0f)
            {
                _disabledPermanent = true;
            }
            else
            {
                _disabledTimer = MathX.Max(_disabledTimer, seconds);
            }
        }

        public void Enable()
        {
            _disabledPermanent = false;
            _disabledTimer = 0f;
        }

        public void StartChaseSequence()
        {
            IsChaseSequence = true;
            if (Environment.Player.TryGetSignature(out PlayerSignature p))
            {
                Awareness.ForceDetect(p.Position, Time);
            }
        }

        public void EndChaseSequence(bool retreat)
        {
            IsChaseSequence = false;
            Awareness.CalmDown(0f);
            RetreatRequested = retreat;
        }

        public void RequestRetreat() => RetreatRequested = true;

        /// <summary>Damage/stun from the player or environment (e.g. an electrified floor): forces a reaction.</summary>
        public void Stun(float seconds)
        {
            _disabledTimer = MathX.Max(_disabledTimer, seconds);
        }

        // ---------------------------------------------------------------- main loop

        public void Tick(float deltaTime)
        {
            if (deltaTime <= 0f)
            {
                return;
            }

            StateTime += deltaTime;
            _stationaryTime = Agent.Velocity.sqrMagnitude < 0.0025f ? _stationaryTime + deltaTime : 0f;
            if (_disabledTimer > 0f)
            {
                _disabledTimer = MathX.Max(0f, _disabledTimer - deltaTime);
            }

            _perceptionTimer += deltaTime;
            if (!ExternalPerceptionScheduling && _perceptionTimer >= PerceptionInterval)
            {
                RunPerception();
            }

            Awareness.Tick(deltaTime);
            SwitchTo(DecideState());
            _current.Tick(this, deltaTime);
            HandleDoors(deltaTime);
            Behaviour.Tick(this, deltaTime);
            Presentation.SetAgitation(MathX.Max(Awareness.Suspicion01, State == EnemyStateId.Chase || State == EnemyStateId.Attack ? 1f : 0f));
        }

        /// <summary>Speed for the current state including difficulty, creature modifiers and slow organic variation.</summary>
        public float CurrentMoveSpeed(EnemyStateId state)
        {
            float variation = 1f + (MathX.PerlinNoise(_noiseSeed, Time * 0.15f) - 0.5f) * 2f * Profile.SpeedVariation;
            return Profile.SpeedFor(state) * variation * Environment.SpeedMultiplier * Behaviour.SpeedMultiplier(this);
        }

        /// <summary>Moves towards <paramref name="destination"/> at the state speed (respecting creature movement rules).</summary>
        public bool MoveTo(Vec3 destination, EnemyStateId speedState)
        {
            _moveTarget = destination;
            _moveIssued = true;
            if (!Behaviour.CanMove(this))
            {
                _moveBlocked = true;
                Agent.Stop();
                return false;
            }

            _moveBlocked = false;
            Agent.Speed = CurrentMoveSpeed(speedState);
            return Agent.SetDestination(destination);
        }

        /// <summary>
        /// True when the body is at the last <see cref="MoveTo"/> target. If the path ended early (partial path to an
        /// unreachable point) and the body has stood still for a moment, that also counts as arrived (best effort).
        /// A creature held in place by its own rules (listening, frozen) has not arrived.
        /// </summary>
        public bool HasArrived(float tolerance = 0.6f)
        {
            if (!_moveIssued)
            {
                return true;
            }

            if (GameplayMath.FlatDistance(Agent.Position, _moveTarget) <= tolerance)
            {
                return true;
            }

            return !_moveBlocked && !Agent.HasPath && _stationaryTime > 0.75f;
        }

        /// <summary>Applies the attack damage to the player if the attack connects. Returns true on hit.</summary>
        public bool TryHitPlayer(AttackPattern pattern)
        {
            if (!HasPlayer || !Player.IsAlive)
            {
                return false;
            }

            bool fromHiding = PlayerFoundIn != null && pattern.CanGrabFromHiding;
            if (Player.IsHidden && !fromHiding)
            {
                return false;
            }

            if (pattern.RequiresUnobserved && IsObservedByPlayer)
            {
                return false;
            }

            float distance = Vec3.Distance(Agent.Position, Player.Position);
            if (distance > pattern.Range + 0.35f)
            {
                return false;
            }

            if (!fromHiding && !Environment.World.HasLineOfSight(EyePosition, Player.Chest))
            {
                return false;
            }

            IDamageTarget target = Environment.PlayerDamageable();
            if (target == null || !target.IsAlive)
            {
                return false;
            }

            if (fromHiding)
            {
                PlayerFoundIn.ForceEmpty();
                PlayerFoundIn = null;
            }

            Vec3 direction = (Player.Position - Agent.Position).normalized;
            target.ApplyDamage(new DamageSpec(pattern.Damage, pattern.DamageKind, Player.Chest, direction, SourceId));
            Environment.EventBus?.Publish(new StressRaised(pattern.StressRaised, "enemy_attack." + Profile.Kind.ToString().ToLowerInvariant()));
            return true;
        }

        // ---------------------------------------------------------------- internals

        internal EnemyState GetState(EnemyStateId id) => _states[id];

        private void Register(EnemyState state) => _states[state.Id] = state;

        private void Perceive(float dt)
        {
            HasPlayer = Environment.Player.TryGetSignature(out PlayerSignature player);
            Player = player;
            Vec3 eye = EyePosition;
            Vec3 forward = Agent.Forward;
            float perception = Environment.PerceptionMultiplier;

            if (HasPlayer && player.IsAlive && !IsDisabled)
            {
                bool witnessed = false;
                HidingSpotModel occupied = Environment.HidingSpots?.Occupied;
                if (player.IsHidden && occupied != null)
                {
                    // Seeing the player while they were getting in: the spot is compromised.
                    if (_hadVisualLastTick && !occupied.EntryWitnessed && Vec3.Distance(eye, occupied.Position) < Profile.Senses.SightRange)
                    {
                        occupied.MarkEntryWitnessed();
                        Awareness.ReportStimulus(new Stimulus(StimulusKind.Sight, occupied.Position, 1f, Time, true));
                    }

                    witnessed = occupied.EntryWitnessed;
                }

                float visibility = player.IsHidden ? 0f : SightSense.Evaluate(eye, forward, player, Profile.Senses, Environment.World, perception, witnessed);
                Awareness.ReportSight(visibility, player.Position, player.Velocity, Time, dt);
                _hadVisualLastTick = visibility > 0f;

                float light = LightSense.Evaluate(eye, player, Profile.Senses, Environment.World);
                if (light > 0f && visibility <= 0f)
                {
                    Awareness.ReportStimulus(new Stimulus(StimulusKind.Light, player.EyePosition, light * dt * 5f, Time, true));
                }

                if (!player.IsHidden && Vec3.Distance(Agent.Position, player.Position) <= Profile.Senses.TouchRange)
                {
                    Awareness.ReportStimulus(new Stimulus(StimulusKind.Touch, player.Position, 1f, Time, true));
                }

                IsObservedByPlayer = PlayerView.CanPlayerSee(player, eye - Vec3.up * 0.3f, Environment.World)
                                     || PlayerView.CanPlayerSee(player, Agent.Position + Vec3.up * 0.9f, Environment.World);
                _observedTime = IsObservedByPlayer ? _observedTime + dt : 0f;
            }
            else
            {
                Awareness.ReportSight(0f, default, default, Time, dt);
                _hadVisualLastTick = false;
                IsObservedByPlayer = false;
                _observedTime = 0f;
            }

            while (_noises.Count > 0)
            {
                NoiseSignal noise = _noises.Dequeue();
                if (IsDisabled)
                {
                    continue;
                }

                if (HearingSense.TryHear(noise, eye, Profile.Senses, Environment.World, perception, Random, out float strength, out Vec3 estimate)
                    && !Behaviour.OnNoiseHeard(this, noise, strength, estimate))
                {
                    Awareness.ReportStimulus(new Stimulus(StimulusKind.Sound, estimate, strength, Time, noise.FromPlayer));
                }
            }

            if (!IsDisabled && Profile.Senses.SightEnabled && DoorMemory.Observe(eye, Environment.Openables, Environment.World, out Vec3 doorPosition))
            {
                Awareness.ReportStimulus(new Stimulus(StimulusKind.Door, doorPosition, 1f, Time, false));
            }

            Behaviour.OnPerceptionTick(this, dt);
        }

        private EnemyStateId DecideState()
        {
            if (IsDisabled)
            {
                return EnemyStateId.Disabled;
            }

            if (State == EnemyStateId.Attack && !_current.IsFinished)
            {
                return EnemyStateId.Attack;
            }

            if (PlayerFoundIn != null)
            {
                return EnemyStateId.Attack;
            }

            EnemyStateId proposed;
            bool detected = Awareness.IsDetected && Awareness.HasLastKnownPosition;
            if (IsChaseSequence)
            {
                detected = true;
                if (Environment.Player.TryGetSignature(out PlayerSignature p))
                {
                    Awareness.ForceDetect(p.Position, Time);
                }
            }

            if (RetreatRequested && !IsChaseSequence)
            {
                proposed = EnemyStateId.Retreat;
            }
            else if (detected)
            {
                bool lost = !IsChaseSequence && !Awareness.HasVisual && Time - Awareness.LastVisualTime > Profile.LoseSightSeconds
                            && Time - Awareness.LastStimulusTime > Profile.LoseSightSeconds * 0.5f;
                if (lost)
                {
                    Awareness.CalmDown(Profile.Awareness.AlarmedThreshold + 0.1f);
                    proposed = EnemyStateId.Search;
                }
                else if (HasPlayer && !Player.IsHidden && DistanceToPlayer <= Profile.Attack.Range && Behaviour.CanAttackNow(this))
                {
                    proposed = EnemyStateId.Attack;
                }
                else
                {
                    proposed = EnemyStateId.Chase;
                }
            }
            else if (Awareness.IsAlarmed)
            {
                proposed = EnemyStateId.Search;
            }
            else if (Awareness.IsSuspicious && (Awareness.HasPendingStimulus || State == EnemyStateId.Investigate) && !(State == EnemyStateId.Investigate && _current.IsFinished))
            {
                proposed = EnemyStateId.Investigate;
            }
            else if ((State == EnemyStateId.Search || State == EnemyStateId.Investigate || State == EnemyStateId.Retreat || State == EnemyStateId.Stalk) && !_current.IsFinished)
            {
                proposed = State;
            }
            else if (State == EnemyStateId.Search && _current.IsFinished)
            {
                proposed = Behaviour.StateAfterGivingUp(this);
            }
            else
            {
                proposed = Route.Count > 0 ? EnemyStateId.Patrol : EnemyStateId.Idle;
                if (State == EnemyStateId.Idle && !_current.IsFinished)
                {
                    proposed = EnemyStateId.Idle;
                }
            }

            return Behaviour.FilterState(this, proposed);
        }

        private void SwitchTo(EnemyStateId next)
        {
            if (next == State && !_current.RequestRestart)
            {
                return;
            }

            EnemyStateId previous = State;
            _current.Exit(this);
            PreviousState = previous;
            _current = _states[next];
            StateTime = 0f;
            _moveIssued = false;
            _current.RequestRestart = false;
            _current.Enter(this);
            if (previous != next)
            {
                Presentation.OnStateChanged(previous, next);
                Environment.EventBus?.Publish(new EnemyStateChanged(Id, Profile.Kind, previous, next, Agent.Position));
                StateChanged?.Invoke(this, previous, next);
            }
        }

        /// <summary>Opens (or breaks) closed doors directly in the walking direction.</summary>
        private void HandleDoors(float deltaTime)
        {
            _doorTimer = MathX.Max(0f, _doorTimer - deltaTime);
            if (!Profile.CanOpenDoors || Environment.Openables == null || _doorTimer > 0f || !Agent.HasPath)
            {
                return;
            }

            Vec3 velocity = Agent.Velocity;
            Vec3 heading = velocity.sqrMagnitude > 0.01f ? velocity.normalized : Agent.Forward;
            Environment.Openables.FindDoorsNear(Agent.Position, 1.8f, _doorBuffer);
            foreach (OpenableModel door in _doorBuffer)
            {
                if (door.IsPassable)
                {
                    continue;
                }

                Vec3 toDoor = GameplayMath.Flatten(door.Position - Agent.Position);
                if (toDoor.sqrMagnitude > 0.01f && Vec3.Dot(toDoor.normalized, GameplayMath.Flatten(heading)) < 0.3f)
                {
                    continue;
                }

                float force = State == EnemyStateId.Chase || IsChaseSequence ? Profile.DoorBreakForcePerHit : 0f;
                OpenableActionResult result = door.EnemyPush(force);
                _doorTimer = result.Result == InteractOutcome.Busy ? Profile.DoorBreakInterval : 0.6f;
                if (result.Result == InteractOutcome.Busy)
                {
                    Presentation.PlayGesture("bash");
                }
                else if (result.Result == InteractOutcome.Success)
                {
                    Presentation.PlayGesture("open_door");
                }

                if (result.NoiseRadius > 0f)
                {
                    // Enemy noises are not player noises: other creatures may react, the player hears them.
                    Environment.EventBus?.Publish(new NoiseEmitted(new NoiseSignal(door.Position, result.NoiseRadius, NoiseKind.Door, SourceId, false)));
                }

                break;
            }
        }
    }
}
