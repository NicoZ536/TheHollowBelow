using System;
using System.Collections.Generic;
using HollowBelow.Core.Ids;

namespace HollowBelow.World.Domain
{
    public enum LayoutIssueSeverity
    {
        Warning = 0,
        Error = 1
    }

    public readonly struct LayoutIssue
    {
        public LayoutIssue(LayoutIssueSeverity severity, string code, string subjectId, string message)
        {
            Severity = severity;
            Code = code;
            SubjectId = subjectId ?? string.Empty;
            Message = message;
        }

        public LayoutIssueSeverity Severity { get; }

        /// <summary>Stable machine-readable code, e.g. "geometry.overlap".</summary>
        public string Code { get; }

        public string SubjectId { get; }

        public string Message { get; }

        public override string ToString() => Severity + " [" + Code + "] " + SubjectId + ": " + Message;
    }

    /// <summary>
    /// Semantic validation of a <see cref="FacilityLayout"/>: id conventions, references, 3D overlaps, door geometry,
    /// reachability, progression soft-locks and level-design rules (safe rooms, alternative routes).
    /// Runs in edit-mode tests (CI) and from the editor menu "Hollow Below/World/Validate Facility Layout".
    /// </summary>
    public static class LayoutValidator
    {
        /// <summary>Minimum footprint overlap for ladders, hatches and elevators (m²).</summary>
        public const float MinVerticalFootprint = 1.0f;

        private static readonly string[] ConnectionCategories = { "door", "gate", "path", "lift", "hatch", "breach", "transition" };

        public static List<LayoutIssue> Validate(FacilityLayout layout)
        {
            if (layout == null)
            {
                throw new ArgumentNullException(nameof(layout));
            }

            var issues = new List<LayoutIssue>();
            ValidateIds(layout, issues);
            ValidateReferences(layout, issues);
            ValidateGeometry(layout, issues);
            ValidateConnections(layout, issues);
            ValidateProgression(layout, issues);
            ValidateDesignRules(layout, issues);
            ValidateEnemies(layout, issues);
            WorldLightingRules.Validate(layout, issues);
            return issues;
        }

        public static int CountErrors(IReadOnlyList<LayoutIssue> issues)
        {
            int count = 0;
            for (int i = 0; i < issues.Count; i++)
            {
                if (issues[i].Severity == LayoutIssueSeverity.Error)
                {
                    count++;
                }
            }

            return count;
        }

