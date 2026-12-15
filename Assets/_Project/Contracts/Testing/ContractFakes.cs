using System;
using System.Collections.Generic;
using HollowBelow.Contracts.Audio;
using HollowBelow.Contracts.Coupling;
using HollowBelow.Contracts.Inventory;
using HollowBelow.Contracts.Localization;
using HollowBelow.Contracts.Performance;
using HollowBelow.Contracts.Player;
using HollowBelow.Contracts.Puzzles;
using HollowBelow.Contracts.Rendering;
using HollowBelow.Contracts.Story;
using HollowBelow.Contracts.World;
using HollowBelow.Core.Events;
using UnityEngine;

namespace HollowBelow.Contracts.Testing
{
    // Deterministic in-memory implementations of every cross-session contract, for unit tests of all sessions.
    // They implement the documented contract semantics in the simplest correct way and record calls for assertions.
    // Never register these in production installers.

    public sealed class FakeInventory : IInventoryService
    {
        private readonly Dictionary<string, int> _counts = new Dictionary<string, int>(StringComparer.Ordinal);
        private readonly IEventBus _eventBus;

        public FakeInventory(IEventBus eventBus = null, int maxPerItem = int.MaxValue)
        {
            _eventBus = eventBus;
            MaxPerItem = maxPerItem;
        }

        public int MaxPerItem { get; }

        public bool HasItem(string itemId) => GetCount(itemId) > 0;

        public int GetCount(string itemId) => itemId != null && _counts.TryGetValue(itemId, out int count) ? count : 0;

        public bool TryAdd(string itemId, int count = 1)
        {
            if (string.IsNullOrEmpty(itemId) || count <= 0 || GetCount(itemId) + (long)count > MaxPerItem)
            {
                return false;
            }

            int next = GetCount(itemId) + count;
            _counts[itemId] = next;
            _eventBus?.Publish(new InventoryChanged(itemId, InventoryChangeKind.Added, count, next));
            return true;
        }

        public bool TryRemove(string itemId, int count = 1)
        {
            if (count <= 0 || GetCount(itemId) < count)
            {
                return false;
            }

            int next = GetCount(itemId) - count;
            if (next == 0)
            {
                _counts.Remove(itemId);
            }
            else
            {
                _counts[itemId] = next;
            }

            _eventBus?.Publish(new InventoryChanged(itemId, InventoryChangeKind.Removed, -count, next));
            return true;
        }
    }

    public sealed class FakeAudioCueService : IAudioCueService
    {
        private readonly HashSet<string> _knownCues;
        private readonly HashSet<int> _playing = new HashSet<int>();
        private int _nextHandle = 1;

        /// <param name="knownCues">Cue ids that exist; null = every cue exists.</param>
        public FakeAudioCueService(IEnumerable<string> knownCues = null)
        {
            _knownCues = knownCues == null ? null : new HashSet<string>(knownCues, StringComparer.Ordinal);
        }

        public List<AudioCueRequest> Played { get; } = new List<AudioCueRequest>();

        public List<AudioHandle> Stopped { get; } = new List<AudioHandle>();

        public bool HasCue(string cueId) => !string.IsNullOrEmpty(cueId) && (_knownCues == null || _knownCues.Contains(cueId));

        public AudioHandle Play(in AudioCueRequest request)
        {
            if (!HasCue(request.CueId))
            {
                return default;
            }

            Played.Add(request);
            var handle = new AudioHandle(_nextHandle++);
            _playing.Add(handle.Id);
            return handle;
        }

        public void Stop(AudioHandle handle, float fadeOutSeconds = 0f)
        {
            if (handle.IsValid && _playing.Remove(handle.Id))
            {
                Stopped.Add(handle);
            }
        }

        public bool IsPlaying(AudioHandle handle) => handle.IsValid && _playing.Contains(handle.Id);
    }

    public sealed class FakeStoryState : IStoryState
    {
        private readonly Dictionary<string, bool> _flags = new Dictionary<string, bool>(StringComparer.Ordinal);
        private readonly Dictionary<string, int> _counters = new Dictionary<string, int>(StringComparer.Ordinal);
        private readonly IEventBus _eventBus;

        public FakeStoryState(IEventBus eventBus = null)
        {
            _eventBus = eventBus;
        }

