using System;
using System.Collections.Generic;

namespace HollowBelow.World.Domain
{
    /// <summary>Axis-aligned rectangle on the XZ plane (meters, world space). X = east, Z = north.</summary>
    public readonly struct RectXZ
    {
        public RectXZ(float x0, float z0, float x1, float z1)
        {
            X0 = x0;
            Z0 = z0;
            X1 = x1;
            Z1 = z1;
        }

        public float X0 { get; }

        public float Z0 { get; }

        public float X1 { get; }

        public float Z1 { get; }

        public float Width => X1 - X0;

        public float Depth => Z1 - Z0;

        public float CenterX => (X0 + X1) * 0.5f;

        public float CenterZ => (Z0 + Z1) * 0.5f;

        public bool IsValid => X1 > X0 && Z1 > Z0;

        public bool Contains(float x, float z) => x >= X0 && x <= X1 && z >= Z0 && z <= Z1;

        /// <summary>Area of the intersection with <paramref name="other"/> (0 when they only touch).</summary>
        public float OverlapArea(in RectXZ other)
        {
            float w = Math.Min(X1, other.X1) - Math.Max(X0, other.X0);
            float d = Math.Min(Z1, other.Z1) - Math.Max(Z0, other.Z0);
            return w > 0f && d > 0f ? w * d : 0f;
        }

        public override string ToString() => "[" + X0 + ", " + Z0 + ", " + X1 + ", " + Z1 + "]";
    }

    /// <summary>A wall segment shared by two touching rooms. Used for door placement and validation.</summary>
    public readonly struct SharedEdge
    {
        public SharedEdge(bool alongX, float fixedCoordinate, float from, float to)
        {
            AlongX = alongX;
            FixedCoordinate = fixedCoordinate;
            From = from;
            To = to;
        }

        /// <summary>True: the edge runs along X at z = <see cref="FixedCoordinate"/>. False: runs along Z at x = FixedCoordinate.</summary>
        public bool AlongX { get; }

        public float FixedCoordinate { get; }

        public float From { get; }

        public float To { get; }

        public float Length => To - From;

        public float Center => (From + To) * 0.5f;
    }

    /// <summary>Requirements for traversing a connection or receiving a grant. Empty = always satisfied.</summary>
    public sealed class Requirement
    {
        public static readonly Requirement None = new Requirement(Array.Empty<string>(), Array.Empty<string>(), Array.Empty<string>());

        public Requirement(IReadOnlyList<string> items, IReadOnlyList<string> flags, IReadOnlyList<string> power)
        {
            Items = items ?? Array.Empty<string>();
            Flags = flags ?? Array.Empty<string>();
            Power = power ?? Array.Empty<string>();
        }

        /// <summary>Item ids the player must carry ("item.*").</summary>
        public IReadOnlyList<string> Items { get; }

        /// <summary>Story flags that must be set ("flag.*").</summary>
        public IReadOnlyList<string> Flags { get; }

        /// <summary>Power grids that must be powered ("grid.*").</summary>
        public IReadOnlyList<string> Power { get; }

        public bool IsEmpty => Items.Count == 0 && Flags.Count == 0 && Power.Count == 0;

        public bool IsSatisfiedBy(IProgressState state)
        {
            for (int i = 0; i < Items.Count; i++)
            {
                if (!state.HasItem(Items[i]))
                {
                    return false;
                }
            }

            for (int i = 0; i < Flags.Count; i++)
            {
                if (!state.HasFlag(Flags[i]))
                {
                    return false;
                }
            }

            for (int i = 0; i < Power.Count; i++)
            {
                if (!state.IsPowered(Power[i]))
                {
                    return false;
                }
            }

            return true;
        }

        public override string ToString()
        {
            if (IsEmpty)
            {
                return "none";
            }

            var parts = new List<string>();
            parts.AddRange(Items);
            parts.AddRange(Flags);
            parts.AddRange(Power);
            return string.Join(" + ", parts);
        }
    }

    /// <summary>Read-only view of progression state used to evaluate <see cref="Requirement"/>s.</summary>
    public interface IProgressState
    {
        bool HasItem(string itemId);

        bool HasFlag(string flagId);

        bool IsPowered(string gridId);
    }

    /// <summary>What the player can obtain in a room (items, story flags, restored power).</summary>
    public sealed class Grants
    {
        public static readonly Grants None = new Grants(Array.Empty<string>(), Array.Empty<string>(), Array.Empty<string>(), Requirement.None);

