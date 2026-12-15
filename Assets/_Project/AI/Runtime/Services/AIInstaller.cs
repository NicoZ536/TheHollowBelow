using System;
using System.Collections.Generic;
using HollowBelow.AI.Brain;
using HollowBelow.AI.Director;
using HollowBelow.AI.Engine;
using HollowBelow.AI.Horror;
using HollowBelow.AI.Perception;
using HollowBelow.Contracts.Coupling;
using HollowBelow.Contracts.Perception;
using HollowBelow.Contracts.Player;
using HollowBelow.Contracts.Story;
using HollowBelow.Contracts.World;
using HollowBelow.Core.Events;
using HollowBelow.Core.Save;
using HollowBelow.Core.Services;
using HollowBelow.Core.Ticking;
using HollowBelow.Gameplay;
using HollowBelow.Gameplay.Doors;
using HollowBelow.Gameplay.Engine;
using HollowBelow.Gameplay.Hiding;
using HollowBelow.Gameplay.Progression;
using UnityEngine;

[assembly: ServiceInstaller(typeof(AIInstaller), ServiceInstallOrder.AI)]

namespace HollowBelow.AI.Engine
{
    /// <summary>Registers the AI services: perception world, director, story reactions, horror pacing/events.</summary>
    public sealed class AIInstaller : IServiceInstaller
    {
        public void Install(IServiceRegistry registry, InstallContext context)
        {
            var clock = new AIClock();
            var perception = new UnityPerceptionWorld((1 << HollowBelow.Contracts.Ids.GameLayers.WorldStatic) | (1 << HollowBelow.Contracts.Ids.GameLayers.WorldDynamic));
            var trail = new PlayerTrail();
            var random = new DeterministicRandom(Environment.TickCount);
            var director = new AIDirector(clock, context.EventBus, random);
            var pacing = new PacingModel(new PacingConfig(), random, context.EventBus);
            registry.Register(clock);
            registry.Register(perception);
            registry.Register<IPerceptionWorld>(perception);
            registry.Register(trail);
            registry.Register(director);
            registry.Register(new EnemyStoryBinder(director));
            registry.Register(pacing);
            registry.Register(new AISystem(registry, context.EventBus, clock, perception, trail, director, pacing, random));
        }
    }

    /// <summary>
    /// Runs the AI each frame (one ITickable): player signature + trail, director (time-sliced perception, brains,
    /// threat), horror pacing and world events. Bridges contract events (noise, story) into the domain.
    /// </summary>
    public sealed class AISystem : IInitializable, ITickable, IDisposable
    {
        private readonly IServiceRegistry _services;
        private readonly IEventBus _bus;
        private readonly AIClock _clock;
        private readonly UnityPerceptionWorld _perception;
        private readonly PlayerTrail _trail;
        private readonly AIDirector _director;
        private readonly PacingModel _pacing;
        private readonly IRandomSource _random;
        private readonly List<IDisposable> _subscriptions = new List<IDisposable>();
        private PlayerRegistry _players;
        private PlayerSignatureSource _signature;
        private EnemyStoryBinder _binder;
        private HorrorEventDirector _horror;
        private PowerEventExecutor _flicker;
        private PowerEventExecutor _outage;
        private ILevelStreamingService _streaming;
        private IPlayerInputLock _inputLock;
        private ISaveService _saves;
        private IDisposable _tick;
        private ICouplingState _coupling;
        private float _nearestTimer;
        private string _nearestId = string.Empty;
        private int _nearestBucket = -1;
        private bool _nearestLos;

        public AISystem(IServiceRegistry services, IEventBus bus, AIClock clock, UnityPerceptionWorld perception, PlayerTrail trail,
            AIDirector director, PacingModel pacing, IRandomSource random)
        {
            _services = services;
            _bus = bus;
            _clock = clock;
            _perception = perception;
            _trail = trail;
            _director = director;
            _pacing = pacing;
            _random = random;
        }

        public HorrorEventDirector Horror => _horror;

        public EnemySpawnService Spawns { get; private set; }

        /// <summary>Set by SafeRoomVolume triggers: no random horror events inside safe rooms.</summary>
        public bool PlayerInSafeRoom { get; set; }

