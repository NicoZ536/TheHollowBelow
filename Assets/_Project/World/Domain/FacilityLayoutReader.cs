using System;
using System.Collections.Generic;
using HollowBelow.Core.Serialization;

namespace HollowBelow.World.Domain
{
    /// <summary>Thrown when the layout JSON is structurally invalid (wrong types, missing mandatory fields).</summary>
    public sealed class LayoutFormatException : Exception
    {
        public LayoutFormatException(string path, string message)
            : base("FacilityLayout " + path + ": " + message)
        {
            Path = path;
        }

        /// <summary>JSON path of the offending value, e.g. "rooms[12].rect".</summary>
        public string Path { get; }
    }

    /// <summary>
    /// Parses FacilityLayout.json (schema 1) into a <see cref="FacilityLayout"/>.
    /// Structural errors throw <see cref="LayoutFormatException"/>; semantic checks (references, geometry, progression)
    /// are the job of <see cref="LayoutValidator"/>.
    /// </summary>
    public static class FacilityLayoutReader
    {
        public const int SupportedSchema = 1;

        public static FacilityLayout Parse(string json)
        {
            if (json == null)
            {
                throw new ArgumentNullException(nameof(json));
            }

            object rootValue;
            try
            {
                rootValue = MiniJson.Parse(json);
            }
            catch (JsonParseException exception)
            {
                throw new LayoutFormatException("$", "invalid JSON at character " + exception.Position + ": " + exception.Message);
            }

            Dictionary<string, object> root = AsObject(rootValue, "$");
            int schema = (int)GetNumber(root, "schema", "$", 0);
            if (schema != SupportedSchema)
            {
                throw new LayoutFormatException("$.schema", "unsupported schema " + schema + " (expected " + SupportedSchema + ")");
            }

            var levels = new List<LevelDefinition>();
            ForEachObject(root, "levels", (o, p) => levels.Add(new LevelDefinition(
                GetString(o, "id", p), GetNumber(o, "floor", p), GetString(o, "name", p, false))));

            var zones = new List<ZoneDefinition>();
            ForEachObject(root, "zones", (o, p) => zones.Add(new ZoneDefinition(
                GetString(o, "id", p),
                GetString(o, "chapter", p, false),
                GetString(o, "name", p, false),
                GetString(o, "scenePrefix", p),
                GetString(o, "grid", p, false),
                GetString(o, "ambience", p, false),
                (int)GetNumber(o, "memoryBudgetMB", p),
                (float)GetNumber(o, "hum", p, 0))));

            var rooms = new List<RoomDefinition>();
            ForEachObject(root, "rooms", (o, p) => rooms.Add(ReadRoom(o, p)));

            var connections = new List<ConnectionDefinition>();
            ForEachObject(root, "connections", (o, p) => connections.Add(ReadConnection(o, p)));

            var grids = new List<PowerGridDefinition>();
            ForEachObject(root, "powerGrids", (o, p) => grids.Add(new PowerGridDefinition(
                GetString(o, "id", p), GetBool(o, "initiallyPowered", p), GetString(o, "note", p, false))));

            var spawns = new List<SpawnDefinition>();
            ForEachObject(root, "spawns", (o, p) => spawns.Add(ReadSpawn(o, p)));

            var triggers = new List<TriggerDefinition>();
            ForEachObject(root, "triggers", (o, p) => triggers.Add(new TriggerDefinition(
                GetString(o, "id", p), GetString(o, "room", p), ParseTriggerKind(GetString(o, "kind", p), p))));

            var lighting = new List<LightingProfileDefinition>();
            ForEachObject(root, "lightingProfiles", (o, p) => lighting.Add(new LightingProfileDefinition(
                GetString(o, "id", p),
                ReadLightSpec(AsObject(Get(o, "powered", p), p + ".powered"), p + ".powered"),
                ReadLightSpec(AsObject(Get(o, "unpowered", p), p + ".unpowered"), p + ".unpowered"),
                (float)GetNumber(o, "fog", p, 0),
                GetString(o, "behavior", p, false),
                GetString(o, "description", p, false),
                GetString(o, "fixture", p, false),
                GetString(o, "fixtureSecondary", p, false))));

            var routes = new List<PatrolRouteDefinition>();
            ForEachObject(root, "routes", (o, p) => routes.Add(ReadRoute(o, p)));

            var checkpoints = new List<CheckpointDefinition>();
            ForEachObject(root, "checkpoints", (o, p) => checkpoints.Add(new CheckpointDefinition(
                GetString(o, "id", p), GetString(o, "room", p), o.TryGetValue("forceSave", out object force) && force is bool b && b)));

            return new FacilityLayout(
                GetString(root, "startRoom", "$"),
                GetString(root, "goalRoom", "$"),
                levels,
                zones,
                rooms,
                connections,
                grids,
                spawns,
                triggers,
                lighting,
                checkpoints,
                routes);
        }