        public bool GetFlag(string flagId) => flagId != null && _flags.TryGetValue(flagId, out bool value) && value;

        public void SetFlag(string flagId, bool value)
        {
            if (GetFlag(flagId) == value && _flags.ContainsKey(flagId))
            {
                return;
            }

            _flags[flagId] = value;
            _eventBus?.Publish(new StoryFlagChanged(flagId, value));
        }

        public int GetCounter(string counterId) => counterId != null && _counters.TryGetValue(counterId, out int value) ? value : 0;

        public void SetCounter(string counterId, int value) => _counters[counterId] = value;
    }

    public sealed class FakePlayer : IPlayerLocator, IPlayerSpawner, IPlayerInputLock
    {
        private int _locks;

        public bool HasPlayer { get; private set; }

        public PlayerPose Pose { get; set; }

        public Transform PlayerRoot { get; set; }

        public bool IsLocked => _locks > 0;

        public List<string> LockReasons { get; } = new List<string>();

        public bool TryGetPose(out PlayerPose pose)
        {
            pose = Pose;
            return HasPlayer;
        }

        public void Spawn(Vector3 position, Quaternion rotation)
        {
            HasPlayer = true;
            Pose = new PlayerPose(position, new Vector3(position.x, position.y + 1.65f, position.z), new Vector3(0f, 0f, 1f), false, false);
        }

        public void Teleport(Vector3 position, Quaternion rotation) => Spawn(position, rotation);

        public void Despawn() => HasPlayer = false;

        public IDisposable Acquire(string reason)
        {
            _locks++;
            LockReasons.Add(reason ?? string.Empty);
            return new Releaser(this);
        }

        private sealed class Releaser : IDisposable
        {
            private FakePlayer _owner;

            public Releaser(FakePlayer owner) => _owner = owner;

            public void Dispose()
            {
                if (_owner != null)
                {
                    _owner._locks--;
                    _owner = null;
                }
            }
        }
    }

    /// <summary>Completes every request immediately and publishes the same state sequence as the real service.</summary>
    public sealed class FakeLevelStreaming : ILevelStreamingService
    {
        private readonly Dictionary<string, ZoneState> _states = new Dictionary<string, ZoneState>(StringComparer.Ordinal);
        private readonly IEventBus _eventBus;

        public FakeLevelStreaming(IEventBus eventBus = null)
        {
            _eventBus = eventBus;
        }

        public string ActiveZoneId { get; private set; } = string.Empty;

        public bool IsBusy => false;

        public ZoneState GetZoneState(string zoneId) => zoneId != null && _states.TryGetValue(zoneId, out ZoneState state) ? state : ZoneState.Unloaded;

        public void RequestActivateZone(string zoneId)
        {
            if (!string.IsNullOrEmpty(ActiveZoneId) && ActiveZoneId != zoneId)
            {
                Set(ActiveZoneId, ZoneState.Loaded);
            }

            Set(zoneId, ZoneState.Loading);
            Set(zoneId, ZoneState.Loaded);
            ActiveZoneId = zoneId;
            Set(zoneId, ZoneState.Active);
        }

        private void Set(string zoneId, ZoneState state)
        {
            _states[zoneId] = state;
            _eventBus?.Publish(new ZoneStateChanged(zoneId, state));
        }
    }

    public sealed class FakeSpawnPoints : ISpawnPointRegistry
    {
        private readonly Dictionary<string, (Vector3 Position, Quaternion Rotation)> _points =
            new Dictionary<string, (Vector3, Quaternion)>(StringComparer.Ordinal);

        public void Add(string spawnId, Vector3 position, Quaternion rotation) => _points[spawnId] = (position, rotation);

        public bool TryGetSpawnPoint(string spawnId, out Vector3 position, out Quaternion rotation)
        {
            if (spawnId != null && _points.TryGetValue(spawnId, out var point))
            {
                position = point.Position;
                rotation = point.Rotation;
                return true;
            }

            position = default;
            rotation = Quaternion.identity;
            return false;
        }
    }

    public sealed class FakePowerGrid : IPowerGridService
    {
        private readonly HashSet<string> _powered = new HashSet<string>(StringComparer.Ordinal);
        private readonly IEventBus _eventBus;

        public FakePowerGrid(IEventBus eventBus = null)
        {
            _eventBus = eventBus;
        }

        public bool IsPowered(string gridId) => gridId != null && _powered.Contains(gridId);