        public void Initialize()
        {
            _services.TryResolve(out _players);
            _services.TryResolve(out _binder);
            _services.TryResolve(out _streaming);
            _services.TryResolve(out _inputLock);
            _services.TryResolve(out _saves);
            _services.TryResolve(out IOpenableRegistry openables);
            _services.TryResolve(out IHidingSpotRegistry hiding);
            _services.TryResolve(out IDifficultyService difficulty);
            _services.TryResolve(out IPowerPort power);
            _services.TryResolve(out IFlagPort flags);
            _services.TryResolve(out _coupling);

            _signature = new PlayerSignatureSource(_players);
            var environment = new EnemyEnvironment(_clock, _perception, _signature, CurrentPlayerVitals)
            {
                EventBus = _bus,
                HidingSpots = hiding,
                Openables = openables,
                Trail = _trail,
                Difficulty = difficulty,
                Coupling = () => _coupling != null ? _coupling.Coupling01 : 0f
            };
            _services.Register(environment);
            _director.Pacing = () => _pacing.Phase;

            _horror = new HorrorEventDirector(_pacing, _random, _bus, flags);
            _flicker = new PowerEventExecutor(HorrorEventKind.LightFlicker, power);
            _outage = new PowerEventExecutor(HorrorEventKind.PowerOutage, power);
            _horror.RegisterExecutor(new ApparitionExecutor(HorrorEventKind.CorridorFigure, _signature, _perception));
            _horror.RegisterExecutor(new ApparitionExecutor(HorrorEventKind.ShadowBehindGlass, _signature, _perception));
            _horror.RegisterExecutor(new ApparitionExecutor(HorrorEventKind.CreatureGlimpse, _signature, _perception));
            _horror.RegisterExecutor(new DoorChangeExecutor(_signature, _perception, openables));
            _horror.RegisterExecutor(new EnvironmentChangeExecutor(_signature, _perception));
            _horror.RegisterExecutor(_flicker);
            _horror.RegisterExecutor(_outage);
            _horror.RegisterExecutor(new ChaseExecutor(_director));
            _services.Register(_horror);
            _saves?.Register(_horror);
            Spawns = new EnemySpawnService(_services, _bus, new AIDirectorHandle(_director, _signature, _perception));
            _services.Register(Spawns);

            _subscriptions.Add(_bus.Subscribe<NoiseEvent>(OnNoise));
            _subscriptions.Add(_bus.Subscribe<StoryTriggerActivated>(e => OnStory(e.TriggerId)));
            _subscriptions.Add(_bus.Subscribe<StoryBeatReached>(e => OnStory(e.BeatId)));
            _subscriptions.Add(_bus.Subscribe<StoryFlagChanged>(e =>
            {
                if (e.Value)
                {
                    OnStory(e.FlagId);
                }
            }));
            _subscriptions.Add(_bus.Subscribe<LoadCompleted>(_ => _trail.Clear()));
            _subscriptions.Add(_bus.Subscribe<PacingPhaseChanged>(OnPacingPhase));

            if (_services.TryResolve(out ITickScheduler scheduler))
            {
                _tick = scheduler.Register(this, TickPhase.Update, order: 300);
            }
        }

        public void Tick(float deltaTime)
        {
            bool hasPlayer = _signature.TryGetSignature(out PlayerSignature player);
            if (hasPlayer && player.IsAlive && !player.IsHidden)
            {
                PlayerController controller = _players.Current;
                _trail.Record(player.Position, _clock.Time, controller != null && controller.Vitals.IsBleeding);
            }

            _director.Tick(deltaTime);

            var situation = new HorrorSituation
            {
                PlayerPosition = player.Position,
                PlayerForward = player.Forward,
                ZoneId = _streaming != null ? _streaming.ActiveZoneId : string.Empty,
                Threat = _director.CurrentThreat,
                InSafeRoom = PlayerInSafeRoom,
                PlayerHidden = player.IsHidden,
                Suppressed = !hasPlayer || !player.IsAlive || (_inputLock != null && _inputLock.IsLocked)
            };
            _horror.Tick(deltaTime, situation);
            UpdateNearestEnemy(deltaTime, hasPlayer, player);
            _flicker.Tick();
            _outage.Tick();

            IReadOnlyList<HorrorAnchor> anchors = HorrorAnchorRegistry.Instance.Anchors;
            for (int i = 0; i < anchors.Count; i++)
            {
                HorrorAnchor anchor = anchors[i];
                if (anchor.IsBusy)
                {
                    anchor.TryHide(hasPlayer && PlayerView.CanPlayerSee(player, anchor.SpawnPosition.ToDomain(), _perception));
                }
            }
        }

        /// <summary>Adds authored content (called by <see cref="AIContentLoader"/>).</summary>
        public void AddContent(HorrorEventCatalogAsset horror, EnemyStoryReactionsAsset reactions, EnemyPrefabCatalogAsset prefabs)
        {
            if (prefabs != null && Spawns != null)
            {
                Spawns.Prefabs = prefabs;
            }

            if (horror != null)
            {
                foreach (HorrorEventDefinition def in horror.Events)
                {
                    _horror.AddDefinition(def);
                }
            }

            if (reactions != null && _binder != null)
            {
                foreach (EnemyReaction reaction in reactions.Reactions)
                {
                    _binder.Add(reaction);
                }
            }
        }