        private static void ValidateIds(FacilityLayout layout, List<LayoutIssue> issues)
        {
            foreach (string duplicate in layout.DuplicateIds)
            {
                Error(issues, "id.duplicate", duplicate, "id is used more than once");
            }

            var all = new HashSet<string>(StringComparer.Ordinal);
            void Check(string id, params string[] categories)
            {
                if (!StableIds.IsValid(id))
                {
                    Error(issues, "id.format", id, "not a valid stable id (lowercase segments [a-z0-9_] separated by '.')");
                    return;
                }

                if (Array.IndexOf(categories, StableIds.GetCategory(id)) < 0)
                {
                    Error(issues, "id.category", id, "expected category " + string.Join("/", categories));
                }

                if (!all.Add(id))
                {
                    Error(issues, "id.collision", id, "id collides with another layout element");
                }
            }

            foreach (ZoneDefinition zone in layout.Zones)
            {
                Check(zone.Id, "zone");
                if (zone.MemoryBudgetMb <= 0)
                {
                    Error(issues, "zone.budget", zone.Id, "memoryBudgetMB must be > 0");
                }

                if (zone.AmbienceCueId.Length > 0 && StableIds.GetCategory(zone.AmbienceCueId) != "amb")
                {
                    Error(issues, "zone.ambience", zone.Id, "ambience cue must use category 'amb'");
                }
            }

            foreach (RoomDefinition room in layout.Rooms)
            {
                Check(room.Id, "room");
                if (room.LightingId.Length > 0 && StableIds.GetCategory(room.LightingId) != "lighting")
                {
                    Error(issues, "room.lighting", room.Id, "lighting profile must use category 'lighting'");
                }
            }

            foreach (ConnectionDefinition connection in layout.Connections)
            {
                Check(connection.Id, ConnectionCategories);
            }

            foreach (PowerGridDefinition grid in layout.PowerGrids)
            {
                Check(grid.Id, "grid");
            }

            foreach (SpawnDefinition spawn in layout.Spawns)
            {
                Check(spawn.Id, "spawn");
            }

            foreach (LightingProfileDefinition profile in layout.LightingProfiles)
            {
                Check(profile.Id, "lighting");
            }

            foreach (PatrolRouteDefinition route in layout.Routes)
            {
                Check(route.Id, "route");
            }

            foreach (CheckpointDefinition checkpoint in layout.Checkpoints)
            {
                Check(checkpoint.Id, "checkpoint");
                if (!layout.TryGetRoom(checkpoint.RoomId, out _))
                {
                    Error(issues, "ref.room", checkpoint.Id, "unknown room " + checkpoint.RoomId);
                }
            }

            var audioZones = new HashSet<string>(StringComparer.Ordinal);
            foreach (RoomDefinition room in layout.Rooms)
            {
                if (!StableIds.IsValid(room.AudioZoneId) || StableIds.GetCategory(room.AudioZoneId) != "audiozone")
                {
                    Error(issues, "id.category", room.Id, "audio zone '" + room.AudioZoneId + "' must be a valid 'audiozone.*' id");
                }

                foreach (string surface in new[] { room.FloorSurface, room.WallSurface })
                {
                    if (!StableIds.IsValid(surface) || StableIds.GetCategory(surface) != "surface")
                    {
                        Error(issues, "id.category", room.Id, "surface '" + surface + "' must be a valid 'surface.*' id");
                    }
                }

                if (room.AmbienceCueId.Length > 0 && (!StableIds.IsValid(room.AmbienceCueId) || StableIds.GetCategory(room.AmbienceCueId) != "amb"))
                {
                    Error(issues, "room.ambience", room.Id, "ambience cue must be a valid 'amb.*' id");
                }

                if (room.HumOverride > 1f)
                {
                    Error(issues, "room.hum", room.Id, "hum override must be within 0..1");
                }

                if (room.IsQuietRoom && room.HumOverride > 0f)
                {
                    Error(issues, "room.hum", room.Id, "a Quiet Room is shielded: hum must be 0");
                }

                audioZones.Add(room.AudioZoneId);
            }

            foreach (ZoneDefinition zone in layout.Zones)
            {
                if (zone.HumPresence < 0f || zone.HumPresence > 1f)
                {
                    Error(issues, "zone.hum", zone.Id, "hum presence must be within 0..1");
                }
            }

            foreach (TriggerDefinition trigger in layout.Triggers)
            {
                Check(trigger.Id, "trigger");
            }
        }

