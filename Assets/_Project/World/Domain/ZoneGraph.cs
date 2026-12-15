using System;
using System.Collections.Generic;

namespace HollowBelow.World.Domain
{
    /// <summary>A position in world space (meters). Engine-independent so the layout assembly stays Unity-free.</summary>
    public readonly struct WorldPoint
    {
        public WorldPoint(float x, float y, float z)
        {
            X = x;
            Y = y;
            Z = z;
        }

        public float X { get; }

        public float Y { get; }

        public float Z { get; }

        public float DistanceSquared(in WorldPoint other)
        {
            float dx = X - other.X;
            float dy = Y - other.Y;
            float dz = Z - other.Z;
            return dx * dx + dy * dy + dz * dz;
        }
    }

    /// <summary>A connection between two different zones (streaming boundary).</summary>
    public readonly struct ZoneLink
    {
        public ZoneLink(string fromZone, string toZone, ConnectionDefinition connection, WorldPoint anchor)
        {
            FromZone = fromZone;
            ToZone = toZone;
            Connection = connection;
            Anchor = anchor;
        }

        public string FromZone { get; }

        public string ToZone { get; }

        public ConnectionDefinition Connection { get; }

        /// <summary>Where the boundary is (door centre at sill height, or centre of a shaft's footprint at the upper floor).</summary>
        public WorldPoint Anchor { get; }
    }

    /// <summary>Zone adjacency derived from connections that cross zone borders.</summary>
    public sealed class ZoneGraph
    {
        private readonly Dictionary<string, List<ZoneLink>> _links = new Dictionary<string, List<ZoneLink>>(StringComparer.Ordinal);
        private readonly Dictionary<string, List<string>> _neighbours = new Dictionary<string, List<string>>(StringComparer.Ordinal);

        public ZoneGraph(FacilityLayout layout)
        {
            Layout = layout ?? throw new ArgumentNullException(nameof(layout));
            foreach (ZoneDefinition zone in layout.Zones)
            {
                _links[zone.Id] = new List<ZoneLink>();
                _neighbours[zone.Id] = new List<string>();
            }

            foreach (ConnectionDefinition connection in layout.Connections)
            {
                if (!layout.TryGetRoom(connection.RoomA, out RoomDefinition a) || !layout.TryGetRoom(connection.RoomB, out RoomDefinition b))
                {
                    continue;
                }

                if (string.Equals(a.ZoneId, b.ZoneId, StringComparison.Ordinal))
                {
                    continue;
                }

                AddLink(a.ZoneId, b.ZoneId, connection, GetDirectionalAnchor(a, b, connection));
                AddLink(b.ZoneId, a.ZoneId, connection, GetDirectionalAnchor(b, a, connection));
            }
        }

        public FacilityLayout Layout { get; }

        public IReadOnlyList<string> GetNeighbours(string zoneId) =>
            _neighbours.TryGetValue(zoneId ?? string.Empty, out List<string> list) ? (IReadOnlyList<string>)list : Array.Empty<string>();

        public IReadOnlyList<ZoneLink> GetLinks(string zoneId) =>
            _links.TryGetValue(zoneId ?? string.Empty, out List<ZoneLink> list) ? (IReadOnlyList<ZoneLink>)list : Array.Empty<ZoneLink>();

        /// <summary>
        /// Centre of a connection: middle of the shared wall at sill height for doors, middle of the overlapping footprint
        /// at the upper floor for shafts/elevators.
        /// </summary>
        public static WorldPoint GetConnectionAnchor(RoomDefinition a, RoomDefinition b, ConnectionDefinition connection)
        {
            if (connection.IsWallOpening && FacilityLayout.TryGetSharedEdge(a, b, out SharedEdge edge))
            {
                float sill = FacilityLayout.GetSill(a, b);
                return edge.AlongX
                    ? new WorldPoint(edge.Center, sill, edge.FixedCoordinate)
                    : new WorldPoint(edge.FixedCoordinate, sill, edge.Center);
            }

            float x0 = Math.Max(a.Rect.X0, b.Rect.X0);
            float x1 = Math.Min(a.Rect.X1, b.Rect.X1);
            float z0 = Math.Max(a.Rect.Z0, b.Rect.Z0);
            float z1 = Math.Min(a.Rect.Z1, b.Rect.Z1);
            if (x1 <= x0 || z1 <= z0)
            {
                // Invalid geometry (reported by the validator); fall back to the midpoint of both room centres.
                return new WorldPoint((a.Rect.CenterX + b.Rect.CenterX) * 0.5f, Math.Max(a.Floor, b.Floor), (a.Rect.CenterZ + b.Rect.CenterZ) * 0.5f);
            }

            return new WorldPoint((x0 + x1) * 0.5f, Math.Max(a.Floor, b.Floor), (z0 + z1) * 0.5f);
        }

        /// <summary>
        /// Where the player has to go in <paramref name="from"/> to use the connection: the door for wall openings,
        /// the shaft footprint on the departure floor for lifts/ladders, the departure room centre for scene transitions.
        /// </summary>
        public static WorldPoint GetDirectionalAnchor(RoomDefinition from, RoomDefinition to, ConnectionDefinition connection)
        {
            if (connection.IsNonSpatial)
            {
                return new WorldPoint(from.Rect.CenterX, from.Floor, from.Rect.CenterZ);
            }

            WorldPoint anchor = GetConnectionAnchor(from, to, connection);
            return connection.IsVertical ? new WorldPoint(anchor.X, from.Floor, anchor.Z) : anchor;
        }

        private void AddLink(string from, string to, ConnectionDefinition connection, WorldPoint anchor)
        {
            if (!_links.TryGetValue(from, out List<ZoneLink> links))
            {
                return;
            }

            links.Add(new ZoneLink(from, to, connection, anchor));
            List<string> neighbours = _neighbours[from];
            if (!neighbours.Contains(to))
            {
                neighbours.Add(to);
            }
        }
    }
}
