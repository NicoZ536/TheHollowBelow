using System;
using HollowBelow.Contracts.Flow;
using HollowBelow.Contracts.Health;
using HollowBelow.Contracts.Player;
using HollowBelow.Contracts.World;
using HollowBelow.Core.Events;
using HollowBelow.Core.Flow;
using HollowBelow.Core.Logging;
using HollowBelow.Core.Save;
using HollowBelow.Core.Services;
using HollowBelow.Core.Ticking;
using HollowBelow.Flow.Domain;
using UnityEngine;

namespace HollowBelow.Flow
{
    /// <summary>
    /// Runtime adapter of the session flow: implements <see cref="ISessionFlow"/> for the menus and maps the
    /// engine-free <see cref="SessionFlowController"/> onto contract services (streaming, spawn points, player).
    /// Optional services (world, gameplay) are resolved at use time so the flow also works in partial test scenes;
    /// missing services make the respective step fail with a clear reason.
    /// </summary>
    public sealed class SessionFlowService : ISessionFlow, ISessionFlowHost, IInitializable, ITickable, IDisposable
    {
        public const string LogChannel = "Flow";

        private readonly IServiceRegistry _registry;
        private readonly IEventBus _eventBus;
        private SessionFlowController _controller;
        private IDisposable _deathSubscription;
        private IDisposable _tickRegistration;

        public SessionFlowService(IServiceRegistry registry, IEventBus eventBus)
        {
            _registry = registry ?? throw new ArgumentNullException(nameof(registry));
            _eventBus = eventBus ?? throw new ArgumentNullException(nameof(eventBus));
        }

        public bool IsBusy => _controller != null && _controller.IsBusy;

        public void Initialize()
        {
            var options = new SessionFlowOptions
            {
                NewGameZoneId = SessionFlowDefaults.NewGameZoneId,
                NewGameSpawnId = SessionFlowDefaults.NewGameSpawnId,
                GameOverSeconds = SessionFlowDefaults.GameOverSeconds,
                ZoneActivationTimeoutSeconds = SessionFlowDefaults.ZoneActivationTimeoutSeconds,
                CheckpointSlotId = SaveSlots.Checkpoint,
                AutosaveSlotId = SaveSlots.Autosave,
                FallbackSpawnForZone = SessionFlowDefaults.FallbackSpawnFor
            };
            options.ContinueSlotIds.Clear();
            options.ContinueSlotIds.Add(SaveSlots.Checkpoint);
            options.ContinueSlotIds.Add(SaveSlots.Autosave);
            for (int i = 1; i <= SaveSlots.ManualSlotCount; i++)
            {
                options.ContinueSlotIds.Add(SaveSlots.Manual(i));
            }

            _controller = new SessionFlowController(this, _registry.Resolve<ISaveService>(), _registry.Resolve<IGameStateService>(), options);
            _deathSubscription = _eventBus.Subscribe<PlayerDied>(OnPlayerDied);
            _tickRegistration = _registry.Resolve<ITickScheduler>().Register(this, TickPhase.Update, -500);
        }

        public bool StartNewGame() => _controller.StartNewGame();

        public bool LoadSlot(string slotId) => _controller.LoadSlot(slotId);

        public string FindContinueSlot() => _controller.FindContinueSlot();

        public void ReturnToMainMenu() => _controller.ReturnToMainMenu();

        public void Tick(float deltaTime) => _controller.Tick(deltaTime);

        public void ActivateZone(string zoneId)
        {
            if (_registry.TryResolve(out ILevelStreamingService streaming))
            {
                streaming.RequestActivateZone(zoneId);
            }
            else
            {
                Log.Error(LogChannel, "No ILevelStreamingService registered; zone " + zoneId + " cannot be activated.");
            }
        }

        public bool IsZoneActive(string zoneId) =>
            _registry.TryResolve(out ILevelStreamingService streaming) && streaming.GetZoneState(zoneId) == ZoneState.Active;

        public bool TryPlacePlayer(string spawnId)
        {
            if (!_registry.TryResolve(out ISpawnPointRegistry spawns) || !_registry.TryResolve(out IPlayerSpawner spawner))
            {
                Log.Error(LogChannel, "ISpawnPointRegistry or IPlayerSpawner missing; player cannot be placed.");
                return false;
            }

            if (!spawns.TryGetSpawnPoint(spawnId, out Vector3 position, out Quaternion rotation))
            {
                Log.Error(LogChannel, "Unknown spawn point " + spawnId + ".");
                return false;
            }

            if (_registry.TryResolve(out IPlayerLocator locator) && locator.HasPlayer)
            {
                spawner.Teleport(position, rotation);
            }
            else
            {
                spawner.Spawn(position, rotation);
            }

            return true;
        }

        public void DespawnPlayer()
        {
            if (_registry.TryResolve(out IPlayerSpawner spawner) && _registry.TryResolve(out IPlayerLocator locator) && locator.HasPlayer)
            {
                spawner.Despawn();
            }
        }

        public void ReportFailure(string reason, string slotId)
        {
            Log.Warning(LogChannel, reason);
            _eventBus.Publish(new SessionFlowFailed(reason, slotId));
        }

        public void Dispose()
        {
            _deathSubscription?.Dispose();
            _tickRegistration?.Dispose();
            _deathSubscription = null;
            _tickRegistration = null;
        }

        private void OnPlayerDied(PlayerDied _) => _controller.OnPlayerDied();
    }
}