        public void SetPowered(string gridId, bool powered)
        {
            bool changed = powered ? _powered.Add(gridId) : _powered.Remove(gridId);
            if (changed)
            {
                _eventBus?.Publish(new PowerStateChanged(gridId, powered));
            }
        }
    }

    public sealed class FakeLocalization : ILocalizationService
    {
        private readonly Dictionary<string, Dictionary<string, string>> _tables = new Dictionary<string, Dictionary<string, string>>(StringComparer.Ordinal);
        private readonly IEventBus _eventBus;

        public FakeLocalization(IEventBus eventBus = null, string language = "de")
        {
            _eventBus = eventBus;
            CurrentLanguage = language;
            _tables["de"] = new Dictionary<string, string>(StringComparer.Ordinal);
            _tables["en"] = new Dictionary<string, string>(StringComparer.Ordinal);
        }

        public string CurrentLanguage { get; private set; }

        public void Add(string language, string key, string value) => _tables[language][key] = value;

        public string Get(string key) => TryGet(key, out string value) ? value : "[" + key + "]";

        public bool TryGet(string key, out string value)
        {
            value = null;
            return key != null && _tables[CurrentLanguage].TryGetValue(key, out value);
        }

        public bool SetLanguage(string languageCode)
        {
            if (languageCode == null || !_tables.ContainsKey(languageCode))
            {
                return false;
            }

            if (languageCode != CurrentLanguage)
            {
                CurrentLanguage = languageCode;
                _eventBus?.Publish(new LanguageChanged(languageCode));
            }

            return true;
        }
    }

    public sealed class FakeQualityService : IQualityService
    {
        private readonly IEventBus _eventBus;

        public FakeQualityService(IEventBus eventBus = null, QualityTier initial = QualityTier.Medium)
        {
            _eventBus = eventBus;
            CurrentTier = initial;
        }

        public QualityTier CurrentTier { get; private set; }

        public bool AutoQualityEnabled { get; private set; } = true;

        public float CurrentRenderScale { get; set; } = 0.75f;

        public void SetTier(QualityTier tier)
        {
            if (tier == CurrentTier)
            {
                return;
            }

            QualityTier previous = CurrentTier;
            CurrentTier = tier;
            _eventBus?.Publish(new QualityTierChanged(previous, tier));
        }

        public void SetAutoQuality(bool enabled) => AutoQualityEnabled = enabled;
    }

    public sealed class FakePerformanceMonitor : IPerformanceMonitor
    {
        public PerformanceSnapshot Snapshot { get; set; }

        public int ResetCount { get; private set; }

        public PerformanceSnapshot GetSnapshot() => Snapshot;

        public void ResetWindow() => ResetCount++;
    }

    public sealed class FakeCouplingState : ICouplingState
    {
        private readonly IEventBus _eventBus;
        private float _coupling;

        public FakeCouplingState(IEventBus eventBus = null)
        {
            _eventBus = eventBus;
        }

        public float Coupling01 => _coupling < StoryFloor01 ? StoryFloor01 : _coupling;

        public float StoryFloor01 { get; private set; }

        public bool IsDampened { get; private set; }

        public void SetStoryFloor(float floor01) => StoryFloor01 = floor01 < 0f ? 0f : (floor01 > 1f ? 1f : floor01);

        /// <summary>Test hook: sets the raw coupling and publishes <see cref="CouplingChanged"/>.</summary>
        public void Set(float coupling01, bool dampened = false)
        {
            _coupling = coupling01 < 0f ? 0f : (coupling01 > 1f ? 1f : coupling01);
            IsDampened = dampened;
            _eventBus?.Publish(new CouplingChanged(Coupling01, IsDampened));
        }
    }

    /// <summary>Uniform hum presence everywhere except positions registered as quiet rooms (exact match).</summary>
    public sealed class FakeHumField : IHumField
    {
        private readonly IEventBus _eventBus;
        private readonly List<Vector3> _quietRooms = new List<Vector3>();

        public FakeHumField(IEventBus eventBus = null, float basePresence01 = 1f)
        {
            _eventBus = eventBus;
            BasePresence01 = basePresence01;
        }

        public float BasePresence01 { get; set; }

        public float GlobalIntensity01 { get; private set; } = 1f;