        public Grants(IReadOnlyList<string> items, IReadOnlyList<string> flags, IReadOnlyList<string> power, Requirement requires)
        {
            Items = items ?? Array.Empty<string>();
            Flags = flags ?? Array.Empty<string>();
            Power = power ?? Array.Empty<string>();
            Requires = requires ?? Requirement.None;
        }

        public IReadOnlyList<string> Items { get; }

        public IReadOnlyList<string> Flags { get; }

        public IReadOnlyList<string> Power { get; }

        /// <summary>Precondition for receiving the grant (e.g. the reception terminal needs the house rules).</summary>
        public Requirement Requires { get; }

        public bool IsEmpty => Items.Count == 0 && Flags.Count == 0 && Power.Count == 0;
    }

    public enum ConnectionType
    {
        Door = 0,
        DoubleDoor = 1,
        SecurityDoor = 2,
        BlastDoor = 3,
        AirlockDoor = 4,
        VaultDoor = 5,
        CellDoor = 6,
        SwingDoor = 7,
        RollerDoor = 8,
        HiddenDoor = 9,
        Bulkhead = 10,
        Gate = 11,
        Opening = 12,
        Breach = 13,
        Stairs = 14,
        Ladder = 15,
        Hatch = 16,
        Vent = 17,
        Elevator = 18,

        /// <summary>Non-spatial scene transition (drive to the mine, recall booth → memory). No geometry, story-driven.</summary>
        Transition = 19
    }

    /// <summary>How a connection behaves when traversed from b to a.</summary>
    public enum ReverseRule
    {
        /// <summary>Same requirement in both directions.</summary>
        Same = 0,

        /// <summary>Never traversable from b to a (point of no return).</summary>
        Never = 1,

        /// <summary>Barred on the b side: becomes two-way once the player has passed a → b (shortcut unlocking).</summary>
        AfterTraverse = 2,

        /// <summary>b → a uses <see cref="ConnectionDefinition.ReverseRequirement"/>.</summary>
        Custom = 3
    }

    public sealed class LevelDefinition
    {
        public LevelDefinition(string id, float floor, string name)
        {
            Id = id;
            Floor = floor;
            Name = name ?? string.Empty;
        }

        public string Id { get; }

        public float Floor { get; }

        public string Name { get; }
    }

    public sealed class ZoneDefinition
    {
        public ZoneDefinition(string id, string chapter, string name, string scenePrefix, string gridId, string ambienceCueId, int memoryBudgetMb, float humPresence = 0f)
        {
            HumPresence = humPresence;
            Id = id;
            Chapter = chapter ?? string.Empty;
            Name = name ?? string.Empty;
            ScenePrefix = scenePrefix ?? string.Empty;
            GridId = gridId ?? string.Empty;
            AmbienceCueId = ambienceCueId ?? string.Empty;
            MemoryBudgetMb = memoryBudgetMb;
        }

        /// <summary>Streaming unit id ("zone.z3_clinical").</summary>
        public string Id { get; }

        /// <summary>Story chapter id(s) played in this zone ("CH03"), docs/narrative (story-audio).</summary>
        public string Chapter { get; }

        public string Name { get; }

        /// <summary>Scene name prefix; scene "{prefix}", greybox "GB_{prefix}" (docs/systems/world.md §2).</summary>
        public string ScenePrefix { get; }

        /// <summary>Power grid feeding the zone's main lighting, or empty.</summary>
        public string GridId { get; }

        /// <summary>Zone ambience cue id ("amb.*") as data for story-audio, which alone plays ambience (ADR-030).</summary>
        public string AmbienceCueId { get; }

        /// <summary>Estimated resident memory of the zone's scenes when loaded (MB). Used by the streaming planner.</summary>
        public int MemoryBudgetMb { get; }

        /// <summary>Default Hum presence 0..1 of the zone's rooms (rooms may override; Quiet Rooms are always 0).</summary>
        public float HumPresence { get; }
    }