        private static LightSpec ReadLightSpec(Dictionary<string, object> o, string path)
        {
            string hex = GetString(o, "color", path);
            if (hex.Length != 7 || hex[0] != '#' ||
                !int.TryParse(hex.Substring(1), System.Globalization.NumberStyles.HexNumber, System.Globalization.CultureInfo.InvariantCulture, out int rgb))
            {
                throw new LayoutFormatException(path + ".color", "expected #RRGGBB");
            }

            string flicker = GetString(o, "flicker", path, false);
            if (flicker.Length == 0)
            {
                flicker = "none";
            }

            if (flicker != "none" && flicker != "sputter" && flicker != "dying" && flicker != "unstable")
            {
                throw new LayoutFormatException(path + ".flicker", "unknown flicker '" + flicker + "'");
            }

            float intensity = GetNumber(o, "intensity", path);
            if (intensity < 0f)
            {
                throw new LayoutFormatException(path + ".intensity", "must be >= 0");
            }

            return new LightSpec(((rgb >> 16) & 0xFF) / 255f, ((rgb >> 8) & 0xFF) / 255f, (rgb & 0xFF) / 255f, intensity, flicker);
        }

        private static RoomDefinition ReadRoom(Dictionary<string, object> o, string path)
        {
            List<object> rect = AsArray(Get(o, "rect", path), path + ".rect");
            if (rect.Count != 4)
            {
                throw new LayoutFormatException(path + ".rect", "expected [x0, z0, x1, z1]");
            }

            var r = new RectXZ(
                (float)AsNumber(rect[0], path + ".rect[0]"),
                (float)AsNumber(rect[1], path + ".rect[1]"),
                (float)AsNumber(rect[2], path + ".rect[2]"),
                (float)AsNumber(rect[3], path + ".rect[3]"));

            Grants grants = Grants.None;
            if (o.TryGetValue("grants", out object grantsValue) && grantsValue != null)
            {
                Dictionary<string, object> g = AsObject(grantsValue, path + ".grants");
                Requirement requires = Requirement.None;
                if (g.TryGetValue("requires", out object requiresValue) && requiresValue != null)
                {
                    requires = ReadRequirement(requiresValue, path + ".grants.requires");
                }

                grants = new Grants(
                    GetStringList(g, "items", path + ".grants"),
                    GetStringList(g, "flags", path + ".grants"),
                    GetStringList(g, "power", path + ".grants"),
                    requires);
            }

            string surfaceFloor = string.Empty;
            string surfaceWall = string.Empty;
            if (o.TryGetValue("surface", out object surfaceValue) && surfaceValue != null)
            {
                Dictionary<string, object> surface = AsObject(surfaceValue, path + ".surface");
                surfaceFloor = GetString(surface, "floor", path + ".surface", false);
                surfaceWall = GetString(surface, "wall", path + ".surface", false);
            }

            return new RoomDefinition(
                GetString(o, "id", path),
                GetString(o, "zone", path),
                GetString(o, "name", path, false),
                GetString(o, "type", path, false),
                GetNumber(o, "floor", path),
                GetNumber(o, "height", path),
                r,
                GetString(o, "light", path, false),
                GetStringList(o, "tags", path),
                grants,
                (int)GetNumber(o, "area", path, 0),
                (float)GetNumber(o, "hum", path, -1),
                GetString(o, "audioZone", path, false),
                surfaceFloor,
                surfaceWall,
                GetString(o, "ambience", path, false));
        }

