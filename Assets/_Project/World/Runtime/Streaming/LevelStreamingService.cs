using System;
using System.Collections.Generic;
using HollowBelow.Contracts.Player;
using HollowBelow.Contracts.World;
using HollowBelow.Core.Events;
using HollowBelow.Core.Logging;
using HollowBelow.Core.Services;
using HollowBelow.Core.Ticking;
using HollowBelow.World.Domain;

namespace HollowBelow.World.Streaming
{
    /// <summary>
    /// Additive-scene level streaming (<see cref="ILevelStreamingService"/>).
    /// - Tracks the player against the facility layout's room volumes (no trigger colliders needed) and activates the zone
    ///   the player is in. Publishes <see cref="PlayerRoomChanged"/> on room changes.
    /// - Keeps the active zone plus the nearest reachable neighbours resident (<see cref="StreamingPlanner"/>, budget-limited).
    /// - Executes one scene operation at a time (unloads first to keep the memory peak low).
    /// One scene per zone (owner world-environment, other sessions deliver prefabs): "{prefix}" (art scene), falling back to
    /// the generated greybox "GB_{prefix}" while the art scene is not in the build.
    /// </summary>
    public sealed class LevelStreamingService : ILevelStreamingService, IInitializable, ITickable, IDisposable
    {
        /// <summary>Prefix of generated greybox scenes (ASSET_PIPELINE §3).</summary>
        public const string GreyboxPrefix = "GB_";

        /// <summary>Seconds between player-position checks.</summary>
        public const float TrackingInterval = 0.2f;

        private readonly FacilityLayout _layout;
        private readonly IEventBus _eventBus;
        private readonly ISceneLoader _loader;
        private readonly IServiceRegistry _registry;
        private readonly StreamingPlanner _planner;
        private readonly Dictionary<string, ZoneRuntime> _zones = new Dictionary<string, ZoneRuntime>(StringComparer.Ordinal);
        private readonly List<string> _desiredOrder = new List<string>();
        private readonly HashSet<string> _desired = new HashSet<string>(StringComparer.Ordinal);
        private readonly List<string> _residentScratch = new List<string>();

        private IPlayerLocator _playerLocator;
        private IDisposable _tickRegistration;
        private string _targetZoneId = string.Empty;
        private string _activeZoneId = string.Empty;
        private RoomDefinition _currentRoom;
        private bool _operationRunning;

        public LevelStreamingService(FacilityLayout layout, IEventBus eventBus, ISceneLoader loader, StreamingBudget budget, IServiceRegistry registry)
        {
            _layout = layout ?? throw new ArgumentNullException(nameof(layout));
            _eventBus = eventBus ?? throw new ArgumentNullException(nameof(eventBus));
            _loader = loader ?? throw new ArgumentNullException(nameof(loader));
            _registry = registry;
            _planner = new StreamingPlanner(new ZoneGraph(layout), budget);
            foreach (ZoneDefinition zone in layout.Zones)
            {
                _zones[zone.Id] = new ZoneRuntime(zone);
            }
        }

        public string ActiveZoneId => _activeZoneId;

        public bool IsBusy => _operationRunning || HasPendingWork();

        /// <summary>Room the player was last detected in (null before the first detection).</summary>
        public RoomDefinition CurrentRoom => _currentRoom;

        public void Initialize()
        {
            if (_registry == null)
            {
                return;
            }

            _registry.TryResolve(out _playerLocator);
            if (_registry.TryResolve(out ITickScheduler scheduler))
            {
                _tickRegistration = scheduler.Register(this, TickPhase.Update, 0, TrackingInterval);
            }
            else
            {
                Log.Warning(WorldLog.Channel, "ITickScheduler not registered: automatic zone tracking is disabled.");
            }
        }

        public void Dispose()
        {
            _tickRegistration?.Dispose();
            _tickRegistration = null;
        }

        public ZoneState GetZoneState(string zoneId) =>
            _zones.TryGetValue(zoneId ?? string.Empty, out ZoneRuntime zone) ? zone.State : ZoneState.Unloaded;