    public sealed class RoomDefinition
    {
        public RoomDefinition(
            string id,
            string zoneId,
            string name,
            string type,
            float floor,
            float height,
            RectXZ rect,
            string lightingId,
            IReadOnlyList<string> tags,
            Grants grants,
            int area = 0,
            float humOverride = -1f,
            string audioZoneId = null,
            string floorSurface = null,
            string wallSurface = null,
            string ambienceCueId = null)
        {
            AmbienceCueId = ambienceCueId ?? string.Empty;
            Id = id;
            ZoneId = zoneId;
            Area = area;
            HumOverride = humOverride;
            AudioZoneId = string.IsNullOrEmpty(audioZoneId) ? DefaultAudioZoneId(id) : audioZoneId;
            FloorSurface = string.IsNullOrEmpty(floorSurface) ? SurfaceDefaults.FloorFor(type, SafeTags(tags)) : floorSurface;
            WallSurface = string.IsNullOrEmpty(wallSurface) ? SurfaceDefaults.WallFor(type, SafeTags(tags)) : wallSurface;
            Name = name ?? string.Empty;
            Type = type ?? string.Empty;
            Floor = floor;
            Height = height;
            Rect = rect;
            LightingId = lightingId ?? string.Empty;
            Tags = tags ?? Array.Empty<string>();
            Grants = grants ?? Grants.None;
        }

        public string Id { get; }

        public string ZoneId { get; }

        /// <summary>
        /// Design area 1..12 of the world brief (1 forest/access … 12 deepest research), 0 = outside the facility
        /// (prologue studio, memory sequences). docs/systems/world.md §2.
        /// </summary>
        public int Area { get; }

        public string Name { get; }

        /// <summary>Room archetype ("office", "ward", "tunnel" ...). Drives blockout colour and kit selection.</summary>
        public string Type { get; }

        /// <summary>World Y of the floor.</summary>
        public float Floor { get; }

        /// <summary>Clear height floor → ceiling.</summary>
        public float Height { get; }

        public float Ceiling => Floor + Height;

        public RectXZ Rect { get; }

        /// <summary>Lighting profile id ("lighting.*"), see docs/systems/world.md §6.5.</summary>
        public string LightingId { get; }

        public IReadOnlyList<string> Tags { get; }

        public Grants Grants { get; }

        /// <summary>
        /// Room-specific ambience cue ("amb.*") layered by story-audio over the zone ambience, or empty. Data only:
        /// world-environment plays no ambience (ADR-030).
        /// </summary>
        public string AmbienceCueId { get; }

        /// <summary>Hum presence override 0..1, or a negative value to use the zone default.</summary>
        public float HumOverride { get; }

        /// <summary>Acoustic zone id ("audiozone.*") published via AudioZoneChanged. Default: the room id with category "audiozone".</summary>
        public string AudioZoneId { get; }

        /// <summary>Surface id of the floor ("surface.*", Contracts.Ids.SurfaceIds) → physics material PM_&lt;Surface&gt;.</summary>
        public string FloorSurface { get; }

        /// <summary>Surface id of walls and ceiling.</summary>
        public string WallSurface { get; }

        public bool IsQuietRoom => HasTag("quiet_room");

        public static string DefaultAudioZoneId(string roomId)
        {
            if (string.IsNullOrEmpty(roomId))
            {
                return string.Empty;
            }

            int dot = roomId.IndexOf('.');
            return "audiozone." + (dot >= 0 ? roomId.Substring(dot + 1) : roomId);
        }

        public bool HasTag(string tag)
        {
            for (int i = 0; i < Tags.Count; i++)
            {
                if (string.Equals(Tags[i], tag, StringComparison.Ordinal))
                {
                    return true;
                }
            }

            return false;
        }

        private static IReadOnlyList<string> SafeTags(IReadOnlyList<string> tags) => tags ?? Array.Empty<string>();

        public bool Contains(float x, float y, float z) => Rect.Contains(x, z) && y >= Floor - 0.5f && y <= Ceiling;
    }

    public sealed class ConnectionDefinition
    {
        public ConnectionDefinition(
            string id,
            string roomA,
            string roomB,
            ConnectionType type,
            Requirement requirement,
            ReverseRule reverse,
            Requirement reverseRequirement,
            IReadOnlyList<string> tags)
        {
            Id = id;
            RoomA = roomA;
            RoomB = roomB;
            Type = type;
            Requirement = requirement ?? Requirement.None;
            Reverse = reverse;
            ReverseRequirement = reverseRequirement ?? Requirement.None;
            Tags = tags ?? Array.Empty<string>();
        }

        /// <summary>Stable id shared with gameplay door/interactable components ("door.z3_quiet_room_2").</summary>
        public string Id { get; }

        public string RoomA { get; }

        public string RoomB { get; }

        public ConnectionType Type { get; }

        /// <summary>Requirement for a → b (and b → a when <see cref="Reverse"/> is <see cref="ReverseRule.Same"/>).</summary>
        public Requirement Requirement { get; }

        public ReverseRule Reverse { get; }

        public Requirement ReverseRequirement { get; }

