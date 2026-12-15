using System;
using System.Collections.Generic;
using HollowBelow.Contracts.World;
using HollowBelow.Core.Events;
using HollowBelow.Core.Logging;
using HollowBelow.Core.Save;
using HollowBelow.Core.Services;
using HollowBelow.World.Domain;

namespace HollowBelow.World.Power
{
    /// <summary>
    /// Facility power grids (<see cref="IPowerGridService"/>). Grids and their initial state come from the facility layout.
    /// Persistence: save section "world.power" stores the grids whose state differs from the initial state
    /// (<see cref="ISaveable"/>, ARCHITECTURE §7). Publishes <see cref="PowerStateChanged"/> on every effective change,
    /// including changes caused by loading a save or starting a new game.
    /// </summary>
    public sealed class PowerGridService : IPowerGridService, ISaveable, IInitializable, IDisposable
    {
        public const string SaveSectionKey = "world.power";
        private const string ToggledKey = "toggled";

        private readonly IEventBus _eventBus;
        private readonly IServiceRegistry _registry;
        private readonly Dictionary<string, bool> _initial = new Dictionary<string, bool>(StringComparer.Ordinal);
        private readonly HashSet<string> _toggled = new HashSet<string>(StringComparer.Ordinal);
        private readonly Dictionary<string, bool> _lastPublished = new Dictionary<string, bool>(StringComparer.Ordinal);
        private readonly List<string> _scratch = new List<string>();
        private ISaveService _saveService;

        public PowerGridService(FacilityLayout layout, IEventBus eventBus, IServiceRegistry registry)
        {
            if (layout == null)
            {
                throw new ArgumentNullException(nameof(layout));
            }

            _eventBus = eventBus ?? throw new ArgumentNullException(nameof(eventBus));
            _registry = registry;
            foreach (PowerGridDefinition grid in layout.PowerGrids)
            {
                _initial[grid.Id] = grid.InitiallyPowered;
                _lastPublished[grid.Id] = grid.InitiallyPowered;
            }
        }

        public string SaveKey => SaveSectionKey;

        public int SaveVersion => 1;

        public void Initialize()
        {
            if (_registry != null && _registry.TryResolve(out _saveService))
            {
                _saveService.Register(this);
            }
            else
            {
                Log.Warning(WorldLog.Channel, "ISaveService not registered: power grid state will not be saved.");
            }
        }

        public void Dispose()
        {
            _saveService?.Unregister(this);
            _saveService = null;
        }

        public bool IsPowered(string gridId)
        {
            if (!_initial.TryGetValue(gridId ?? string.Empty, out bool initial))
            {
                return false;
            }

            return initial ^ _toggled.Contains(gridId);
        }

        public void SetPowered(string gridId, bool powered)
        {
            if (!_initial.TryGetValue(gridId ?? string.Empty, out bool initial))
            {
                Log.Warning(WorldLog.Channel, "SetPowered: unknown power grid '" + gridId + "'.");
                return;
            }

            if (powered != initial)
            {
                _toggled.Add(gridId);
            }
            else
            {
                _toggled.Remove(gridId);
            }

            PublishIfChanged(gridId);
        }

        public void Capture(ISaveWriter writer)
        {
            _scratch.Clear();
            _scratch.AddRange(_toggled);
            _scratch.Sort(StringComparer.Ordinal);
            writer.WriteStringList(ToggledKey, _scratch);
        }

        public void Restore(ISaveReader reader)
        {
            _toggled.Clear();
            if (reader != null && reader.TryGetStringList(ToggledKey, out IReadOnlyList<string> toggled))
            {
                for (int i = 0; i < toggled.Count; i++)
                {
                    if (_initial.ContainsKey(toggled[i]))
                    {
                        _toggled.Add(toggled[i]);
                    }
                    else
                    {
                        Log.Warning(WorldLog.Channel, "Save contains unknown power grid '" + toggled[i] + "' (ignored).");
                    }
                }
            }

            foreach (string gridId in _initial.Keys)
            {
                PublishIfChanged(gridId);
            }
        }

        private void PublishIfChanged(string gridId)
        {
            bool powered = IsPowered(gridId);
            if (_lastPublished.TryGetValue(gridId, out bool last) && last == powered)
            {
                return;
            }

            _lastPublished[gridId] = powered;
            Log.Info(WorldLog.Channel, "Power grid " + gridId + (powered ? " ON" : " OFF"));
            _eventBus.Publish(new PowerStateChanged(gridId, powered));
        }
    }
}
