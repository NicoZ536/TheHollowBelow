using System;
using System.IO;
using HollowBelow.World.Domain;

namespace HollowBelow.World.Tests
{
    /// <summary>Locates and loads the shipped facility layout; builds small synthetic layouts for focused tests.</summary>
    public static class LayoutTestUtility
    {
        public const string RelativeLayoutPath = "Assets/_Project/World/Resources/World/FacilityLayout.json";

        private static FacilityLayout _cached;

        public static FacilityLayout LoadShippedLayout()
        {
            if (_cached == null)
            {
                _cached = FacilityLayoutReader.Parse(File.ReadAllText(FindLayoutFile()));
            }

            return _cached;
        }

        /// <summary>
        /// Searches upwards from HOLLOWBELOW_PROJECT_ROOT (optional, for out-of-Unity runners), the working directory
        /// (Unity: project root) and the test assembly directory.
        /// </summary>
        public static string FindLayoutFile()
        {
            string configuredRoot = Environment.GetEnvironmentVariable("HOLLOWBELOW_PROJECT_ROOT");
            foreach (string start in new[] { configuredRoot, Environment.CurrentDirectory, AppContext.BaseDirectory })
            {
                if (string.IsNullOrEmpty(start))
                {
                    continue;
                }

                DirectoryInfo directory = new DirectoryInfo(start);
                while (directory != null)
                {
                    string candidate = Path.Combine(directory.FullName, RelativeLayoutPath);
                    if (File.Exists(candidate))
                    {
                        return candidate;
                    }

                    directory = directory.Parent;
                }
            }

            throw new FileNotFoundException("Could not locate " + RelativeLayoutPath);
        }

        /// <summary>
        /// Wraps rooms/connections JSON fragments into a minimal schema-1 document. Zone "zone.t" and grid "grid.t" (unpowered) exist.
        /// </summary>
        public static FacilityLayout Build(string rooms, string connections, string start = "room.a", string goal = "room.c", string spawns = null, string routes = null)
        {
            string json =
                "{ \"schema\": 1, \"startRoom\": \"" + start + "\", \"goalRoom\": \"" + goal + "\"," +
                " \"zones\": [ { \"id\": \"zone.t\", \"name\": \"T\", \"scenePrefix\": \"T\", \"grid\": \"grid.t\", \"memoryBudgetMB\": 100 } ]," +
                " \"powerGrids\": [ { \"id\": \"grid.t\", \"initiallyPowered\": false } ]," +
                " \"rooms\": [" + rooms + "]," +
                " \"connections\": [" + connections + "]," +
                " \"spawns\": [" + (spawns ?? "{ \"id\": \"spawn.start\", \"room\": \"" + start + "\", \"kind\": \"player\" }") + "]," +
                " \"routes\": [" + (routes ?? string.Empty) + "]" +
                "}";
            return FacilityLayoutReader.Parse(json);
        }

        /// <summary>Room JSON on the ground floor (height 3).</summary>
        public static string Room(string id, float x0, float z0, float x1, float z1, string extra = "", string zone = "zone.t", float floor = 0f, float height = 3f) =>
            "{ \"id\": \"" + id + "\", \"zone\": \"" + zone + "\", \"floor\": " + F(floor) + ", \"height\": " + F(height) +
            ", \"rect\": [" + F(x0) + ", " + F(z0) + ", " + F(x1) + ", " + F(z1) + "]" + (extra.Length > 0 ? ", " + extra : string.Empty) + " }";

        private static string F(float value) => value.ToString(System.Globalization.CultureInfo.InvariantCulture);

        public static string Door(string id, string a, string b, string extra = "", string type = "door") =>
            "{ \"id\": \"" + id + "\", \"a\": \"" + a + "\", \"b\": \"" + b + "\", \"type\": \"" + type + "\"" + (extra.Length > 0 ? ", " + extra : string.Empty) + " }";
    }
}