        public IReadOnlyList<string> Tags { get; }

        public bool IsVertical => ConnectionTypes.IsVertical(Type);

        /// <summary>Scene transition without geometry (see <see cref="ConnectionType.Transition"/>).</summary>
        public bool IsNonSpatial => ConnectionTypes.IsNonSpatial(Type);

        /// <summary>True for doors/openings in a shared wall (neither vertical nor a scene transition).</summary>
        public bool IsWallOpening => !IsVertical && !IsNonSpatial;

        public bool HasTag(string tag)
        {
            for (int i = 0; i < Tags.Count; i++)
            {
                if (string.Equals(Tags[i], tag, StringComparison.Ordinal))
                {
                    return true;
                }
            }

            return false;
        }

        public string Other(string roomId) => string.Equals(roomId, RoomA, StringComparison.Ordinal) ? RoomB : RoomA;
    }

    public sealed class PowerGridDefinition
    {
        public PowerGridDefinition(string id, bool initiallyPowered, string note)
        {
            Id = id;
            InitiallyPowered = initiallyPowered;
            Note = note ?? string.Empty;
        }

        public string Id { get; }

        public bool InitiallyPowered { get; }

        public string Note { get; }
    }

    public enum SpawnKind
    {
        /// <summary>New-game start position. Exactly one per facility.</summary>
        Player = 0,

        /// <summary>Respawn / load position next to a save point.</summary>
        Checkpoint = 1,

        /// <summary>Enemy placement marker (owned by gameplay-ai; archetype is a hint).</summary>
        Enemy = 2,

        /// <summary>Benchmark camera path point "spawn.bench_bm&lt;NN&gt;_p&lt;MM&gt;" (PERFORMANCE_REQUIREMENTS §10.1).</summary>
        Benchmark = 3
    }

    public sealed class SpawnDefinition
    {
        public SpawnDefinition(string id, string roomId, SpawnKind kind, string archetype)
            : this(id, roomId, kind, archetype, false, 0f, 0f, 0f, 0f)
        {
        }

        public SpawnDefinition(string id, string roomId, SpawnKind kind, string archetype, bool hasPosition, float x, float y, float z, float yawDegrees)
            : this(id, roomId, kind, archetype, hasPosition, x, y, z, yawDegrees, string.Empty)
        {
        }

        public SpawnDefinition(
            string id, string roomId, SpawnKind kind, string archetype, bool hasPosition, float x, float y, float z, float yawDegrees, string routeId)
        {
            RouteId = routeId ?? string.Empty;
            Id = id;
            RoomId = roomId;
            Kind = kind;
            Archetype = archetype ?? string.Empty;
            HasPosition = hasPosition;
            X = x;
            Y = y;
            Z = z;
            YawDegrees = yawDegrees;
        }

        /// <summary>True if the data defines an exact position; otherwise the room centre on the floor is used.</summary>
        public bool HasPosition { get; }

        public float X { get; }

        public float Y { get; }

        public float Z { get; }

        /// <summary>Facing around Y in degrees: 0 = north (+Z), 90 = east (+X).</summary>
        public float YawDegrees { get; }

        /// <summary>Optional patrol route ("route.*") for enemy markers; empty for stationary/hunting spawns.</summary>
        public string RouteId { get; }

        public string Id { get; }

        public string RoomId { get; }

        public SpawnKind Kind { get; }

        public string Archetype { get; }
    }

    public enum TriggerKind
    {
        Story = 0,
        Scare = 1,
        Tension = 2,
        Ambience = 3
    }

    public sealed class TriggerDefinition
    {
        public TriggerDefinition(string id, string roomId, TriggerKind kind)
        {
            Id = id;
            RoomId = roomId;
            Kind = kind;
        }

        public string Id { get; }

        public string RoomId { get; }

        public TriggerKind Kind { get; }
    }

    /// <summary>
    /// Enemy patrol route ("route.&lt;zone&gt;_&lt;name&gt;"): waypoints on the floor in walking order. Loop routes return from the last
    /// to the first point; others are walked back and forth. Consumed by gameplay-ai through Contracts.World.IEnemySpawnMarkers.
    /// </summary>
    public sealed class PatrolRouteDefinition
    {
        public PatrolRouteDefinition(string id, string zoneId, bool loop, IReadOnlyList<WorldPoint> points)
        {
            Id = id;
            ZoneId = zoneId;
            Loop = loop;
            Points = points ?? Array.Empty<WorldPoint>();
        }

        public string Id { get; }

