using System;
using System.Collections.Generic;
using HollowBelow.AI.Spawning;
using HollowBelow.Contracts.World;
using HollowBelow.Gameplay;

namespace HollowBelow.AI.Engine
{
    /// <summary>
    /// Converts world-environment's spawn markers and patrol routes (Contracts.World.IEnemySpawnMarkers) into the
    /// engine-free spawning model. Uses only plain fields of Vector3/Quaternion (also compiled in the contract test harness).
    /// </summary>
    public static class SpawnMarkerMapping
    {
        public static SpawnMarker ToDomain(in EnemySpawnMarker marker)
        {
            var q = marker.Rotation;
            // Yaw of a Y-up quaternion (Unity convention), degrees.
            double yaw = Math.Atan2(2.0 * (q.w * q.y + q.x * q.z), 1.0 - 2.0 * (q.y * q.y + q.x * q.x)) * (180.0 / Math.PI);
            var p = marker.Position;
            return new SpawnMarker(marker.MarkerId, marker.ArchetypeId, marker.ZoneId, new Vec3(p.x, p.y, p.z), (float)yaw, marker.PatrolRouteId);
        }

        /// <summary>Reads all markers of a zone into <paramref name="results"/> (cleared first). Buffers are reused, no per-call allocation beyond growth.</summary>
        public static int ReadZone(IEnemySpawnMarkers source, string zoneId, List<EnemySpawnMarker> buffer, List<SpawnMarker> results)
        {
            buffer.Clear();
            results.Clear();
            if (source == null)
            {
                return 0;
            }

            source.GetMarkers(zoneId, buffer);
            for (int i = 0; i < buffer.Count; i++)
            {
                results.Add(ToDomain(buffer[i]));
            }

            return results.Count;
        }

        public static int ReadRoute(IEnemySpawnMarkers source, string routeId, List<UnityEngine.Vector3> buffer, List<Vec3> results)
        {
            buffer.Clear();
            results.Clear();
            if (source == null || string.IsNullOrEmpty(routeId))
            {
                return 0;
            }

            source.GetPatrolRoute(routeId, buffer);
            for (int i = 0; i < buffer.Count; i++)
            {
                results.Add(new Vec3(buffer[i].x, buffer[i].y, buffer[i].z));
            }

            return results.Count;
        }
    }
}
