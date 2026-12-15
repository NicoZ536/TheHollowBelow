using System;
using System.Collections.Generic;

namespace HollowBelow.World.Domain
{
    public enum BlockoutPart
    {
        Floor = 0,
        Ceiling = 1,
        Wall = 2,

        /// <summary>Wall piece above an opening.</summary>
        Lintel = 3,

        /// <summary>Wall piece below an opening whose sill is above this room's floor (upper stairwell doors).</summary>
        Parapet = 4,

        Landing = 5
    }

    /// <summary>Axis-aligned box in world space (centre + full size).</summary>
    public readonly struct BlockoutBox
    {
        public BlockoutBox(BlockoutPart part, WorldPoint center, float sizeX, float sizeY, float sizeZ)
        {
            Part = part;
            Center = center;
            SizeX = sizeX;
            SizeY = sizeY;
            SizeZ = sizeZ;
        }

        public BlockoutPart Part { get; }

        public WorldPoint Center { get; }

        public float SizeX { get; }

        public float SizeY { get; }

        public float SizeZ { get; }

        public bool Intersects(float x0, float y0, float z0, float x1, float y1, float z1)
        {
            const float e = 0.001f;
            return Center.X - SizeX * 0.5f < x1 - e && Center.X + SizeX * 0.5f > x0 + e &&
                   Center.Y - SizeY * 0.5f < y1 - e && Center.Y + SizeY * 0.5f > y0 + e &&
                   Center.Z - SizeZ * 0.5f < z1 - e && Center.Z + SizeZ * 0.5f > z0 + e;
        }
    }

    /// <summary>
    /// Greybox shell of a room (floor, ceiling, walls with door openings, stair landings), computed from the layout.
    /// Engine-independent so the geometry rules are unit-tested; the editor generator only instantiates the boxes.
    /// Walls are built inside each room's rectangle, so two neighbours form a 2 × <see cref="WallThickness"/> partition.
    /// </summary>
    public static class BlockoutGeometry
    {
        public const float WallThickness = 0.2f;
        public const float SlabThickness = 0.2f;

        /// <summary>Exterior areas get a fence of this height instead of walls, and no ceiling.</summary>
        public const float FenceHeight = 2.5f;

        private enum Side
        {
            South = 0,
            North = 1,
            West = 2,
            East = 3
        }

        private readonly struct Opening
        {
            public Opening(float from, float to, float sill, float top)
            {
                From = from;
                To = to;
                Sill = sill;
                Top = top;
            }

            public float From { get; }

            public float To { get; }

            /// <summary>Local height above the room floor.</summary>
            public float Sill { get; }

            public float Top { get; }
        }

        public static List<BlockoutBox> BuildRoomShell(FacilityLayout layout, RoomDefinition room)
        {
            if (layout == null)
            {
                throw new ArgumentNullException(nameof(layout));
            }

            if (room == null)
            {
                throw new ArgumentNullException(nameof(room));
            }

            var boxes = new List<BlockoutBox>();
            RectXZ r = room.Rect;
            bool exterior = room.Type == "exterior";
            float wallHeight = exterior ? FenceHeight : room.Height;

            boxes.Add(new BlockoutBox(BlockoutPart.Floor, new WorldPoint(r.CenterX, room.Floor - SlabThickness * 0.5f, r.CenterZ), r.Width, SlabThickness, r.Depth));
            if (!exterior)
            {
                boxes.Add(new BlockoutBox(BlockoutPart.Ceiling, new WorldPoint(r.CenterX, room.Ceiling + SlabThickness * 0.5f, r.CenterZ), r.Width, SlabThickness, r.Depth));
            }

            var openings = new List<Opening>[4];
            for (int i = 0; i < 4; i++)
            {
                openings[i] = new List<Opening>();
            }

            CollectConnectionOpenings(layout, room, openings);
            if (exterior)
            {
                CollectOpenTerrain(layout, room, openings);
            }

            for (int i = 0; i < 4; i++)
            {
                BuildSide(room, (Side)i, wallHeight, openings[i], boxes);
            }

            if (room.Type == "stairwell" && StairwellPlanner.TryPlan(layout, room, out StairwellPlan plan, out _))
            {
                AddLanding(plan.TopLanding, boxes);
                AddLanding(plan.MiddleLanding, boxes);
            }

            return boxes;
        }

        private static void AddLanding(LandingSlab slab, List<BlockoutBox> boxes)
        {
            RectXZ r = slab.Rect;
            boxes.Add(new BlockoutBox(BlockoutPart.Landing, new WorldPoint(r.CenterX, slab.Y - StairwellPlanner.SlabThickness * 0.5f, r.CenterZ), r.Width, StairwellPlanner.SlabThickness, r.Depth));
        }

