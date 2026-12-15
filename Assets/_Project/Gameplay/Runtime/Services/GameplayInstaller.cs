using System;
using System.Collections.Generic;
using HollowBelow.Contracts.Coupling;
using HollowBelow.Contracts.Flow;
using HollowBelow.Contracts.Health;
using HollowBelow.Contracts.Puzzles;
using HollowBelow.Contracts.Inventory;
using HollowBelow.Contracts.Player;
using HollowBelow.Contracts.Settings;
using HollowBelow.Contracts.Story;
using HollowBelow.Core.Events;
using HollowBelow.Core.Logging;
using HollowBelow.Core.Save;
using HollowBelow.Core.Services;
using HollowBelow.Core.Settings;
using HollowBelow.Core.Ticking;
using HollowBelow.Gameplay.Doors;
using HollowBelow.Gameplay.Documents;
using HollowBelow.Gameplay.Engine;
using HollowBelow.Gameplay.Hiding;
using HollowBelow.Gameplay.Interaction;
using HollowBelow.Gameplay.Items;
using HollowBelow.Gameplay.Player;
using HollowBelow.Gameplay.Progression;
using HollowBelow.Gameplay.Puzzles;

[assembly: ServiceInstaller(typeof(GameplayInstaller), ServiceInstallOrder.Gameplay)]

namespace HollowBelow.Gameplay.Engine
{
    /// <summary>
    /// Registers all gameplay services (ARCHITECTURE §4). Contract services: IInventoryService, IPlayerLocator,
    /// IPlayerSpawner, IPlayerInputLock. Domain services are registered by their own type for gameplay/AI internals.
    /// </summary>
    public sealed class GameplayInstaller : IServiceInstaller
    {
        public void Install(IServiceRegistry registry, InstallContext context)
        {
            IEventBus bus = context.EventBus;
            registry.TryResolve(out ISettingsService settings);

            var catalog = new ItemCatalog();
            BaseItems.RegisterInto(catalog);
            var inventory = new Inventory(catalog, bus);
            var inputLock = new PlayerInputLock(bus);
            var players = new PlayerRegistry(bus);
            var difficulty = new DifficultyService(bus, settings, SettingKeys.Difficulty);
            var power = new PowerPortAdapter(registry);
            var flags = new FlagPortAdapter(registry);
            var journal = new DocumentJournal(bus);
            var knowledge = new KnowledgeLog(bus);
            var openables = new OpenableRegistry();

            registry.Register(new ContractEventBridge(bus));
            registry.Register<IItemCatalog>(catalog);
            registry.Register(catalog);
            registry.Register(inventory);
            registry.Register<IInventoryService>(new InventoryService(inventory));
            registry.Register(inputLock);
            registry.Register<IPlayerInputLock>(new InputLockService(inputLock));
            registry.Register(players);
            registry.Register<IPlayerLocator>(players);
            registry.Register<IPlayerSpawner>(players);
            registry.Register<IDifficultyService>(difficulty);
            registry.Register<IPowerPort>(power);
            registry.Register<IFlagPort>(flags);
            registry.Register(journal);
            registry.Register<IDocumentJournal>(journal);
            registry.Register(knowledge);
            registry.Register<IKnowledgeLog>(knowledge);
            registry.Register(openables);
            registry.Register<IOpenableRegistry>(openables);
            var hiding = new HidingSpotRegistry();
            registry.Register(hiding);
            registry.Register<IHidingSpotRegistry>(hiding);
            var puzzles = new PuzzleRegistry(new PuzzleEffectContext(bus, power, openables, flags, knowledge));
            registry.Register(puzzles);
            registry.Register<IPuzzleRegistry>(puzzles);
            registry.Register<IPuzzleQuery>(new PuzzleQueryService(puzzles));
            var coupling = new CouplingService(new CouplingModel(new CouplingConfig(), bus), registry, players);
            registry.Register(coupling);
            registry.Register<ICouplingState>(coupling);
            registry.Register(new ItemUseService(inventory, catalog, bus, () => players.Current != null ? players.Current.Vitals : null,
                () => players.Current != null ? players.Current.Flashlight : null, () => coupling.Model, new ContentPresenter(bus)));
            var openableAnimator = new OpenableAnimator();
            registry.Register(openableAnimator);
            var focus = new InteractionFocusService();
            registry.Register(focus);
            registry.Register<IInteractionFocusQuery>(focus);
            registry.Register(new GameplaySession(registry, bus, inventory, journal, knowledge, difficulty, players, inputLock));
        }
    }