        public string ZoneId { get; }

        public bool Loop { get; }

        public IReadOnlyList<WorldPoint> Points { get; }
    }

    /// <summary>Checkpoint volume ("checkpoint.*") placed by world; publishes Contracts.Flow.CheckpointReached.</summary>
    public sealed class CheckpointDefinition
    {
        public CheckpointDefinition(string id, string roomId, bool forceSave)
        {
            Id = id;
            RoomId = roomId;
            ForceSave = forceSave;
        }

        public string Id { get; }

        public string RoomId { get; }

        /// <summary>Ignore the minimum autosave interval (chapter starts, before chases).</summary>
        public bool ForceSave { get; }
    }

    /// <summary>
    /// Default footstep/acoustic surfaces per room type (ids mirror Contracts.Ids.SurfaceIds; the domain stays engine-free,
    /// EditMode tests check every value against SurfaceIds.All). Rooms override with "surface": { "floor", "wall" }.
    /// </summary>
    public static class SurfaceDefaults
    {
        public const string Concrete = "surface.concrete";
        public const string Tile = "surface.tile";
        public const string MetalSolid = "surface.metal_solid";
        public const string MetalGrate = "surface.metal_grate";
        public const string Wood = "surface.wood";
        public const string Carpet = "surface.carpet";
        public const string Gravel = "surface.gravel";
        public const string Dirt = "surface.dirt";
        public const string WaterShallow = "surface.water_shallow";
        public const string Salt = "surface.salt";
        public const string Drywall = "surface.drywall";
        public const string ShieldedWall = "surface.shielded_wall";
        public const string Door = "surface.door";

        public static string FloorFor(string roomType, IReadOnlyList<string> tags)
        {
            switch (roomType)
            {
                case "exterior": return Dirt;
                case "office":
                case "bedroom":
                case "archive":
                case "chamber": return Carpet;
                case "studio":
                case "apartment":
                case "chapel": return Wood;
                case "industrial":
                case "storage":
                case "locker":
                case "workshop": return Concrete;
                case "airlock":
                case "server": return MetalSolid;
                case "stairwell": return MetalGrate;
                case "tunnel":
                case "cavern": return Salt;
                default: return Tile;
            }
        }

        public static string WallFor(string roomType, IReadOnlyList<string> tags)
        {
            for (int i = 0; i < tags.Count; i++)
            {
                if (tags[i] == "quiet_room")
                {
                    return ShieldedWall;
                }
            }

            switch (roomType)
            {
                case "exterior":
                case "industrial":
                case "storage":
                case "stairwell":
                case "chapel": return Concrete;
                case "airlock":
                case "locker": return MetalSolid;
                case "washroom":
                case "kitchen": return Tile;
                case "tunnel":
                case "cavern": return Salt;
                default: return Drywall;
            }
        }
    }

    /// <summary>Light state of a profile for one power condition. Colour is linear-agnostic sRGB (0..1).</summary>
    public readonly struct LightSpec
    {
        public LightSpec(float r, float g, float b, float intensity, string flicker)
        {
            R = r;
            G = g;
            B = b;
            Intensity = intensity;
            Flicker = flicker ?? "none";
        }

        public float R { get; }

        public float G { get; }

        public float B { get; }

        /// <summary>URP light intensity of the room's key light. 0 = no light source in this state.</summary>
        public float Intensity { get; }

        /// <summary>"none", "sputter", "dying" or "unstable" (see FlickerMode).</summary>
        public string Flicker { get; }

        public bool IsLit => Intensity > 0f;
    }

    /// <summary>
    /// Lighting profile of a room ("lighting.*"): key light with mains power and on battery/emergency power, local fog
    /// density and a behaviour tag for special fixtures (beacons, motion sensors, pulses). docs/systems/world.md §6.5.
    /// </summary>
    public sealed class LightingProfileDefinition
    {
        public LightingProfileDefinition(string id, LightSpec powered, LightSpec unpowered, float fogDensity, string behavior, string description)
            : this(id, powered, unpowered, fogDensity, behavior, description, string.Empty, string.Empty)
        {
        }

        public LightingProfileDefinition(
            string id, LightSpec powered, LightSpec unpowered, float fogDensity, string behavior, string description, string fixture, string fixtureSecondary)
        {
            Fixture = fixture ?? string.Empty;
            FixtureSecondary = fixtureSecondary ?? string.Empty;
            Id = id;
            Powered = powered;
            Unpowered = unpowered;
            FogDensity = fogDensity;
            Behavior = behavior ?? string.Empty;
            Description = description ?? string.Empty;
        }