        public void Dispose()
        {
            _tick?.Dispose();
            Spawns?.Dispose();
            foreach (IDisposable s in _subscriptions)
            {
                s.Dispose();
            }

            _subscriptions.Clear();
            if (_horror != null)
            {
                _saves?.Unregister(_horror);
            }
        }

        private IDamageTarget CurrentPlayerVitals()
        {
            PlayerController player = _players != null ? _players.Current : null;
            return player != null ? player.Vitals : null;
        }

        /// <summary>Contracts TensionPhaseChanged: gameplay-ai's pacing model is the only pacing clock (ADR-029).</summary>
        private void OnPacingPhase(PacingPhaseChanged change)
        {
            float intensity;
            switch (change.Current)
            {
                case PacingPhase.Peak:
                    intensity = 1f;
                    break;
                case PacingPhase.BuildUp:
                    intensity = 0.35f;
                    break;
                case PacingPhase.Relief:
                    intensity = 0.5f;
                    break;
                default:
                    intensity = 0.1f;
                    break;
            }

            _bus.Publish(new TensionPhaseChanged((TensionPhase)(int)change.Previous, (TensionPhase)(int)change.Current, intensity));
        }

        /// <summary>Contracts NearestEnemyChanged: ≤ 4 Hz, only on enemy change, 1 m bucket change or line-of-sight change.</summary>
        private void UpdateNearestEnemy(float deltaTime, bool hasPlayer, in PlayerSignature player)
        {
            _nearestTimer -= deltaTime;
            if (_nearestTimer > 0f)
            {
                return;
            }

            _nearestTimer = 0.25f;
            EnemyBrain nearest = null;
            float best = float.MaxValue;
            if (hasPlayer)
            {
                IReadOnlyList<EnemyBrain> enemies = _director.Enemies;
                for (int i = 0; i < enemies.Count; i++)
                {
                    float d = Vec3.Distance(enemies[i].Agent.Position, player.Position);
                    if (d < best)
                    {
                        best = d;
                        nearest = enemies[i];
                    }
                }
            }

            string id = nearest != null ? nearest.Id : string.Empty;
            int bucket = nearest != null ? Mathf.FloorToInt(best) : -1;
            bool los = nearest != null && _perception.HasLineOfSight(nearest.EyePosition, player.EyePosition);
            if (id == _nearestId && bucket == _nearestBucket && los == _nearestLos)
            {
                return;
            }

            _nearestId = id;
            _nearestBucket = bucket;
            _nearestLos = los;
            _bus.Publish(new NearestEnemyChanged(nearest != null, id, nearest != null ? best : 0f, los));
        }

        private void OnNoise(NoiseEvent noise) => _director.BroadcastNoise(noise.ToDomain());

        private void OnStory(string id)
        {
            _binder?.Handle(id);
            _horror?.OnStoryTrigger(id);
        }
    }

    /// <summary>Loads authored AI content (horror events, story reactions). Place once in the persistent scene/player rig.</summary>
    [DefaultExecutionOrder(-250)]
    public sealed class AIContentLoader : MonoBehaviour
    {
        [SerializeField] private HorrorEventCatalogAsset _horrorEvents;
        [SerializeField] private EnemyStoryReactionsAsset _storyReactions;
        [SerializeField, Tooltip("Prefabs per archetype for spawns from world markers")] private EnemyPrefabCatalogAsset _enemyPrefabs;

        private void Start()
        {
            if (Core.Engine.Game.IsReady && Core.Engine.Game.Services.TryResolve(out AISystem system))
            {
                system.AddContent(_horrorEvents, _storyReactions, _enemyPrefabs);
            }
        }
    }

    /// <summary>Trigger volume marking a safe room (no random horror events inside, GDD §2.2 "Erleichterung").</summary>
    [RequireComponent(typeof(Collider))]
    public sealed class SafeRoomVolume : MonoBehaviour
    {
        private void OnTriggerEnter(Collider other) => Set(other, true);

        private void OnTriggerExit(Collider other) => Set(other, false);

        private static void Set(Collider other, bool inside)
        {
            if (other.GetComponentInParent<PlayerController>() != null && Core.Engine.Game.IsReady
                && Core.Engine.Game.Services.TryResolve(out AISystem system))
            {
                system.PlayerInSafeRoom = inside;
            }
        }
    }
}