        private static ConnectionDefinition ReadConnection(Dictionary<string, object> o, string path)
        {
            string typeName = GetString(o, "type", path);
            if (!ConnectionTypes.TryParse(typeName, out ConnectionType type))
            {
                throw new LayoutFormatException(path + ".type", "unknown connection type '" + typeName + "'");
            }

            Requirement requirement = Requirement.None;
            if (o.TryGetValue("lock", out object lockValue) && lockValue != null)
            {
                requirement = ReadRequirement(lockValue, path + ".lock");
            }

            ReverseRule reverse = ReverseRule.Same;
            Requirement reverseRequirement = Requirement.None;
            if (o.TryGetValue("reverse", out object reverseValue) && reverseValue != null)
            {
                if (reverseValue is string reverseName)
                {
                    switch (reverseName)
                    {
                        case "same": reverse = ReverseRule.Same; break;
                        case "never": reverse = ReverseRule.Never; break;
                        case "after_traverse": reverse = ReverseRule.AfterTraverse; break;
                        default: throw new LayoutFormatException(path + ".reverse", "unknown reverse rule '" + reverseName + "'");
                    }
                }
                else
                {
                    reverse = ReverseRule.Custom;
                    reverseRequirement = ReadRequirement(reverseValue, path + ".reverse");
                }
            }

            return new ConnectionDefinition(
                GetString(o, "id", path),
                GetString(o, "a", path),
                GetString(o, "b", path),
                type,
                requirement,
                reverse,
                reverseRequirement,
                GetStringList(o, "tags", path));
        }

        private static SpawnDefinition ReadSpawn(Dictionary<string, object> o, string path)
        {
            bool hasPosition = false;
            float x = 0f, y = 0f, z = 0f;
            if (o.TryGetValue("position", out object positionValue) && positionValue != null)
            {
                List<object> position = AsArray(positionValue, path + ".position");
                if (position.Count != 3)
                {
                    throw new LayoutFormatException(path + ".position", "expected [x, y, z]");
                }

                x = (float)AsNumber(position[0], path + ".position[0]");
                y = (float)AsNumber(position[1], path + ".position[1]");
                z = (float)AsNumber(position[2], path + ".position[2]");
                hasPosition = true;
            }

            return new SpawnDefinition(
                GetString(o, "id", path),
                GetString(o, "room", path),
                ParseSpawnKind(GetString(o, "kind", path), path),
                GetString(o, "archetype", path, false),
                hasPosition,
                x,
                y,
                z,
                (float)GetNumber(o, "yaw", path, 0),
                GetString(o, "route", path, false));
        }

        private static PatrolRouteDefinition ReadRoute(Dictionary<string, object> o, string path)
        {
            List<object> list = AsArray(Get(o, "points", path), path + ".points");
            var points = new WorldPoint[list.Count];
            for (int i = 0; i < list.Count; i++)
            {
                string p = path + ".points[" + i + "]";
                List<object> xyz = AsArray(list[i], p);
                if (xyz.Count != 3)
                {
                    throw new LayoutFormatException(p, "expected [x, y, z]");
                }

                points[i] = new WorldPoint((float)AsNumber(xyz[0], p), (float)AsNumber(xyz[1], p), (float)AsNumber(xyz[2], p));
            }

            bool loop = o.TryGetValue("loop", out object loopValue) && loopValue is bool b && b;
            return new PatrolRouteDefinition(GetString(o, "id", path), GetString(o, "zone", path), loop, points);
        }