        public void RequestActivateZone(string zoneId)
        {
            if (!_layout.TryGetZone(zoneId, out ZoneDefinition zone))
            {
                Log.Error(WorldLog.Channel, "RequestActivateZone: unknown zone '" + zoneId + "'.");
                return;
            }

            WorldPoint reference = _currentRoom != null && string.Equals(_currentRoom.ZoneId, zoneId, StringComparison.Ordinal)
                ? new WorldPoint(_currentRoom.Rect.CenterX, _currentRoom.Floor, _currentRoom.Rect.CenterZ)
                : GetZoneReferencePoint(zone);
            Activate(zoneId, reference);
        }

        /// <summary>Activation with an explicit reference position (e.g. a save's player position before the player exists).</summary>
        public void RequestActivateZoneAt(string zoneId, float x, float y, float z)
        {
            if (!_layout.TryGetZone(zoneId, out _))
            {
                Log.Error(WorldLog.Channel, "RequestActivateZoneAt: unknown zone '" + zoneId + "'.");
                return;
            }

            Activate(zoneId, new WorldPoint(x, y, z));
        }

        /// <summary>Player tracking (interval tick).</summary>
        public void Tick(float deltaTime)
        {
            if (_playerLocator == null || !_playerLocator.TryGetPose(out PlayerPose pose))
            {
                return;
            }

            // Eye position: the audio listener sits on the camera (AudioZoneChanged contract).
            UpdatePlayerPosition(pose.EyePosition.x, pose.EyePosition.y, pose.EyePosition.z);
        }

        /// <summary>Feeds a player position (called by <see cref="Tick"/>; public for tests and scripted teleports).</summary>
        public void UpdatePlayerPosition(float x, float y, float z)
        {
            if (_currentRoom != null && _currentRoom.Contains(x, y, z))
            {
                return;
            }

            if (!_layout.TryFindRoomAt(x, y, z, out RoomDefinition room))
            {
                return; // Between rooms (door frames, shafts): keep the last room.
            }

            string previous = _currentRoom != null ? _currentRoom.Id : string.Empty;
            string previousAudioZone = _currentRoom != null ? _currentRoom.AudioZoneId : string.Empty;
            _currentRoom = room;
            _eventBus.Publish(new PlayerRoomChanged(previous, room.Id, room.ZoneId));
            if (!string.Equals(previousAudioZone, room.AudioZoneId, StringComparison.Ordinal))
            {
                _eventBus.Publish(new AudioZoneChanged(previousAudioZone, room.AudioZoneId));
            }
            Activate(room.ZoneId, new WorldPoint(x, y, z));
        }

        private void Activate(string zoneId, WorldPoint reference)
        {
            _targetZoneId = zoneId;
            _residentScratch.Clear();
            foreach (ZoneRuntime runtime in _zones.Values)
            {
                if (runtime.State != ZoneState.Unloaded)
                {
                    _residentScratch.Add(runtime.Definition.Id);
                }
            }

            StreamingPlan plan = _planner.Plan(zoneId, reference, _residentScratch);
            if (plan.ActiveZoneExceedsBudget)
            {
                Log.Warning(WorldLog.Channel, zoneId + " alone exceeds the streaming memory budget (" + plan.EstimatedMemoryMb + " MB).");
            }

            _desiredOrder.Clear();
            _desiredOrder.AddRange(plan.Desired);
            _desired.Clear();
            _desired.UnionWith(plan.Desired);
            Reconcile();
        }

        private bool HasPendingWork()
        {
            foreach (ZoneRuntime zone in _zones.Values)
            {
                bool resident = zone.State == ZoneState.Loaded || zone.State == ZoneState.Active;
                if (resident != _desired.Contains(zone.Definition.Id))
                {
                    return true;
                }
            }

            return _targetZoneId.Length > 0 && !string.Equals(_targetZoneId, _activeZoneId, StringComparison.Ordinal);
        }

        private void Reconcile()
        {
            if (_operationRunning)
            {
                return; // Called again when the running operation completes.
            }

            foreach (ZoneDefinition definition in _layout.Zones)
            {
                ZoneRuntime zone = _zones[definition.Id];
                if ((zone.State == ZoneState.Loaded || zone.State == ZoneState.Active) && !_desired.Contains(definition.Id))
                {
                    StartUnload(zone);
                    return;
                }
            }

            foreach (string zoneId in _desiredOrder)
            {
                ZoneRuntime zone = _zones[zoneId];
                if (zone.State == ZoneState.Unloaded)
                {
                    StartLoad(zone);
                    return;
                }
            }

            ApplyActivation();
        }

