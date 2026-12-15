using System.Collections.Generic;
using System.Linq;
using HollowBelow.World.Domain;
using NUnit.Framework;

namespace HollowBelow.World.Tests
{
    /// <summary>Checks the shipped FacilityLayout.json: it is the contract for blockouts, streaming, doors and story triggers.</summary>
    public sealed class FacilityLayoutTests
    {
        [Test]
        public void ShippedLayout_HasNoValidationErrors()
        {
            FacilityLayout layout = LayoutTestUtility.LoadShippedLayout();
            List<LayoutIssue> issues = LayoutValidator.Validate(layout);
            List<LayoutIssue> errors = issues.Where(i => i.Severity == LayoutIssueSeverity.Error).ToList();
            Assert.That(errors, Is.Empty, string.Join("\n", errors));
        }

        [Test]
        public void ShippedLayout_HasNoWarnings()
        {
            List<LayoutIssue> issues = LayoutValidator.Validate(LayoutTestUtility.LoadShippedLayout());
            Assert.That(issues, Is.Empty, string.Join("\n", issues));
        }

        [Test]
        public void ShippedLayout_CoversAllTwelveDesignAreas()
        {
            FacilityLayout layout = LayoutTestUtility.LoadShippedLayout();
            int[] areas = layout.Rooms.Select(r => r.Area).Where(a => a > 0).Distinct().OrderBy(a => a).ToArray();
            Assert.That(areas, Is.EqualTo(Enumerable.Range(1, 12).ToArray()));
        }

        [Test]
        public void ShippedLayout_UsesTheCanonicalZoneIds()
        {
            string[] canonical =
            {
                "zone.z0_studio", "zone.z1_headframe", "zone.z2_level1", "zone.z3_clinical",
                "zone.z4_signal_lab", "zone.z5_memory", "zone.z6_galleries", "zone.z7_choir"
            };
            Assert.That(LayoutTestUtility.LoadShippedLayout().Zones.Select(z => z.Id).ToArray(), Is.EqualTo(canonical));
        }

        [Test]
        public void ShippedLayout_EveryRoomIsReachableInAPlaythrough()
        {
            FacilityLayout layout = LayoutTestUtility.LoadShippedLayout();
            ProgressionResult result = ProgressionSolver.Solve(layout);
            Assert.That(result.GoalReached, Is.True);
            string[] unreachable = layout.Rooms.Select(r => r.Id).Where(id => !result.ReachableRooms.Contains(id)).ToArray();
            Assert.That(unreachable, Is.Empty);
        }

        [Test]
        public void ShippedLayout_CriticalPathDependenciesHold()
        {
            ProgressionResult result = ProgressionSolver.Solve(LayoutTestUtility.LoadShippedLayout());
            var waveOf = new Dictionary<string, int>();
            foreach (ProgressionStep step in result.Steps)
            {
                foreach (string id in step.Acquired)
                {
                    waveOf[id] = step.Wave;
                }
            }

            // (earlier, later): "later" is gated by "earlier" (a later solver wave). Grants that are only spatially
            // ordered but not lock-gated share a wave. Order = LEVEL_NARRATIVE_BEATS (story-audio).
            string[,] dependencies =
            {
                { "flag.message_analyzed", "flag.house_rules_read" },
                { "flag.house_rules_read", "flag.reception_terminal_unlocked" },
                { "flag.reception_terminal_unlocked", "flag.radio_lotte_contact" },
                { "flag.canteen_listener_survived", "flag.radio_lotte_contact" },
                { "flag.radio_lotte_contact", "flag.lotte_met" },
                { "flag.lotte_met", "flag.vox_source_revealed" },
                { "flag.lotte_met", "item.keycard_inscription" },
                { "item.keycard_inscription", "flag.k7_recall_complete" },
                { "flag.vox_source_revealed", "flag.k7_recall_complete" },
                { "flag.k7_recall_complete", "flag.osei_found" },
                { "flag.k7_recall_complete", "grid.lab_main" }
            };

            for (int i = 0; i < dependencies.GetLength(0); i++)
            {
                string earlier = dependencies[i, 0];
                string later = dependencies[i, 1];
                Assert.That(waveOf.ContainsKey(earlier), Is.True, earlier + " never acquired");
                Assert.That(waveOf.ContainsKey(later), Is.True, later + " never acquired");
                Assert.That(waveOf[later], Is.GreaterThan(waveOf[earlier]), later + " is available before " + earlier + " (sequence break)");
            }
        }