        private static Requirement ReadRequirement(object value, string path)
        {
            Dictionary<string, object> o = AsObject(value, path);
            return new Requirement(GetStringList(o, "items", path), GetStringList(o, "flags", path), GetStringList(o, "power", path));
        }

        private static SpawnKind ParseSpawnKind(string value, string path)
        {
            switch (value)
            {
                case "player": return SpawnKind.Player;
                case "checkpoint": return SpawnKind.Checkpoint;
                case "enemy": return SpawnKind.Enemy;
                case "benchmark": return SpawnKind.Benchmark;
                default: throw new LayoutFormatException(path + ".kind", "unknown spawn kind '" + value + "'");
            }
        }

        private static TriggerKind ParseTriggerKind(string value, string path)
        {
            switch (value)
            {
                case "story": return TriggerKind.Story;
                case "scare": return TriggerKind.Scare;
                case "tension": return TriggerKind.Tension;
                case "ambience": return TriggerKind.Ambience;
                default: throw new LayoutFormatException(path + ".kind", "unknown trigger kind '" + value + "'");
            }
        }

        private static void ForEachObject(Dictionary<string, object> root, string key, Action<Dictionary<string, object>, string> read)
        {
            if (!root.TryGetValue(key, out object value) || value == null)
            {
                return;
            }

            List<object> list = AsArray(value, "$." + key);
            for (int i = 0; i < list.Count; i++)
            {
                string path = key + "[" + i + "]";
                read(AsObject(list[i], path), path);
            }
        }

        private static object Get(Dictionary<string, object> o, string key, string path)
        {
            if (!o.TryGetValue(key, out object value) || value == null)
            {
                throw new LayoutFormatException(path + "." + key, "missing");
            }

            return value;
        }

        private static string GetString(Dictionary<string, object> o, string key, string path, bool required = true)
        {
            if (!o.TryGetValue(key, out object value) || value == null)
            {
                if (required)
                {
                    throw new LayoutFormatException(path + "." + key, "missing");
                }

                return string.Empty;
            }

            if (value is string s)
            {
                return s;
            }

            throw new LayoutFormatException(path + "." + key, "expected string");
        }

        private static float GetNumber(Dictionary<string, object> o, string key, string path) => (float)AsNumber(Get(o, key, path), path + "." + key);

        private static double GetNumber(Dictionary<string, object> o, string key, string path, double fallback) =>
            o.TryGetValue(key, out object value) && value != null ? AsNumber(value, path + "." + key) : fallback;

        private static bool GetBool(Dictionary<string, object> o, string key, string path)
        {
            object value = Get(o, key, path);
            if (value is bool b)
            {
                return b;
            }

            throw new LayoutFormatException(path + "." + key, "expected bool");
        }

        private static IReadOnlyList<string> GetStringList(Dictionary<string, object> o, string key, string path)
        {
            if (!o.TryGetValue(key, out object value) || value == null)
            {
                return Array.Empty<string>();
            }

            List<object> list = AsArray(value, path + "." + key);
            var result = new string[list.Count];
            for (int i = 0; i < list.Count; i++)
            {
                result[i] = list[i] as string ?? throw new LayoutFormatException(path + "." + key + "[" + i + "]", "expected string");
            }

            return result;
        }

        private static Dictionary<string, object> AsObject(object value, string path) =>
            value as Dictionary<string, object> ?? throw new LayoutFormatException(path, "expected object");

        private static List<object> AsArray(object value, string path) =>
            value as List<object> ?? throw new LayoutFormatException(path, "expected array");

        private static double AsNumber(object value, string path) =>
            value is double d ? d : throw new LayoutFormatException(path, "expected number");
    }
}