    /// <summary>
    /// Runtime glue that needs other services: save participants, checkpoint ticking and contract event inputs
    /// (AutosaveRequested, StoryBeatReached, StressImpulse, StoryFlagChanged).
    /// </summary>
    public sealed class GameplaySession : IInitializable, ITickable, IDisposable
    {
        private readonly IServiceRegistry _services;
        private readonly IEventBus _bus;
        private readonly Inventory _inventory;
        private readonly DocumentJournal _journal;
        private readonly KnowledgeLog _knowledge;
        private readonly DifficultyService _difficulty;
        private readonly PlayerRegistry _players;
        private readonly PlayerInputLock _inputLock;
        private readonly List<IDisposable> _subscriptions = new List<IDisposable>();
        private ISaveService _saves;
        private IDisposable _tick;
        private IDisposable _openableTick;
        private IDisposable _couplingTick;
        private CouplingService _coupling;

        public GameplaySession(IServiceRegistry services, IEventBus bus, Inventory inventory, DocumentJournal journal, KnowledgeLog knowledge,
            DifficultyService difficulty, PlayerRegistry players, PlayerInputLock inputLock)
        {
            _services = services;
            _bus = bus;
            _inventory = inventory;
            _journal = journal;
            _knowledge = knowledge;
            _difficulty = difficulty;
            _players = players;
            _inputLock = inputLock;
        }

        public ProgressionState Progression { get; private set; }

        public CheckpointService Checkpoints { get; private set; }

        public void Initialize()
        {
            Progression = new ProgressionState(_difficulty);
            if (_services.TryResolve(out _saves))
            {
                _saves.Register(_inventory);
                _saves.Register(_journal);
                _saves.Register(_knowledge);
                _saves.Register(Progression);
                Checkpoints = new CheckpointService(_saves, _bus, _difficulty, Progression, new SaveSafety(_players, _inputLock, _services));
                _services.Register(Checkpoints);
            }
            else
            {
                Log.Error("Gameplay", "ISaveService missing: no saving, no checkpoints.");
            }

            _subscriptions.Add(_bus.Subscribe<AutosaveRequested>(e => Checkpoints?.RequestAutosave(e.ReasonId, false)));
            _subscriptions.Add(_bus.Subscribe<StoryBeatReached>(e => Checkpoints?.OnStoryBeat(e.BeatId)));
            _subscriptions.Add(_bus.Subscribe<ChapterChanged>(e => Checkpoints?.OnChapterChanged(e.ChapterId)));
            _subscriptions.Add(_bus.Subscribe<CheckpointReached>(e => Checkpoints?.OnCheckpointReached(e.CheckpointId, e.ForceSave)));
            _subscriptions.Add(_bus.Subscribe<StressImpulse>(OnStress));

            if (_services.TryResolve(out ITickScheduler scheduler))
            {
                _tick = scheduler.Register(this, TickPhase.Update, order: 100);
                if (_services.TryResolve(out OpenableAnimator openables))
                {
                    _openableTick = scheduler.Register(openables, TickPhase.Update, order: 110);
                }

                if (_services.TryResolve(out CouplingService coupling))
                {
                    _couplingTick = scheduler.Register(coupling, TickPhase.Update, order: 120, intervalSeconds: 0.1f);
                    _saves?.Register(coupling.Model);
                    _coupling = coupling;
                }
            }
        }

        public void Tick(float deltaTime)
        {
            Checkpoints?.Tick(deltaTime);
        }

        private void OnStress(StressImpulse impulse)
        {
            PlayerController player = _players.Current;
            if (player != null && player.Vitals != null)
            {
                player.Vitals.AddStress(impulse.Amount01);
            }
        }

        public void Dispose()
        {
            _tick?.Dispose();
            _openableTick?.Dispose();
            _couplingTick?.Dispose();
            if (_coupling != null)
            {
                _saves?.Unregister(_coupling.Model);
            }

            foreach (IDisposable s in _subscriptions)
            {
                s.Dispose();
            }

            _subscriptions.Clear();
            Checkpoints?.Dispose();
            if (_saves != null)
            {
                _saves.Unregister(_inventory);
                _saves.Unregister(_journal);
                _saves.Unregister(_knowledge);
                if (Progression != null)
                {
                    _saves.Unregister(Progression);
                }
            }
        }
    }
}
