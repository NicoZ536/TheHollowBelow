using System;
using System.Collections.Generic;
using HollowBelow.Contracts.World;
using HollowBelow.Core.Logging;
using HollowBelow.World.Domain;
using UnityEngine;

namespace HollowBelow.World.Spawning
{
    /// <summary>
    /// Named spawn points (<see cref="ISpawnPointRegistry"/>). Exact transforms come from <see cref="SpawnPoint"/> components
    /// in loaded zone scenes. For zones that are not loaded yet (loading a save), the registry falls back to the centre of the
    /// spawn's room from the facility layout so the session flow can stream the zone in before placing the player.
    /// </summary>
    public sealed class SpawnPointRegistry : ISpawnPointRegistry
    {
        private readonly FacilityLayout _layout;
        private readonly Dictionary<string, Transform> _points = new Dictionary<string, Transform>(StringComparer.Ordinal);
        private readonly Dictionary<string, string> _roomBySpawn = new Dictionary<string, string>(StringComparer.Ordinal);
        private readonly Dictionary<string, SpawnDefinition> _definitions = new Dictionary<string, SpawnDefinition>(StringComparer.Ordinal);

        public SpawnPointRegistry(FacilityLayout layout)
        {
            _layout = layout ?? throw new ArgumentNullException(nameof(layout));
            foreach (SpawnDefinition spawn in layout.Spawns)
            {
                _roomBySpawn[spawn.Id] = spawn.RoomId;
                _definitions[spawn.Id] = spawn;
            }
        }

        public int RegisteredCount => _points.Count;

        public void Register(string spawnId, Transform point)
        {
            if (string.IsNullOrEmpty(spawnId) || point == null)
            {
                return;
            }

            if (_points.TryGetValue(spawnId, out Transform existing) && existing != null && existing != point)
            {
                Log.Warning(WorldLog.Channel, "Spawn point '" + spawnId + "' registered twice (" + existing.name + ", " + point.name + ").");
            }

            _points[spawnId] = point;
        }

        public void Unregister(string spawnId, Transform point)
        {
            if (spawnId != null && _points.TryGetValue(spawnId, out Transform existing) && existing == point)
            {
                _points.Remove(spawnId);
            }
        }

        public bool TryGetSpawnPoint(string spawnId, out Vector3 position, out Quaternion rotation)
        {
            if (spawnId != null && _points.TryGetValue(spawnId, out Transform point) && point != null)
            {
                position = point.position;
                rotation = point.rotation;
                return true;
            }

            return TryGetLayoutFallback(spawnId, out position, out rotation);
        }

        /// <summary>Position from the layout: exact data position/yaw if defined, otherwise the room centre on the floor. Zone of the spawn: see <see cref="TryGetZoneOfSpawn"/>.</summary>
        public bool TryGetLayoutFallback(string spawnId, out Vector3 position, out Quaternion rotation)
        {
            rotation = Quaternion.identity;
            position = Vector3.zero;
            if (spawnId == null || !_roomBySpawn.TryGetValue(spawnId, out string roomId) || !_layout.TryGetRoom(roomId, out RoomDefinition room))
            {
                return false;
            }

            if (_definitions.TryGetValue(spawnId, out SpawnDefinition definition) && definition.HasPosition)
            {
                position = new Vector3(definition.X, definition.Y, definition.Z);
                rotation = Quaternion.Euler(0f, definition.YawDegrees, 0f);
                return true;
            }

            position = new Vector3(room.Rect.CenterX, room.Floor + 0.05f, room.Rect.CenterZ);
            return true;
        }

        public bool TryGetZoneOfSpawn(string spawnId, out string zoneId)
        {
            zoneId = string.Empty;
            if (spawnId == null || !_roomBySpawn.TryGetValue(spawnId, out string roomId) || !_layout.TryGetRoom(roomId, out RoomDefinition room))
            {
                return false;
            }

            zoneId = room.ZoneId;
            return true;
        }
    }
}