        private static void ValidateReferences(FacilityLayout layout, List<LayoutIssue> issues)
        {
            if (!layout.TryGetRoom(layout.StartRoomId, out _))
            {
                Error(issues, "ref.start", layout.StartRoomId, "startRoom does not exist");
            }

            if (!layout.TryGetRoom(layout.GoalRoomId, out _))
            {
                Error(issues, "ref.goal", layout.GoalRoomId, "goalRoom does not exist");
            }

            foreach (ZoneDefinition zone in layout.Zones)
            {
                if (zone.GridId.Length > 0 && !layout.TryGetPowerGrid(zone.GridId, out _))
                {
                    Error(issues, "ref.grid", zone.Id, "unknown power grid " + zone.GridId);
                }

                if (layout.GetRoomsInZone(zone.Id).Count == 0)
                {
                    Error(issues, "zone.empty", zone.Id, "zone has no rooms");
                }
            }

            foreach (RoomDefinition room in layout.Rooms)
            {
                if (!layout.TryGetZone(room.ZoneId, out _))
                {
                    Error(issues, "ref.zone", room.Id, "unknown zone " + room.ZoneId);
                }

                CheckRequirement(layout, room.Grants.Requires, room.Id, issues);
                foreach (string grid in room.Grants.Power)
                {
                    if (!layout.TryGetPowerGrid(grid, out _))
                    {
                        Error(issues, "ref.grid", room.Id, "grants unknown power grid " + grid);
                    }
                }

                CheckCategories(room.Grants.Items, "item", room.Id, issues);
                CheckCategories(room.Grants.Flags, "flag", room.Id, issues);
            }

            foreach (ConnectionDefinition connection in layout.Connections)
            {
                if (!layout.TryGetRoom(connection.RoomA, out _))
                {
                    Error(issues, "ref.room", connection.Id, "unknown room " + connection.RoomA);
                }

                if (!layout.TryGetRoom(connection.RoomB, out _))
                {
                    Error(issues, "ref.room", connection.Id, "unknown room " + connection.RoomB);
                }

                if (string.Equals(connection.RoomA, connection.RoomB, StringComparison.Ordinal))
                {
                    Error(issues, "connection.self", connection.Id, "connects a room to itself");
                }

                CheckRequirement(layout, connection.Requirement, connection.Id, issues);
                CheckRequirement(layout, connection.ReverseRequirement, connection.Id, issues);
            }

            foreach (SpawnDefinition spawn in layout.Spawns)
            {
                if (!layout.TryGetRoom(spawn.RoomId, out RoomDefinition spawnRoom))
                {
                    Error(issues, "ref.room", spawn.Id, "unknown room " + spawn.RoomId);
                }
                else if (spawn.HasPosition && !spawnRoom.Contains(spawn.X, spawn.Y + 0.1f, spawn.Z))
                {
                    Error(issues, "spawn.position", spawn.Id, "position lies outside its room " + spawnRoom.Id);
                }

                if (spawn.Kind == SpawnKind.Benchmark && !spawn.Id.StartsWith("spawn.bench_bm", StringComparison.Ordinal))
                {
                    Error(issues, "spawn.benchmark_id", spawn.Id, "benchmark points use spawn.bench_bm<NN>_p<MM>");
                }
            }

            foreach (TriggerDefinition trigger in layout.Triggers)
            {
                if (!layout.TryGetRoom(trigger.RoomId, out _))
                {
                    Error(issues, "ref.room", trigger.Id, "unknown room " + trigger.RoomId);
                }
            }

            // Every key/flag used in a lock must be obtainable somewhere.
            var grantedItems = new HashSet<string>(StringComparer.Ordinal);
            var grantedFlags = new HashSet<string>(StringComparer.Ordinal);
            foreach (RoomDefinition room in layout.Rooms)
            {
                grantedItems.UnionWith(room.Grants.Items);
                grantedFlags.UnionWith(room.Grants.Flags);
            }

            foreach (ConnectionDefinition connection in layout.Connections)
            {
                foreach (Requirement requirement in new[] { connection.Requirement, connection.ReverseRequirement })
                {
                    foreach (string item in requirement.Items)
                    {
                        if (!grantedItems.Contains(item))
                        {
                            Error(issues, "lock.unobtainable", connection.Id, "requires " + item + " which no room grants");
                        }
                    }

                    foreach (string flag in requirement.Flags)
                    {
                        if (!grantedFlags.Contains(flag))
                        {
                            Error(issues, "lock.unobtainable", connection.Id, "requires " + flag + " which no room grants");
                        }
                    }
                }
            }

            int playerSpawns = 0;
            foreach (SpawnDefinition spawn in layout.Spawns)
            {
                if (spawn.Kind == SpawnKind.Player)
                {
                    playerSpawns++;
                    if (!string.Equals(spawn.RoomId, layout.StartRoomId, StringComparison.Ordinal))
                    {
                        Error(issues, "spawn.player_room", spawn.Id, "player spawn must be in the start room");
                    }
                }
            }

            if (playerSpawns != 1)
            {
                Error(issues, "spawn.player_count", string.Empty, "expected exactly one player spawn, found " + playerSpawns);
            }
        }

        private static void ValidateGeometry(FacilityLayout layout, List<LayoutIssue> issues)
        {
            IReadOnlyList<RoomDefinition> rooms = layout.Rooms;
            foreach (RoomDefinition room in rooms)
            {
                if (layout.LightingProfiles.Count > 0 && room.LightingId.Length > 0 && !layout.TryGetLightingProfile(room.LightingId, out _))
                {
                    Error(issues, "ref.lighting", room.Id, "unknown lighting profile " + room.LightingId);
                }

                if (!room.Rect.IsValid)
                {
                    Error(issues, "geometry.rect", room.Id, "rect must satisfy x1 > x0 and z1 > z0, got " + room.Rect);
                }

                if (room.Height <= 0f)
                {
                    Error(issues, "geometry.height", room.Id, "height must be > 0");
                }
                else if (room.Height < ConnectionTypes.WalkHeight)
                {
                    Error(issues, "geometry.height", room.Id, "height below walkable clearance " + ConnectionTypes.WalkHeight + " m");
                }
            }

            for (int i = 0; i < rooms.Count; i++)
            {
                for (int j = i + 1; j < rooms.Count; j++)
                {
                    RoomDefinition a = rooms[i];
                    RoomDefinition b = rooms[j];
                    if (a.Rect.OverlapArea(b.Rect) <= 0.0001f)
                    {
                        continue;
                    }

                    float verticalOverlap = Math.Min(a.Ceiling, b.Ceiling) - Math.Max(a.Floor, b.Floor);
                    if (verticalOverlap > 0f)
                    {
                        Error(issues, "geometry.overlap", a.Id, "intersects " + b.Id + " (footprint and height overlap)");
                    }
                }
            }
        }

