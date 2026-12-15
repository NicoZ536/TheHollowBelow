using System;
using System.Collections.Generic;

namespace HollowBelow.World.Domain
{
    /// <summary>A sloped walkway segment: from (x0, y0, z0) to (x1, y1, z1), <see cref="Width"/> wide, axis-aligned.</summary>
    public readonly struct RampSegment
    {
        public RampSegment(WorldPoint from, WorldPoint to, float width)
        {
            From = from;
            To = to;
            Width = width;
        }

        public WorldPoint From { get; }

        public WorldPoint To { get; }

        public float Width { get; }

        public float Length => (float)Math.Sqrt((To.X - From.X) * (To.X - From.X) + (To.Z - From.Z) * (To.Z - From.Z));

        public float Rise => To.Y - From.Y;

        public float SlopeDegrees => Length <= 0f ? 90f : (float)(Math.Atan2(Rise, Length) * 180.0 / Math.PI);
    }

    /// <summary>Flat slab at height <see cref="Y"/> (top surface).</summary>
    public readonly struct LandingSlab
    {
        public LandingSlab(RectXZ rect, float y)
        {
            Rect = rect;
            Y = y;
        }

        public RectXZ Rect { get; }

        public float Y { get; }
    }

    public sealed class StairwellPlan
    {
        internal StairwellPlan(string roomId, LandingSlab top, LandingSlab middle, RampSegment lower, RampSegment upper)
        {
            RoomId = roomId;
            TopLanding = top;
            MiddleLanding = middle;
            LowerFlight = lower;
            UpperFlight = upper;
        }

        public string RoomId { get; }

        public LandingSlab TopLanding { get; }

        public LandingSlab MiddleLanding { get; }

        public RampSegment LowerFlight { get; }

        public RampSegment UpperFlight { get; }
    }

    /// <summary>
    /// Plans a walkable switchback stair (two flights, middle landing) inside a "stairwell" room spanning two levels.
    /// The top landing covers the highest door; the lower flight runs in the lane away from ground-floor doors so they keep
    /// head clearance. Used by the validator (feasibility) and the blockout generator (geometry). Final art uses real steps
    /// along the same lines (docs/systems/world.md §7.5).
    /// </summary>
    public static class StairwellPlanner
    {
        public const float MaxSlopeDegrees = 35f;
        public const float MinLandingDepth = 1.6f;
        public const float HeadClearance = ConnectionTypes.WalkHeight;
        public const float SlabThickness = 0.25f;