        private static void CollectConnectionOpenings(FacilityLayout layout, RoomDefinition room, List<Opening>[] openings)
        {
            foreach (ConnectionDefinition connection in layout.GetConnections(room.Id))
            {
                if (!connection.IsWallOpening || !layout.TryGetRoom(connection.Other(room.Id), out RoomDefinition other))
                {
                    continue;
                }

                if (!FacilityLayout.TryGetSharedEdge(room, other, out SharedEdge edge) || !TryGetSide(room, edge, out Side side))
                {
                    continue;
                }

                WorldPoint anchor = ZoneGraph.GetConnectionAnchor(room, other, connection);
                float center = edge.AlongX ? anchor.X : anchor.Z;
                float half = ConnectionTypes.OpeningWidth(connection.Type) * 0.5f;
                float sill = FacilityLayout.GetSill(room, other) - room.Floor;
                float top = sill + ConnectionTypes.OpeningHeight(connection.Type);
                openings[(int)side].Add(new Opening(Math.Max(edge.From, center - half), Math.Min(edge.To, center + half), sill, top));
            }
        }

        /// <summary>Exterior ↔ exterior borders stay open (continuous terrain).</summary>
        private static void CollectOpenTerrain(FacilityLayout layout, RoomDefinition room, List<Opening>[] openings)
        {
            foreach (RoomDefinition other in layout.Rooms)
            {
                if (ReferenceEquals(other, room) || other.Type != "exterior" || Math.Abs(other.Floor - room.Floor) > 0.5f)
                {
                    continue;
                }

                if (FacilityLayout.TryGetSharedEdge(room, other, out SharedEdge edge) && TryGetSide(room, edge, out Side side))
                {
                    openings[(int)side].Add(new Opening(edge.From, edge.To, 0f, float.PositiveInfinity));
                }
            }
        }

        private static bool TryGetSide(RoomDefinition room, SharedEdge edge, out Side side)
        {
            const float e = 0.01f;
            RectXZ r = room.Rect;
            if (edge.AlongX)
            {
                side = Math.Abs(edge.FixedCoordinate - r.Z0) < e ? Side.South : Side.North;
                return Math.Abs(edge.FixedCoordinate - r.Z0) < e || Math.Abs(edge.FixedCoordinate - r.Z1) < e;
            }

            side = Math.Abs(edge.FixedCoordinate - r.X0) < e ? Side.West : Side.East;
            return Math.Abs(edge.FixedCoordinate - r.X0) < e || Math.Abs(edge.FixedCoordinate - r.X1) < e;
        }

        private static void BuildSide(RoomDefinition room, Side side, float wallHeight, List<Opening> openings, List<BlockoutBox> boxes)
        {
            RectXZ r = room.Rect;
            bool alongX = side == Side.South || side == Side.North;
            float start = alongX ? r.X0 : r.Z0;
            float end = alongX ? r.X1 : r.Z1;
            float fixedCoord;
            switch (side)
            {
                case Side.South: fixedCoord = r.Z0 + WallThickness * 0.5f; break;
                case Side.North: fixedCoord = r.Z1 - WallThickness * 0.5f; break;
                case Side.West: fixedCoord = r.X0 + WallThickness * 0.5f; break;
                default: fixedCoord = r.X1 - WallThickness * 0.5f; break;
            }

            openings.Sort((a, b) => a.From.CompareTo(b.From));
            float cursor = start;
            foreach (Opening o in openings)
            {
                float from = Math.Max(o.From, cursor);
                if (o.To <= from)
                {
                    continue;
                }

                AddSegment(room, alongX, fixedCoord, cursor, from, 0f, wallHeight, BlockoutPart.Wall, boxes);
                AddSegment(room, alongX, fixedCoord, from, o.To, 0f, Math.Min(o.Sill, wallHeight), BlockoutPart.Parapet, boxes);
                AddSegment(room, alongX, fixedCoord, from, o.To, o.Top, wallHeight, BlockoutPart.Lintel, boxes);
                cursor = o.To;
            }

            AddSegment(room, alongX, fixedCoord, cursor, end, 0f, wallHeight, BlockoutPart.Wall, boxes);
        }

        private static void AddSegment(
            RoomDefinition room, bool alongX, float fixedCoord, float from, float to, float y0, float y1, BlockoutPart part, List<BlockoutBox> boxes)
        {
            const float MinSize = 0.05f;
            if (to - from < MinSize || y1 - y0 < MinSize)
            {
                return;
            }

            float centerAlong = (from + to) * 0.5f;
            float centerY = room.Floor + (y0 + y1) * 0.5f;
            boxes.Add(alongX
                ? new BlockoutBox(part, new WorldPoint(centerAlong, centerY, fixedCoord), to - from, y1 - y0, WallThickness)
                : new BlockoutBox(part, new WorldPoint(fixedCoord, centerY, centerAlong), WallThickness, y1 - y0, to - from));
        }
    }
}