        private void ApplyActivation()
        {
            if (_targetZoneId.Length == 0 || string.Equals(_targetZoneId, _activeZoneId, StringComparison.Ordinal))
            {
                return;
            }

            ZoneRuntime target = _zones[_targetZoneId];
            if (target.State != ZoneState.Loaded)
            {
                return;
            }

            if (_activeZoneId.Length > 0 && _zones.TryGetValue(_activeZoneId, out ZoneRuntime previous) && previous.State == ZoneState.Active)
            {
                SetState(previous, ZoneState.Loaded);
            }

            _activeZoneId = _targetZoneId;
            SetState(target, ZoneState.Active);
        }

        private void StartLoad(ZoneRuntime zone)
        {
            _operationRunning = true;
            SetState(zone, ZoneState.Loading);
            List<string> scenes = ResolveScenes(zone);
            LoadNext(zone, scenes, 0);
        }

        private void LoadNext(ZoneRuntime zone, List<string> scenes, int index)
        {
            if (index >= scenes.Count)
            {
                _operationRunning = false;
                SetState(zone, ZoneState.Loaded);
                Reconcile();
                return;
            }

            string scene = scenes[index];
            if (_loader.IsLoaded(scene))
            {
                LoadNext(zone, scenes, index + 1);
                return;
            }

            _loader.LoadAdditive(scene, () => LoadNext(zone, scenes, index + 1));
        }

        private void StartUnload(ZoneRuntime zone)
        {
            _operationRunning = true;
            if (string.Equals(zone.Definition.Id, _activeZoneId, StringComparison.Ordinal))
            {
                _activeZoneId = string.Empty;
            }

            SetState(zone, ZoneState.Unloading);
            List<string> scenes = ResolveScenes(zone);
            UnloadNext(zone, scenes, scenes.Count - 1);
        }

        private void UnloadNext(ZoneRuntime zone, List<string> scenes, int index)
        {
            if (index < 0)
            {
                _operationRunning = false;
                SetState(zone, ZoneState.Unloaded);
                Reconcile();
                return;
            }

            _loader.Unload(scenes[index], () => UnloadNext(zone, scenes, index - 1));
        }

        private List<string> ResolveScenes(ZoneRuntime zone)
        {
            if (zone.Scenes != null)
            {
                return zone.Scenes;
            }

            var scenes = new List<string>(1);
            string prefix = zone.Definition.ScenePrefix;
            if (_loader.CanLoad(prefix))
            {
                scenes.Add(prefix);
            }
            else if (_loader.CanLoad(GreyboxPrefix + prefix))
            {
                scenes.Add(GreyboxPrefix + prefix);
            }

            if (scenes.Count == 0)
            {
                Log.Warning(WorldLog.Channel, "No scenes in build for " + zone.Definition.Id + " (prefix '" + prefix + "').");
            }

            zone.Scenes = scenes;
            return scenes;
        }

        private WorldPoint GetZoneReferencePoint(ZoneDefinition zone)
        {
            IReadOnlyList<RoomDefinition> rooms = _layout.GetRoomsInZone(zone.Id);
            if (rooms.Count == 0)
            {
                return new WorldPoint(0f, 0f, 0f);
            }

            RoomDefinition first = rooms[0];
            return new WorldPoint(first.Rect.CenterX, first.Floor, first.Rect.CenterZ);
        }

        private void SetState(ZoneRuntime zone, ZoneState state)
        {
            if (zone.State == state)
            {
                return;
            }

            zone.State = state;
            Log.Debug(WorldLog.Channel, zone.Definition.Id + " -> " + state);
            _eventBus.Publish(new ZoneStateChanged(zone.Definition.Id, state));
        }

        private sealed class ZoneRuntime
        {
            public ZoneRuntime(ZoneDefinition definition)
            {
                Definition = definition;
            }

            public ZoneDefinition Definition { get; }

            public ZoneState State { get; set; }

            /// <summary>Resolved on first use (build content does not change at runtime).</summary>
            public List<string> Scenes { get; set; }
        }
    }
}
