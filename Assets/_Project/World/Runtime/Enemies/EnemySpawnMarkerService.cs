using System;
using System.Collections.Generic;
using HollowBelow.Contracts.World;
using HollowBelow.World.Domain;
using UnityEngine;

namespace HollowBelow.World.Enemies
{
    /// <summary>
    /// <see cref="IEnemySpawnMarkers"/> (W-11): enemy markers and patrol routes from FacilityLayout.json, converted once at
    /// startup into per-zone arrays. Queries copy into caller-provided lists and allocate nothing (as long as the caller's
    /// list has capacity). gameplay-ai decides activation and the active-enemy budget.
    /// </summary>
    public sealed class EnemySpawnMarkerService : IEnemySpawnMarkers
    {
        private readonly Dictionary<string, EnemySpawnMarker[]> _markersByZone = new Dictionary<string, EnemySpawnMarker[]>(StringComparer.Ordinal);
        private readonly Dictionary<string, Vector3[]> _routes = new Dictionary<string, Vector3[]>(StringComparer.Ordinal);

        public EnemySpawnMarkerService(FacilityLayout layout)
        {
            if (layout == null)
            {
                throw new ArgumentNullException(nameof(layout));
            }

            var byZone = new Dictionary<string, List<EnemySpawnMarker>>(StringComparer.Ordinal);
            foreach (SpawnDefinition spawn in layout.Spawns)
            {
                if (spawn.Kind != SpawnKind.Enemy || !layout.TryGetRoom(spawn.RoomId, out RoomDefinition room))
                {
                    continue;
                }

                Vector3 position = spawn.HasPosition
                    ? new Vector3(spawn.X, spawn.Y, spawn.Z)
                    : new Vector3(room.Rect.CenterX, room.Floor, room.Rect.CenterZ);
                var marker = new EnemySpawnMarker(spawn.Id, spawn.Archetype, room.ZoneId, position, Quaternion.Euler(0f, spawn.YawDegrees, 0f), spawn.RouteId);
                if (!byZone.TryGetValue(room.ZoneId, out List<EnemySpawnMarker> list))
                {
                    list = new List<EnemySpawnMarker>();
                    byZone.Add(room.ZoneId, list);
                }

                list.Add(marker);
            }

            foreach (KeyValuePair<string, List<EnemySpawnMarker>> pair in byZone)
            {
                _markersByZone.Add(pair.Key, pair.Value.ToArray());
            }

            foreach (PatrolRouteDefinition route in layout.Routes)
            {
                // Loop routes repeat the first point at the end so walkers can follow the array as-is.
                int count = route.Points.Count + (route.Loop && route.Points.Count > 1 ? 1 : 0);
                var points = new Vector3[count];
                for (int i = 0; i < route.Points.Count; i++)
                {
                    WorldPoint p = route.Points[i];
                    points[i] = new Vector3(p.X, p.Y, p.Z);
                }

                if (count > route.Points.Count)
                {
                    points[count - 1] = points[0];
                }

                _routes[route.Id] = points;
            }
        }

        public int GetMarkers(string zoneId, List<EnemySpawnMarker> results)
        {
            if (results == null || zoneId == null || !_markersByZone.TryGetValue(zoneId, out EnemySpawnMarker[] markers))
            {
                return 0;
            }

            for (int i = 0; i < markers.Length; i++)
            {
                results.Add(markers[i]);
            }

            return markers.Length;
        }

        public int GetPatrolRoute(string patrolRouteId, List<Vector3> results)
        {
            if (results == null || patrolRouteId == null || !_routes.TryGetValue(patrolRouteId, out Vector3[] points))
            {
                return 0;
            }

            for (int i = 0; i < points.Length; i++)
            {
                results.Add(points[i]);
            }

            return points.Length;
        }
    }
}
