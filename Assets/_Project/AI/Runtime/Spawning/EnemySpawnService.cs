using System;
using System.Collections.Generic;
using HollowBelow.AI.Brain;
using HollowBelow.AI.Perception;
using HollowBelow.AI.Spawning;
using HollowBelow.Contracts.World;
using HollowBelow.Core.Events;
using HollowBelow.Core.Services;
using HollowBelow.Gameplay;
using HollowBelow.Gameplay.Engine;
using UnityEngine;

namespace HollowBelow.AI.Engine
{
    /// <summary>Archetype id → enemy prefab (prefab root carries NavMeshAgent + EnemyController).</summary>
    [CreateAssetMenu(menuName = "Hollow Below/AI/Enemy Prefab Catalog", fileName = "AI_EnemyPrefabs")]
    public sealed class EnemyPrefabCatalogAsset : ScriptableObject
    {
        [Serializable]
        public struct Entry
        {
            [Tooltip("Contracts.Ids.EnemyIds value")] public string ArchetypeId;
            public EnemyController Prefab;
        }

        public List<Entry> Entries = new List<Entry>();

        public EnemyController Find(string archetypeId)
        {
            foreach (Entry e in Entries)
            {
                if (e.ArchetypeId == archetypeId)
                {
                    return e.Prefab;
                }
            }

            return null;
        }
    }

    /// <summary>
    /// Spawns enemies from world-environment's markers (Contracts.World.IEnemySpawnMarkers) when a zone becomes active and
    /// removes them when it unloads. Selection rules live in the domain <see cref="EnemySpawnPlanner"/> (max 4 active,
    /// never near/visible to the player). Patrol routes come from the same contract.
    /// </summary>
    public sealed class EnemySpawnService : IDisposable
    {
        private readonly IServiceRegistry _services;
        private readonly AIDirectorHandle _director;
        private readonly List<IDisposable> _subscriptions = new List<IDisposable>();
        private readonly List<EnemySpawnMarker> _markerBuffer = new List<EnemySpawnMarker>();
        private readonly List<SpawnMarker> _markers = new List<SpawnMarker>();
        private readonly List<SpawnMarker> _toSpawn = new List<SpawnMarker>();
        private readonly List<string> _toDespawn = new List<string>();
        private readonly List<Vector3> _routeBuffer = new List<Vector3>();
        private readonly List<Vec3> _route = new List<Vec3>();
        private readonly Dictionary<string, EnemyController> _spawned = new Dictionary<string, EnemyController>(StringComparer.Ordinal);
        private IEnemySpawnMarkers _source;
        private bool _warnedMissing;
        private Transform _staging;

        public EnemySpawnService(IServiceRegistry services, IEventBus bus, AIDirectorHandle director)
        {
            _services = services;
            _director = director;
            Planner = new EnemySpawnPlanner(Director.AIDirector.MaxActiveEnemies, new[] { "enemy.listener", "enemy.watcher", "enemy.hunter" });
            _subscriptions.Add(bus.Subscribe<ZoneStateChanged>(OnZoneState));
        }

        public EnemySpawnPlanner Planner { get; }

        /// <summary>Set by <see cref="AIContentLoader"/>.</summary>
        public EnemyPrefabCatalogAsset Prefabs { get; set; }

        public int SpawnedCount => _spawned.Count;

        public void Dispose()
        {
            foreach (IDisposable s in _subscriptions)
            {
                s.Dispose();
            }

            _subscriptions.Clear();
        }

        private void OnZoneState(ZoneStateChanged change)
        {
            if (change.State == ZoneState.Active)
            {
                SpawnZone(change.ZoneId);
            }
            else if (change.State == ZoneState.Unloading || change.State == ZoneState.Unloaded)
            {
                DespawnZone(change.ZoneId);
            }
        }

        private void SpawnZone(string zoneId)
        {
            if (_source == null && !_services.TryResolve(out _source))
            {
                if (!_warnedMissing)
                {
                    _warnedMissing = true;
                    Debug.LogWarning("[AI] IEnemySpawnMarkers not registered (world-environment W-11); marker spawns disabled.");
                }

                return;
            }

            if (Prefabs == null)
            {
                Debug.LogWarning("[AI] No EnemyPrefabCatalogAsset assigned on AIContentLoader; marker spawns disabled.");
                return;
            }

            SpawnMarkerMapping.ReadZone(_source, zoneId, _markerBuffer, _markers);
            Planner.ExternallyActive = Math.Max(0, _director.Director.Enemies.Count - _spawned.Count);
            bool hasPlayer = _director.Player.TryGetSignature(out PlayerSignature player);
            Vec3 playerPos = hasPlayer ? player.Position : new Vec3(float.MaxValue, 0f, float.MaxValue);
            Planner.PlanZoneActivated(zoneId, _markers, playerPos,
                hasPlayer ? p => PlayerView.CanPlayerSee(player, new Vec3(p.x, p.y + 1f, p.z), _director.World) : (Func<Vec3, bool>)null, _toSpawn);

            foreach (SpawnMarker marker in _toSpawn)
            {
                EnemyController prefab = Prefabs.Find(marker.ArchetypeId);
                if (prefab == null)
                {
                    Debug.LogWarning("[AI] No prefab for archetype " + marker.ArchetypeId);
                    continue;
                }

                SpawnMarkerMapping.ReadRoute(_source, marker.PatrolRouteId, _routeBuffer, _route);
                // Instantiate under an inactive parent so Awake/Start run only after Configure (prefab asset untouched).
                EnemyController enemy = UnityEngine.Object.Instantiate(prefab, marker.Position.ToUnity(), Quaternion.Euler(0f, marker.YawDegrees, 0f), Staging());
                enemy.name = marker.MarkerId;
                enemy.Configure(marker.ArchetypeId, _route.Count > 0 ? new PatrolRoute(_route, true) : null);
                enemy.transform.SetParent(null, true);
                _spawned[marker.MarkerId] = enemy;
            }
        }

        private Transform Staging()
        {
            if (_staging == null)
            {
                var go = new GameObject("[AI.SpawnStaging]");
                go.SetActive(false);
                UnityEngine.Object.DontDestroyOnLoad(go);
                _staging = go.transform;
            }

            return _staging;
        }

        private void DespawnZone(string zoneId)
        {
            Planner.PlanZoneDeactivated(zoneId, _toDespawn);
            foreach (string markerId in _toDespawn)
            {
                if (_spawned.TryGetValue(markerId, out EnemyController enemy))
                {
                    _spawned.Remove(markerId);
                    if (enemy != null)
                    {
                        UnityEngine.Object.Destroy(enemy.gameObject);
                    }
                }
            }
        }
    }

    /// <summary>Access to AI internals the spawn service needs (director, player signature, perception world).</summary>
    public sealed class AIDirectorHandle
    {
        public AIDirectorHandle(Director.AIDirector director, IPlayerSignatureSource player, IPerceptionWorld world)
        {
            Director = director;
            Player = player;
            World = world;
        }

        public Director.AIDirector Director { get; }

        public IPlayerSignatureSource Player { get; }

        public IPerceptionWorld World { get; }
    }
}