        private static void ValidateConnections(FacilityLayout layout, List<LayoutIssue> issues)
        {
            var pairs = new HashSet<string>(StringComparer.Ordinal);
            foreach (ConnectionDefinition connection in layout.Connections)
            {
                if (!layout.TryGetRoom(connection.RoomA, out RoomDefinition a) || !layout.TryGetRoom(connection.RoomB, out RoomDefinition b))
                {
                    continue;
                }

                string pairKey = string.CompareOrdinal(a.Id, b.Id) < 0 ? a.Id + "|" + b.Id : b.Id + "|" + a.Id;
                if (!pairs.Add(pairKey))
                {
                    Warning(issues, "connection.parallel", connection.Id, "second connection between the same two rooms");
                }

                if (connection.IsNonSpatial)
                {
                    continue; // Story-driven cut: no geometry to check.
                }

                if (connection.IsVertical)
                {
                    if (Math.Abs(a.Floor - b.Floor) < 0.5f)
                    {
                        Error(issues, "connection.vertical_same_floor", connection.Id, connection.Type + " connects rooms on the same floor");
                    }

                    if (a.Rect.OverlapArea(b.Rect) < MinVerticalFootprint)
                    {
                        Error(issues, "connection.vertical_footprint", connection.Id,
                            connection.Type + " needs overlapping footprints (>= " + MinVerticalFootprint + " m²) between " + a.Id + " and " + b.Id);
                    }

                    continue;
                }

                if (!FacilityLayout.TryGetSharedEdge(a, b, out SharedEdge edge))
                {
                    Error(issues, "connection.not_adjacent", connection.Id, a.Id + " and " + b.Id + " do not share a wall");
                    continue;
                }

                float width = ConnectionTypes.OpeningWidth(connection.Type);
                if (edge.Length + 0.001f < width + 0.2f)
                {
                    Error(issues, "connection.edge_too_short", connection.Id,
                        "shared wall " + edge.Length.ToString("0.0") + " m is shorter than opening " + width.ToString("0.0") + " m + frame");
                }

                float sill = FacilityLayout.GetSill(a, b);
                float clearTop = sill + ConnectionTypes.OpeningHeight(connection.Type);
                if (a.Floor > sill + 0.01f || b.Floor > sill + 0.01f || a.Ceiling < clearTop - 0.01f || b.Ceiling < clearTop - 0.01f)
                {
                    Error(issues, "connection.vertical_clearance", connection.Id,
                        "opening at y=" + sill + " (height " + ConnectionTypes.OpeningHeight(connection.Type) + " m) does not fit both rooms");
                }
            }
        }

        private static void ValidateProgression(FacilityLayout layout, List<LayoutIssue> issues)
        {
            // Pure topology first (ignoring locks): isolated rooms are always a data error.
            var topo = new HashSet<string>(StringComparer.Ordinal);
            if (layout.TryGetRoom(layout.StartRoomId, out _))
            {
                var queue = new Queue<string>();
                queue.Enqueue(layout.StartRoomId);
                topo.Add(layout.StartRoomId);
                while (queue.Count > 0)
                {
                    string id = queue.Dequeue();
                    foreach (ConnectionDefinition connection in layout.GetConnections(id))
                    {
                        string next = connection.Other(id);
                        if (topo.Add(next))
                        {
                            queue.Enqueue(next);
                        }
                    }
                }
            }

            foreach (RoomDefinition room in layout.Rooms)
            {
                if (!topo.Contains(room.Id))
                {
                    Error(issues, "graph.isolated", room.Id, "not connected to the start room");
                }
            }

            ProgressionResult result = ProgressionSolver.Solve(layout);
            if (!result.GoalReached)
            {
                Error(issues, "progression.goal", layout.GoalRoomId, "goal room is unreachable with the defined locks and grants (soft-lock)");
            }

            foreach (RoomDefinition room in layout.Rooms)
            {
                if (topo.Contains(room.Id) && !result.IsReachable(room.Id))
                {
                    Error(issues, "progression.unreachable", room.Id, "never reachable during a playthrough (locked behind missing key/flag/power)");
                }
            }

            foreach (RoomDefinition room in layout.Rooms)
            {
                if (room.Grants.IsEmpty || !result.IsReachable(room.Id))
                {
                    continue;
                }

                bool received = true;
                foreach (string item in room.Grants.Items)
                {
                    received &= result.HasItem(item);
                }

                foreach (string flag in room.Grants.Flags)
                {
                    received &= result.HasFlag(flag);
                }

                if (!received)
                {
                    Error(issues, "progression.grant_blocked", room.Id, "grant precondition can never be met");
                }
            }
        }

