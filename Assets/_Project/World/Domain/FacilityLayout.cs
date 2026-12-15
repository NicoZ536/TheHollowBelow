using System;
using System.Collections.Generic;

namespace HollowBelow.World.Domain
{
    /// <summary>
    /// The facility's structural description: zones (streaming units), rooms, connections, power grids, spawns and triggers.
    /// Source: Resources/World/FacilityLayout.json (single source of truth, docs/systems/world.md §3).
    /// Immutable after construction; safe to share between systems.
    /// </summary>
    public sealed class FacilityLayout
    {
        private readonly Dictionary<string, ZoneDefinition> _zones = new Dictionary<string, ZoneDefinition>(StringComparer.Ordinal);
        private readonly Dictionary<string, RoomDefinition> _rooms = new Dictionary<string, RoomDefinition>(StringComparer.Ordinal);
        private readonly Dictionary<string, ConnectionDefinition> _connections = new Dictionary<string, ConnectionDefinition>(StringComparer.Ordinal);
        private readonly Dictionary<string, PowerGridDefinition> _grids = new Dictionary<string, PowerGridDefinition>(StringComparer.Ordinal);
        private readonly Dictionary<string, List<ConnectionDefinition>> _connectionsByRoom = new Dictionary<string, List<ConnectionDefinition>>(StringComparer.Ordinal);
        private readonly Dictionary<string, List<RoomDefinition>> _roomsByZone = new Dictionary<string, List<RoomDefinition>>(StringComparer.Ordinal);
        private readonly Dictionary<string, LightingProfileDefinition> _lighting = new Dictionary<string, LightingProfileDefinition>(StringComparer.Ordinal);
        private readonly Dictionary<string, PatrolRouteDefinition> _routes = new Dictionary<string, PatrolRouteDefinition>(StringComparer.Ordinal);
        private readonly List<string> _duplicateIds = new List<string>();

        public FacilityLayout(
            string startRoomId,
            string goalRoomId,
            IReadOnlyList<LevelDefinition> levels,
            IReadOnlyList<ZoneDefinition> zones,
            IReadOnlyList<RoomDefinition> rooms,
            IReadOnlyList<ConnectionDefinition> connections,
            IReadOnlyList<PowerGridDefinition> powerGrids,
            IReadOnlyList<SpawnDefinition> spawns,
            IReadOnlyList<TriggerDefinition> triggers,
            IReadOnlyList<LightingProfileDefinition> lightingProfiles = null,
            IReadOnlyList<CheckpointDefinition> checkpoints = null,
            IReadOnlyList<PatrolRouteDefinition> routes = null)
        {
            Routes = routes ?? Array.Empty<PatrolRouteDefinition>();
            foreach (PatrolRouteDefinition route in Routes)
            {
                AddUnique(_routes, route.Id, route);
            }

            Checkpoints = checkpoints ?? Array.Empty<CheckpointDefinition>();
            StartRoomId = startRoomId ?? string.Empty;
            GoalRoomId = goalRoomId ?? string.Empty;
            Levels = levels ?? Array.Empty<LevelDefinition>();
            Zones = zones ?? Array.Empty<ZoneDefinition>();
            Rooms = rooms ?? Array.Empty<RoomDefinition>();
            Connections = connections ?? Array.Empty<ConnectionDefinition>();
            PowerGrids = powerGrids ?? Array.Empty<PowerGridDefinition>();
            Spawns = spawns ?? Array.Empty<SpawnDefinition>();
            Triggers = triggers ?? Array.Empty<TriggerDefinition>();
            LightingProfiles = lightingProfiles ?? Array.Empty<LightingProfileDefinition>();

            foreach (ZoneDefinition zone in Zones)
            {
                AddUnique(_zones, zone.Id, zone);
                _roomsByZone[zone.Id] = new List<RoomDefinition>();
            }

            foreach (RoomDefinition room in Rooms)
            {
                AddUnique(_rooms, room.Id, room);
                _connectionsByRoom[room.Id] = new List<ConnectionDefinition>();
                if (_roomsByZone.TryGetValue(room.ZoneId, out List<RoomDefinition> zoneRooms))
                {
                    zoneRooms.Add(room);
                }
            }

            foreach (ConnectionDefinition connection in Connections)
            {
                AddUnique(_connections, connection.Id, connection);
                if (_connectionsByRoom.TryGetValue(connection.RoomA, out List<ConnectionDefinition> a))
                {
                    a.Add(connection);
                }

                if (!string.Equals(connection.RoomA, connection.RoomB, StringComparison.Ordinal) &&
                    _connectionsByRoom.TryGetValue(connection.RoomB, out List<ConnectionDefinition> b))
                {
                    b.Add(connection);
                }
            }

            foreach (PowerGridDefinition grid in PowerGrids)
            {
                AddUnique(_grids, grid.Id, grid);
            }

            foreach (LightingProfileDefinition profile in LightingProfiles)
            {
                AddUnique(_lighting, profile.Id, profile);
            }
        }

        public string StartRoomId { get; }

        public string GoalRoomId { get; }

        public IReadOnlyList<LevelDefinition> Levels { get; }

        public IReadOnlyList<ZoneDefinition> Zones { get; }

        public IReadOnlyList<RoomDefinition> Rooms { get; }

        public IReadOnlyList<ConnectionDefinition> Connections { get; }