        public void AddQuietRoom(Vector3 position) => _quietRooms.Add(position);

        public bool IsQuietRoom(Vector3 position)
        {
            for (int i = 0; i < _quietRooms.Count; i++)
            {
                Vector3 q = _quietRooms[i];
                if (q.x == position.x && q.y == position.y && q.z == position.z)
                {
                    return true;
                }
            }

            return false;
        }

        public float GetPresence(Vector3 position) => IsQuietRoom(position) ? 0f : BasePresence01 * GlobalIntensity01;

        public void SetGlobalIntensity(float intensity01)
        {
            float clamped = intensity01 < 0f ? 0f : (intensity01 > 1f ? 1f : intensity01);
            if (clamped == GlobalIntensity01)
            {
                return;
            }

            GlobalIntensity01 = clamped;
            _eventBus?.Publish(new HumIntensityChanged(clamped));
        }
    }

    public sealed class FakePuzzles : IPuzzleQuery
    {
        private readonly Dictionary<string, bool> _solved = new Dictionary<string, bool>(StringComparer.Ordinal);
        private readonly IEventBus _eventBus;

        public FakePuzzles(IEventBus eventBus = null)
        {
            _eventBus = eventBus;
        }

        public void Add(string puzzleId) => _solved[puzzleId] = false;

        public void Solve(string puzzleId)
        {
            if (_solved.TryGetValue(puzzleId, out bool solved) && solved)
            {
                return;
            }

            _solved[puzzleId] = true;
            _eventBus?.Publish(new PuzzleSolved(puzzleId));
        }

        public bool IsKnown(string puzzleId) => puzzleId != null && _solved.ContainsKey(puzzleId);

        public bool IsSolved(string puzzleId) => puzzleId != null && _solved.TryGetValue(puzzleId, out bool solved) && solved;
    }

    public sealed class FakeWorldLayout : IWorldLayoutQuery
    {
        private static readonly string[] None = Array.Empty<string>();
        private readonly Dictionary<string, (string[] Items, string[] Flags, string[] Grids)> _locks =
            new Dictionary<string, (string[], string[], string[])>(StringComparer.Ordinal);

        public string RoomAtAnyPosition { get; set; } = string.Empty;

        public string ZoneAtAnyPosition { get; set; } = string.Empty;

        public void AddLock(string connectionId, string[] items = null, string[] flags = null, string[] grids = null) =>
            _locks[connectionId] = (items ?? None, flags ?? None, grids ?? None);

        public bool TryGetLock(string connectionId, out IReadOnlyList<string> requiredItemIds, out IReadOnlyList<string> requiredFlagIds, out IReadOnlyList<string> requiredGridIds)
        {
            if (connectionId != null && _locks.TryGetValue(connectionId, out var l))
            {
                requiredItemIds = l.Items;
                requiredFlagIds = l.Flags;
                requiredGridIds = l.Grids;
                return true;
            }

            requiredItemIds = None;
            requiredFlagIds = None;
            requiredGridIds = None;
            return false;
        }

        public bool TryGetRoomAt(Vector3 position, out string roomId, out string zoneId)
        {
            roomId = RoomAtAnyPosition;
            zoneId = ZoneAtAnyPosition;
            return roomId.Length > 0;
        }
    }

    public sealed class FakeEnemySpawnMarkers : IEnemySpawnMarkers
    {
        private readonly List<EnemySpawnMarker> _markers = new List<EnemySpawnMarker>();
        private readonly Dictionary<string, Vector3[]> _routes = new Dictionary<string, Vector3[]>(StringComparer.Ordinal);

        public void Add(EnemySpawnMarker marker) => _markers.Add(marker);

        public void AddRoute(string routeId, params Vector3[] points) => _routes[routeId] = points;

        public int GetMarkers(string zoneId, List<EnemySpawnMarker> results)
        {
            int added = 0;
            for (int i = 0; i < _markers.Count; i++)
            {
                if (_markers[i].ZoneId == zoneId)
                {
                    results.Add(_markers[i]);
                    added++;
                }
            }

            return added;
        }

        public int GetPatrolRoute(string patrolRouteId, List<Vector3> results)
        {
            if (patrolRouteId == null || !_routes.TryGetValue(patrolRouteId, out Vector3[] points))
            {
                return 0;
            }

            results.AddRange(points);
            return points.Length;
        }
    }
}
