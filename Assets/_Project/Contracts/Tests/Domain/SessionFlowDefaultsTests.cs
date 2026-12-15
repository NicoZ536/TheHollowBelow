using System.Collections.Generic;
using System.IO;
using HollowBelow.Contracts.Flow;
using HollowBelow.Contracts.Ids;
using HollowBelow.Core.Serialization;
using NUnit.Framework;

namespace HollowBelow.Contracts.Tests
{
    /// <summary>Guards the cross-session dependency on world-environment's spawn ids (FacilityLayout.json).</summary>
    public class SessionFlowDefaultsTests
    {
        private const string LayoutRelativePath = "Assets/_Project/World/Resources/World/FacilityLayout.json";

        private static string FindLayout()
        {
            foreach (string start in new[] { TestContext.CurrentContext.TestDirectory, Directory.GetCurrentDirectory() })
            {
                var dir = new DirectoryInfo(start);
                while (dir != null)
                {
                    string candidate = Path.Combine(dir.FullName, LayoutRelativePath);
                    if (File.Exists(candidate))
                    {
                        return candidate;
                    }

                    dir = dir.Parent;
                }
            }

            return null;
        }

        [Test]
        public void EveryZone_HasAFallbackSpawn()
        {
            foreach (string zone in ZoneIds.All)
            {
                Assert.That(SessionFlowDefaults.FallbackSpawns.ContainsKey(zone), Is.True, zone);
            }

            Assert.That(SessionFlowDefaults.FallbackSpawnFor("zone.unknown"), Is.EqualTo(SessionFlowDefaults.NewGameSpawnId));
        }

        [Test]
        public void FallbackSpawns_ExistInFacilityLayout()
        {
            string path = FindLayout();
            if (path == null)
            {
                Assert.Ignore("FacilityLayout.json not found from the test directory.");
            }

            var root = (Dictionary<string, object>)MiniJson.Parse(File.ReadAllText(path));
            var ids = new HashSet<string>();
            foreach (object raw in (List<object>)root["spawns"])
            {
                ids.Add((string)((Dictionary<string, object>)raw)["id"]);
            }

            foreach (KeyValuePair<string, string> pair in SessionFlowDefaults.FallbackSpawns)
            {
                Assert.That(ids.Contains(pair.Value), Is.True, pair.Key + " → " + pair.Value + " missing in FacilityLayout.json");
            }
        }
    }
}