        public static bool TryPlan(FacilityLayout layout, RoomDefinition room, out StairwellPlan plan, out string problem)
        {
            plan = null;
            problem = string.Empty;

            // Collect horizontal openings with their sill and position.
            var openings = new List<(WorldPoint anchor, float width, float sill)>();
            foreach (ConnectionDefinition connection in layout.GetConnections(room.Id))
            {
                if (!connection.IsWallOpening || !layout.TryGetRoom(connection.Other(room.Id), out RoomDefinition other))
                {
                    continue;
                }

                if (!FacilityLayout.TryGetSharedEdge(room, other, out _))
                {
                    continue;
                }

                WorldPoint anchor = ZoneGraph.GetConnectionAnchor(room, other, connection);
                openings.Add((anchor, ConnectionTypes.OpeningWidth(connection.Type), FacilityLayout.GetSill(room, other)));
            }

            if (openings.Count == 0)
            {
                problem = "stairwell has no doors";
                return false;
            }

            float topY = room.Floor;
            foreach (var o in openings)
            {
                topY = Math.Max(topY, o.sill);
            }

            float rise = topY - room.Floor;
            if (rise < 0.5f)
            {
                problem = "stairwell does not connect different heights";
                return false;
            }

            RectXZ r = room.Rect;
            bool alongX = r.Width >= r.Depth;
            float length = alongX ? r.Width : r.Depth;
            float width = alongX ? r.Depth : r.Width;
            if (width < 2.4f)
            {
                problem = "stairwell narrower than two 1.2 m lanes";
                return false;
            }

            // Highest door defines the top landing end and depth.
            var top = openings.Find(o => Math.Abs(o.sill - topY) < 0.01f);
            float topAlong = alongX ? top.anchor.X : top.anchor.Z;
            float min = alongX ? r.X0 : r.Z0;
            float max = alongX ? r.X1 : r.Z1;
            bool topAtMin = topAlong - min <= max - topAlong;
            float landingDepth = Math.Max(MinLandingDepth, (topAtMin ? topAlong - min : max - topAlong) + top.width * 0.5f + 0.3f);

            float run = length - landingDepth - MinLandingDepth;
            if (run <= 0f)
            {
                problem = "no room for flights (length " + length + " m)";
                return false;
            }

            float slope = (float)(Math.Atan2(rise * 0.5f, run) * 180.0 / Math.PI);
            if (slope > MaxSlopeDegrees)
            {
                float needed = (float)(rise * 0.5f / Math.Tan(MaxSlopeDegrees * Math.PI / 180.0)) + landingDepth + MinLandingDepth;
                problem = "flights too steep (" + slope.ToString("0.0") + "°); stairwell needs a length of at least " + needed.ToString("0.0") + " m";
                return false;
            }

            // Lanes across the short axis. The lower flight goes into the lane farther from ground-floor doors.
            float across0 = alongX ? r.Z0 : r.X0;
            float across1 = alongX ? r.Z1 : r.X1;
            float laneSplit = (across0 + across1) * 0.5f;
            float groundAcross = 0f;
            int groundCount = 0;
            foreach (var o in openings)
            {
                if (o.sill < topY - 0.01f)
                {
                    groundAcross += alongX ? o.anchor.Z : o.anchor.X;
                    groundCount++;
                }
            }

            bool lowerInLane0 = groundCount == 0 || groundAcross / groundCount >= laneSplit;
            float lowerLaneCenter = lowerInLane0 ? (across0 + laneSplit) * 0.5f : (laneSplit + across1) * 0.5f;
            float upperLaneCenter = lowerInLane0 ? (laneSplit + across1) * 0.5f : (across0 + laneSplit) * 0.5f;
            float laneWidth = (across1 - across0) * 0.5f;

            float topEdge = topAtMin ? min + landingDepth : max - landingDepth;
            float midEdge = topAtMin ? max - MinLandingDepth : min + MinLandingDepth;
            float midY = room.Floor + rise * 0.5f;

            WorldPoint P(float along, float y, float across) => alongX ? new WorldPoint(along, y, across) : new WorldPoint(across, y, along);
            RectXZ Rect(float a0, float a1) => alongX
                ? new RectXZ(Math.Min(a0, a1), across0, Math.Max(a0, a1), across1)
                : new RectXZ(across0, Math.Min(a0, a1), across1, Math.Max(a0, a1));

            var topLanding = new LandingSlab(Rect(topAtMin ? min : max, topEdge), topY);
            var midLanding = new LandingSlab(Rect(midEdge, topAtMin ? max : min), midY);
            var lower = new RampSegment(P(topEdge, room.Floor, lowerLaneCenter), P(midEdge, midY, lowerLaneCenter), laneWidth);
            var upper = new RampSegment(P(midEdge, midY, upperLaneCenter), P(topEdge, topY, upperLaneCenter), laneWidth);

            // Head clearance above every ground-level door.
            foreach (var o in openings)
            {
                if (o.sill >= topY - 0.01f)
                {
                    continue;
                }

                float doorAlong = alongX ? o.anchor.X : o.anchor.Z;
                float doorAcross = alongX ? o.anchor.Z : o.anchor.X;
                bool doorOnLongWall = Math.Abs(doorAcross - across0) < 0.05f || Math.Abs(doorAcross - across1) < 0.05f;

                // Sample the door's width plus one step into the room.
                for (int i = -1; i <= 1; i++)
                {
                    float along = doorOnLongWall ? doorAlong + i * o.width * 0.5f : doorAlong;
                    float across = doorOnLongWall ? doorAcross : doorAcross + i * o.width * 0.5f;
                    float surface = HeightAbove(along, across, topLanding, midLanding, lower, upper, alongX, laneSplit, lowerInLane0, across0, across1);
                    if (surface - o.sill <= 0.3f)
                    {
                        continue; // Walk straight onto the stair.
                    }

                    float clearance = surface - SlabThickness - o.sill;
                    if (clearance < HeadClearance)
                    {
                        problem = "door near " + along.ToString("0.0") + " has only " + clearance.ToString("0.00") + " m head clearance under the stair";
                        return false;
                    }
                }
            }

            plan = new StairwellPlan(room.Id, topLanding, midLanding, lower, upper);
            return true;
        }

        /// <summary>Lowest walk surface above the point (stair elements), or +infinity.</summary>
        private static float HeightAbove(
            float along, float across, LandingSlab top, LandingSlab mid, RampSegment lower, RampSegment upper,
            bool alongX, float laneSplit, bool lowerInLane0, float across0, float across1)
        {
            float best = float.PositiveInfinity;
            float x = alongX ? along : across;
            float z = alongX ? across : along;
            if (top.Rect.Contains(x, z))
            {
                best = Math.Min(best, top.Y);
            }

            if (mid.Rect.Contains(x, z))
            {
                best = Math.Min(best, mid.Y);
            }

            bool inLane0 = across <= laneSplit;
            RampSegment ramp = inLane0 == lowerInLane0 ? lower : upper;
            float a0 = alongX ? ramp.From.X : ramp.From.Z;
            float a1 = alongX ? ramp.To.X : ramp.To.Z;
            float t = (along - a0) / (a1 - a0);
            if (t >= 0f && t <= 1f && across >= across0 && across <= across1)
            {
                best = Math.Min(best, ramp.From.Y + (ramp.To.Y - ramp.From.Y) * t);
            }

            return best;
        }
    }
}