        [Test]
        public void ShippedLayout_SubstationAndArrayBreakerCanBeDoneInEitherOrder()
        {
            ProgressionResult result = ProgressionSolver.Solve(LayoutTestUtility.LoadShippedLayout());
            ProgressionStep power = result.Steps.First(s => s.Acquired.Contains("grid.lab_main"));
            ProgressionStep osei = result.Steps.First(s => s.Acquired.Contains("flag.osei_found"));
            Assert.That(power.Wave, Is.EqualTo(osei.Wave), "both open with the arrival on level -4");
        }

        [Test]
        public void ShippedLayout_EveryZoneHasTwoEntrancesExceptEndpoints()
        {
            FacilityLayout layout = LayoutTestUtility.LoadShippedLayout();
            var graph = new ZoneGraph(layout);
            var endpoints = new HashSet<string> { "zone.z0_studio", "zone.z7_choir" };
            foreach (ZoneDefinition zone in layout.Zones)
            {
                if (endpoints.Contains(zone.Id))
                {
                    continue;
                }

                Assert.That(graph.GetLinks(zone.Id).Count, Is.GreaterThanOrEqualTo(2), zone.Id + " needs an alternative route or shortcut");
            }
        }

        [Test]
        public void ShippedLayout_EveryZoneHasASavePoint()
        {
            FacilityLayout layout = LayoutTestUtility.LoadShippedLayout();
            foreach (ZoneDefinition zone in layout.Zones.Where(z => z.Id != "zone.z5_memory"))
            {
                Assert.That(layout.GetRoomsInZone(zone.Id).Any(r => r.HasTag("save_point")), Is.True, zone.Id);
            }
        }

        [Test]
        public void ShippedLayout_TriggerIdsFollowTheStoryLevelKeys()
        {
            // LEVEL_NARRATIVE_BEATS uses trg_<level>_<name>; stable ids are trigger.<level>_<name>.
            var keys = new Dictionary<string, string[]>
            {
                { "zone.z0_studio", new[] { "studio" } },
                { "zone.z1_headframe", new[] { "surface", "lift" } },
                { "zone.z2_level1", new[] { "l1", "lift" } },
                { "zone.z3_clinical", new[] { "l2" } },
                { "zone.z4_signal_lab", new[] { "l3" } },
                { "zone.z5_memory", new[] { "mem" } },
                { "zone.z6_galleries", new[] { "l4" } },
                { "zone.z7_choir", new[] { "l5" } }
            };
            FacilityLayout layout = LayoutTestUtility.LoadShippedLayout();
            foreach (TriggerDefinition trigger in layout.Triggers)
            {
                Assert.That(layout.TryGetRoom(trigger.RoomId, out RoomDefinition room), Is.True);
                string key = trigger.Id.Substring("trigger.".Length).Split('_')[0];
                Assert.That(keys[room.ZoneId], Does.Contain(key), trigger.Id + " in " + room.ZoneId);
            }
        }

        [Test]
        public void TryFindRoomAt_ResolvesStackedRoomsToTheUpperFloor()
        {
            FacilityLayout layout = LayoutTestUtility.LoadShippedLayout();

            Assert.That(layout.TryFindRoomAt(0f, -539f, 12f, out RoomDefinition reception), Is.True);
            Assert.That(reception.Id, Is.EqualTo("room.z2_reception"));

            // The stair shaft spans -560..-537; its lower part must resolve to the shaft, not to level -2 rooms.
            Assert.That(layout.TryFindRoomAt(32f, -559.5f, 30f, out RoomDefinition stair), Is.True);
            Assert.That(stair.Id, Is.EqualTo("room.z2_stairwell"));

            Assert.That(layout.TryFindRoomAt(500f, 0f, 500f, out _), Is.False);
        }
    }
}