        private static void ValidateDesignRules(FacilityLayout layout, List<LayoutIssue> issues)
        {
            // Every zone that the critical path visits needs a safe room in itself or a directly connected zone.
            var zoneGraph = new ZoneGraph(layout);
            foreach (ZoneDefinition zone in layout.Zones)
            {
                if (HasSafeRoom(layout, zone.Id))
                {
                    continue;
                }

                bool neighbourSafe = false;
                foreach (string neighbour in zoneGraph.GetNeighbours(zone.Id))
                {
                    neighbourSafe |= HasSafeRoom(layout, neighbour);
                }

                if (!neighbourSafe)
                {
                    Warning(issues, "design.safe_room", zone.Id, "no safe room in this zone or an adjacent zone");
                }
            }

            // Hubs need more than one way in (alternative routes, shortcuts).
            foreach (ZoneDefinition zone in layout.Zones)
            {
                if (layout.Zones.Count > 1 && zoneGraph.GetNeighbours(zone.Id).Count == 0)
                {
                    Error(issues, "design.zone_isolated", zone.Id, "zone has no connection to any other zone");
                }
            }

            foreach (RoomDefinition room in layout.Rooms)
            {
                if (room.Type == "stairwell" && !StairwellPlanner.TryPlan(layout, room, out _, out string stairProblem))
                {
                    Error(issues, "design.stairwell", room.Id, stairProblem);
                }

                if (room.HasTag("safe_room") && layout.TryGetLightingProfile(room.LightingId, out LightingProfileDefinition safeLight) &&
                    !safeLight.Unpowered.IsLit && !(layout.TryGetZone(room.ZoneId, out ZoneDefinition safeZone) && IsGridInitiallyPowered(layout, safeZone.GridId)))
                {
                    Error(issues, "design.safe_room_dark", room.Id, "safe room has no light before its grid is powered");
                }

                if (room.HasTag("safe_room") && room.HasTag("enemy_patrol"))
                {
                    Error(issues, "design.safe_room_patrol", room.Id, "a safe room must not be an enemy patrol area");
                }
            }

            foreach (SpawnDefinition spawn in layout.Spawns)
            {
                if (spawn.Kind == SpawnKind.Enemy && layout.TryGetRoom(spawn.RoomId, out RoomDefinition room) && room.HasTag("safe_room"))
                {
                    Error(issues, "design.enemy_in_safe_room", spawn.Id, "enemy spawn inside safe room " + room.Id);
                }

                if (spawn.Kind == SpawnKind.Checkpoint && layout.TryGetRoom(spawn.RoomId, out RoomDefinition cp) &&
                    !cp.HasTag("safe_room") && !cp.HasTag("critical"))
                {
                    Warning(issues, "design.checkpoint_location", spawn.Id, "checkpoint outside safe/critical room");
                }
            }
        }

        private static bool IsGridInitiallyPowered(FacilityLayout layout, string gridId) =>
            gridId.Length == 0 || (layout.TryGetPowerGrid(gridId, out PowerGridDefinition grid) && grid.InitiallyPowered);

        /// <summary>Enemy archetypes known to the layout (mirror of Contracts.Ids.EnemyIds; EditMode test keeps them in sync).</summary>
        public static readonly string[] EnemyArchetypes = { "enemy.listener", "enemy.watcher", "enemy.hunter" };