        public string Id { get; }

        /// <summary>State while the zone's grid is powered (or always, for zones without a grid).</summary>
        public LightSpec Powered { get; }

        /// <summary>State while the zone's grid is down (emergency/battery fixtures).</summary>
        public LightSpec Unpowered { get; }

        /// <summary>Exponential fog density for the room's local volume (rendering-performance).</summary>
        public float FogDensity { get; }

        public string Behavior { get; }

        public string Description { get; }

        /// <summary>
        /// LightProfile prefab kind of rendering-performance ("CeilingFluorescent" → LP_CeilingFluorescent.prefab), empty for
        /// ambient-only profiles (no placed light). Mirrors Rendering's LightingProfileMap; rendering tests the consistency.
        /// </summary>
        public string Fixture { get; }

        /// <summary>Optional second prefab: emergency light while the zone grid is down, or an accent in zones without grid.</summary>
        public string FixtureSecondary { get; }

        public bool IsAmbientOnly => Fixture.Length == 0;
    }

    /// <summary>Static conversions and constants for <see cref="ConnectionType"/>.</summary>
    public static class ConnectionTypes
    {
        /// <summary>Clear height required for a walkable opening (m).</summary>
        public const float WalkHeight = 2.1f;

        /// <summary>Crawl height for vents and breaches (m).</summary>
        public const float CrawlHeight = 1.0f;

        public static bool IsVertical(ConnectionType type) =>
            type == ConnectionType.Ladder || type == ConnectionType.Hatch || type == ConnectionType.Elevator;

        /// <summary>True for connections without physical geometry (scene transitions).</summary>
        public static bool IsNonSpatial(ConnectionType type) => type == ConnectionType.Transition;

        /// <summary>Opening width used by the blockout generator and the shared-edge validation (m).</summary>
        public static float OpeningWidth(ConnectionType type)
        {
            switch (type)
            {
                case ConnectionType.DoubleDoor:
                case ConnectionType.SwingDoor:
                    return 1.8f;
                case ConnectionType.BlastDoor:
                case ConnectionType.Gate:
                case ConnectionType.RollerDoor:
                    return 3.0f;
                case ConnectionType.Opening:
                    return 2.4f;
                case ConnectionType.Stairs:
                    return 1.6f;
                case ConnectionType.Breach:
                case ConnectionType.Vent:
                    return 0.9f;
                case ConnectionType.Bulkhead:
                case ConnectionType.AirlockDoor:
                case ConnectionType.SecurityDoor:
                case ConnectionType.VaultDoor:
                    return 1.4f;
                default:
                    return 1.0f;
            }
        }

        public static float OpeningHeight(ConnectionType type)
        {
            switch (type)
            {
                case ConnectionType.Vent:
                    return CrawlHeight;
                case ConnectionType.BlastDoor:
                case ConnectionType.Gate:
                case ConnectionType.RollerDoor:
                    return 2.8f;
                default:
                    return WalkHeight;
            }
        }

        public static bool TryParse(string value, out ConnectionType type)
        {
            switch (value)
            {
                case "door": type = ConnectionType.Door; return true;
                case "double_door": type = ConnectionType.DoubleDoor; return true;
                case "security_door": type = ConnectionType.SecurityDoor; return true;
                case "blast_door": type = ConnectionType.BlastDoor; return true;
                case "airlock_door": type = ConnectionType.AirlockDoor; return true;
                case "vault_door": type = ConnectionType.VaultDoor; return true;
                case "cell_door": type = ConnectionType.CellDoor; return true;
                case "swing_door": type = ConnectionType.SwingDoor; return true;
                case "roller_door": type = ConnectionType.RollerDoor; return true;
                case "hidden_door": type = ConnectionType.HiddenDoor; return true;
                case "bulkhead": type = ConnectionType.Bulkhead; return true;
                case "gate": type = ConnectionType.Gate; return true;
                case "opening": type = ConnectionType.Opening; return true;
                case "breach": type = ConnectionType.Breach; return true;
                case "stairs": type = ConnectionType.Stairs; return true;
                case "ladder": type = ConnectionType.Ladder; return true;
                case "hatch": type = ConnectionType.Hatch; return true;
                case "vent": type = ConnectionType.Vent; return true;
                case "elevator": type = ConnectionType.Elevator; return true;
                case "transition": type = ConnectionType.Transition; return true;
                default: type = ConnectionType.Door; return false;
            }
        }
    }
}