        public IReadOnlyList<PowerGridDefinition> PowerGrids { get; }

        public IReadOnlyList<SpawnDefinition> Spawns { get; }

        public IReadOnlyList<TriggerDefinition> Triggers { get; }

        public IReadOnlyList<LightingProfileDefinition> LightingProfiles { get; }

        public IReadOnlyList<CheckpointDefinition> Checkpoints { get; }

        public IReadOnlyList<PatrolRouteDefinition> Routes { get; }

        public bool TryGetRoute(string routeId, out PatrolRouteDefinition route) => _routes.TryGetValue(routeId ?? string.Empty, out route);

        /// <summary>Hum presence 0..1 of a room before global intensity (0 for Quiet Rooms).</summary>
        public float GetRoomHumPresence(RoomDefinition room)
        {
            if (room == null || room.IsQuietRoom)
            {
                return 0f;
            }

            if (room.HumOverride >= 0f)
            {
                return room.HumOverride;
            }

            return TryGetZone(room.ZoneId, out ZoneDefinition zone) ? zone.HumPresence : 0f;
        }

        /// <summary>Ids that occurred more than once within their collection (reported by the validator).</summary>
        public IReadOnlyList<string> DuplicateIds => _duplicateIds;

        public bool TryGetZone(string zoneId, out ZoneDefinition zone) => _zones.TryGetValue(zoneId ?? string.Empty, out zone);

        public bool TryGetRoom(string roomId, out RoomDefinition room) => _rooms.TryGetValue(roomId ?? string.Empty, out room);

        public bool TryGetConnection(string connectionId, out ConnectionDefinition connection) =>
            _connections.TryGetValue(connectionId ?? string.Empty, out connection);

        public bool TryGetLightingProfile(string profileId, out LightingProfileDefinition profile) =>
            _lighting.TryGetValue(profileId ?? string.Empty, out profile);

        public bool TryGetPowerGrid(string gridId, out PowerGridDefinition grid) => _grids.TryGetValue(gridId ?? string.Empty, out grid);

        /// <summary>Connections touching the room (empty for unknown rooms).</summary>
        public IReadOnlyList<ConnectionDefinition> GetConnections(string roomId) =>
            _connectionsByRoom.TryGetValue(roomId ?? string.Empty, out List<ConnectionDefinition> list)
                ? (IReadOnlyList<ConnectionDefinition>)list
                : Array.Empty<ConnectionDefinition>();

        public IReadOnlyList<RoomDefinition> GetRoomsInZone(string zoneId) =>
            _roomsByZone.TryGetValue(zoneId ?? string.Empty, out List<RoomDefinition> list)
                ? (IReadOnlyList<RoomDefinition>)list
                : Array.Empty<RoomDefinition>();

        /// <summary>
        /// Finds the room containing a world position. When rooms are stacked (stairwells spanning two levels)
        /// the room with the highest floor below the position wins. Returns false outside all rooms.
        /// </summary>
        public bool TryFindRoomAt(float x, float y, float z, out RoomDefinition room)
        {
            room = null;
            for (int i = 0; i < Rooms.Count; i++)
            {
                RoomDefinition candidate = Rooms[i];
                if (!candidate.Contains(x, y, z))
                {
                    continue;
                }

                if (room == null || candidate.Floor > room.Floor)
                {
                    room = candidate;
                }
            }

            return room != null;
        }

        /// <summary>
        /// Returns the wall segment two rooms share (touching edges with positive overlap). False if they do not touch.
        /// </summary>
        public static bool TryGetSharedEdge(RoomDefinition a, RoomDefinition b, out SharedEdge edge)
        {
            const float Epsilon = 0.01f;
            RectXZ ra = a.Rect;
            RectXZ rb = b.Rect;

            // Vertical walls (x = const).
            if (Math.Abs(ra.X1 - rb.X0) < Epsilon || Math.Abs(ra.X0 - rb.X1) < Epsilon)
            {
                float x = Math.Abs(ra.X1 - rb.X0) < Epsilon ? ra.X1 : ra.X0;
                float from = Math.Max(ra.Z0, rb.Z0);
                float to = Math.Min(ra.Z1, rb.Z1);
                if (to - from > Epsilon)
                {
                    edge = new SharedEdge(false, x, from, to);
                    return true;
                }
            }

            // Horizontal walls (z = const).
            if (Math.Abs(ra.Z1 - rb.Z0) < Epsilon || Math.Abs(ra.Z0 - rb.Z1) < Epsilon)
            {
                float z = Math.Abs(ra.Z1 - rb.Z0) < Epsilon ? ra.Z1 : ra.Z0;
                float from = Math.Max(ra.X0, rb.X0);
                float to = Math.Min(ra.X1, rb.X1);
                if (to - from > Epsilon)
                {
                    edge = new SharedEdge(true, z, from, to);
                    return true;
                }
            }

            edge = default;
            return false;
        }

        /// <summary>Sill height (world Y) of a horizontal opening between two rooms: the higher of both floors.</summary>
        public static float GetSill(RoomDefinition a, RoomDefinition b) => Math.Max(a.Floor, b.Floor);

        private void AddUnique<T>(Dictionary<string, T> map, string id, T value)
        {
            string key = id ?? string.Empty;
            if (map.ContainsKey(key))
            {
                _duplicateIds.Add(key);
                return;
            }

            map.Add(key, value);
        }
    }
}