        private static void ValidateEnemies(FacilityLayout layout, List<LayoutIssue> issues)
        {
            foreach (PatrolRouteDefinition route in layout.Routes)
            {
                if (!layout.TryGetZone(route.ZoneId, out _))
                {
                    Error(issues, "route.zone", route.Id, "unknown zone " + route.ZoneId);
                    continue;
                }

                if (route.Points.Count < 2)
                {
                    Error(issues, "route.points", route.Id, "a patrol route needs at least 2 points");
                    continue;
                }

                var rooms = new RoomDefinition[route.Points.Count];
                for (int i = 0; i < route.Points.Count; i++)
                {
                    WorldPoint p = route.Points[i];
                    if (!layout.TryFindRoomAt(p.X, p.Y + 0.1f, p.Z, out rooms[i]))
                    {
                        Error(issues, "route.point_outside", route.Id, "point " + i + " lies outside every room");
                    }
                    else if (!string.Equals(rooms[i].ZoneId, route.ZoneId, StringComparison.Ordinal))
                    {
                        Error(issues, "route.point_zone", route.Id, "point " + i + " lies in " + rooms[i].ZoneId + ", not in the route's zone");
                    }
                }

                int segments = route.Loop ? route.Points.Count : route.Points.Count - 1;
                for (int i = 0; i < segments; i++)
                {
                    RoomDefinition a = rooms[i];
                    RoomDefinition b = rooms[(i + 1) % route.Points.Count];
                    if (a != null && b != null && !ReferenceEquals(a, b) && !AreWalkConnected(layout, a, b))
                    {
                        Error(issues, "route.segment", route.Id, "segment " + i + " jumps from " + a.Id + " to " + b.Id + " without a door between them");
                    }
                }
            }

            foreach (SpawnDefinition spawn in layout.Spawns)
            {
                if (spawn.Kind != SpawnKind.Enemy)
                {
                    continue;
                }

                if (Array.IndexOf(EnemyArchetypes, spawn.Archetype) < 0)
                {
                    Error(issues, "enemy.archetype", spawn.Id, "archetype '" + spawn.Archetype + "' is not an EnemyIds value");
                }

                if (!spawn.HasPosition)
                {
                    Error(issues, "enemy.position", spawn.Id, "enemy markers need an exact position");
                }

                if (spawn.RouteId.Length > 0)
                {
                    if (!layout.TryGetRoute(spawn.RouteId, out PatrolRouteDefinition route))
                    {
                        Error(issues, "enemy.route", spawn.Id, "unknown patrol route " + spawn.RouteId);
                    }
                    else if (layout.TryGetRoom(spawn.RoomId, out RoomDefinition room) && !string.Equals(room.ZoneId, route.ZoneId, StringComparison.Ordinal))
                    {
                        Error(issues, "enemy.route", spawn.Id, "route " + route.Id + " belongs to another zone");
                    }
                }
            }
        }

        /// <summary>True if a door/opening (not a shaft or scene transition) connects the two rooms.</summary>
        private static bool AreWalkConnected(FacilityLayout layout, RoomDefinition a, RoomDefinition b)
        {
            foreach (ConnectionDefinition connection in layout.GetConnections(a.Id))
            {
                if (connection.IsWallOpening && string.Equals(connection.Other(a.Id), b.Id, StringComparison.Ordinal))
                {
                    return true;
                }
            }

            return false;
        }

        private static bool HasSafeRoom(FacilityLayout layout, string zoneId)
        {
            foreach (RoomDefinition room in layout.GetRoomsInZone(zoneId))
            {
                if (room.HasTag("safe_room"))
                {
                    return true;
                }
            }

            return false;
        }

        private static void CheckRequirement(FacilityLayout layout, Requirement requirement, string subject, List<LayoutIssue> issues)
        {
            CheckCategories(requirement.Items, "item", subject, issues);
            CheckCategories(requirement.Flags, "flag", subject, issues);
            foreach (string grid in requirement.Power)
            {
                if (!layout.TryGetPowerGrid(grid, out _))
                {
                    Error(issues, "ref.grid", subject, "unknown power grid " + grid);
                }
            }
        }

        private static void CheckCategories(IReadOnlyList<string> ids, string category, string subject, List<LayoutIssue> issues)
        {
            foreach (string id in ids)
            {
                if (!StableIds.IsValid(id) || StableIds.GetCategory(id) != category)
                {
                    Error(issues, "id.category", subject, "'" + id + "' must be a valid '" + category + ".*' id");
                }
            }
        }

        private static void Error(List<LayoutIssue> issues, string code, string subject, string message) =>
            issues.Add(new LayoutIssue(LayoutIssueSeverity.Error, code, subject, message));

        private static void Warning(List<LayoutIssue> issues, string code, string subject, string message) =>
            issues.Add(new LayoutIssue(LayoutIssueSeverity.Warning, code, subject, message));
    }
}
