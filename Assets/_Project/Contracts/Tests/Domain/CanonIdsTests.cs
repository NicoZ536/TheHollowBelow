using System.Collections.Generic;
using HollowBelow.Contracts.Coupling;
using HollowBelow.Contracts.Flow;
using HollowBelow.Contracts.Perception;
using HollowBelow.Contracts.Puzzles;
using HollowBelow.Contracts.Story;
using HollowBelow.Contracts.Ids;
using HollowBelow.Contracts.Testing;
using HollowBelow.Contracts.World;
using HollowBelow.Core.Events;
using HollowBelow.Core.Ids;
using NUnit.Framework;
using UnityEngine;

namespace HollowBelow.Contracts.Tests
{
    public class CanonIdsTests
    {
        private static void AssertValidUnique(IReadOnlyList<string> ids, string category)
        {
            var seen = new HashSet<string>();
            foreach (string id in ids)
            {
                Assert.That(StableIds.IsValid(id), Is.True, id);
                Assert.That(StableIds.GetCategory(id), Is.EqualTo(category), id);
                Assert.That(seen.Add(id), Is.True, "duplicate " + id);
            }
        }

        [Test]
        public void AllCanonIds_AreValidUniqueAndCategorized()
        {
            AssertValidUnique(ZoneIds.All, "zone");
            AssertValidUnique(ChapterIds.All, "chapter");
            AssertValidUnique(EnemyIds.All, "enemy");
            AssertValidUnique(SurfaceIds.All, "surface");
            Assert.That(ZoneIds.All.Count, Is.EqualTo(8));
            Assert.That(EnemyIds.All.Count, Is.EqualTo(3));
        }

        [TestCase("PM_Metal_Grate", "surface.metal_grate")]
        [TestCase("PM_Salt", "surface.salt")]
        [TestCase("PM_Shielded_Wall (Instance)", "surface.shielded_wall")]
        [TestCase("PM_Unknown", "surface.concrete")]
        [TestCase("Default", "surface.concrete")]
        [TestCase(null, "surface.concrete")]
        public void Surface_FromPhysicsMaterialName(string name, string expected)
        {
            Assert.That(SurfaceIds.FromPhysicsMaterialName(name), Is.EqualTo(expected));
        }

        [Test]
        public void Thresholds_AreOrdered()
        {
            Assert.That(CouplingThresholds.PhantomsBegin, Is.LessThan(CouplingThresholds.LabelsUnreliable));
            Assert.That(CouplingThresholds.LabelsUnreliable, Is.LessThan(CouplingThresholds.ChoirPerceivesPlayer));
            Assert.That(CouplingThresholds.ChoirPerceivesPlayer, Is.LessThan(1f));
        }

        [Test]
        public void FakeCoupling_RespectsFloor_AndPublishes()
        {
            var bus = new EventBus();
            var events = new List<CouplingChanged>();
            bus.Subscribe<CouplingChanged>(events.Add);
            var coupling = new FakeCouplingState(bus);

            coupling.SetStoryFloor(0.3f);
            coupling.Set(0.1f, dampened: true);

            Assert.That(coupling.Coupling01, Is.EqualTo(0.3f));
            Assert.That(events.Count, Is.EqualTo(1));
            Assert.That(events[0].IsDampened, Is.True);
        }

        [Test]
        public void FakeHumField_QuietRoomsAndGlobalIntensity()
        {
            var bus = new EventBus();
            int changes = 0;
            bus.Subscribe<HumIntensityChanged>(_ => changes++);
            var hum = new FakeHumField(bus, 0.8f);
            var room = new Vector3(1f, 0f, 1f);
            hum.AddQuietRoom(room);

            Assert.That(hum.GetPresence(room), Is.EqualTo(0f));
            Assert.That(hum.GetPresence(new Vector3(5f, 0f, 5f)), Is.EqualTo(0.8f).Within(1e-6f));
            hum.SetGlobalIntensity(0f);
            hum.SetGlobalIntensity(0f);
            Assert.That(hum.GetPresence(new Vector3(5f, 0f, 5f)), Is.EqualTo(0f));
            Assert.That(changes, Is.EqualTo(1));
        }
    
        [Test]
        public void SaveSlots_AreValidStableIds()
        {
            Assert.That(StableIds.IsValid(SaveSlots.Autosave), Is.True);
            Assert.That(StableIds.IsValid(SaveSlots.Checkpoint), Is.True);
            Assert.That(SaveSlots.Manual(1), Is.EqualTo("slot_1"));
            Assert.That(StableIds.IsValid(SaveSlots.Manual(SaveSlots.ManualSlotCount)), Is.True);
            Assert.Throws<System.ArgumentOutOfRangeException>(() => SaveSlots.Manual(0));
        }

        [Test]
        public void FakePuzzles_PublishesSolvedOnce()
        {
            var bus = new EventBus();
            int solvedEvents = 0;
            bus.Subscribe<PuzzleSolved>(_ => solvedEvents++);
            var puzzles = new FakePuzzles(bus);
            puzzles.Add("puzzle.z4_patchbay");

            puzzles.Solve("puzzle.z4_patchbay");
            puzzles.Solve("puzzle.z4_patchbay");

            Assert.That(puzzles.IsSolved("puzzle.z4_patchbay"), Is.True);
            Assert.That(puzzles.IsKnown("puzzle.unknown"), Is.False);
            Assert.That(solvedEvents, Is.EqualTo(1));
        }
    
        [Test]
        public void BehaviourStates_KeepStableValues()
        {
            Assert.That((int)EnemyBehaviourState.Disabled, Is.EqualTo(8));
            Assert.That((int)EnemyBehaviourState.Listen, Is.EqualTo(9));
            var e = new TensionPhaseChanged(TensionPhase.Calm, TensionPhase.Peak, 1.5f);
            Assert.That(e.Intensity01, Is.EqualTo(1f));
        }
    
        [Test]
        public void FakeWorldLayout_ReturnsLocks()
        {
            var layout = new FakeWorldLayout();
            layout.AddLock("door.z3_quiet_room_2", items: new[] { "item.keycard_clinical" }, grids: new[] { "grid.z3_main" });

            Assert.That(layout.TryGetLock("door.z3_quiet_room_2", out var items, out var flags, out var grids), Is.True);
            Assert.That(items, Is.EqualTo(new[] { "item.keycard_clinical" }));
            Assert.That(flags, Is.Empty);
            Assert.That(grids, Is.EqualTo(new[] { "grid.z3_main" }));
            Assert.That(layout.TryGetLock("door.unknown", out _, out _, out _), Is.False);
        }
    
        [Test]
        public void ContentAndAnalysisEvents_NormalizeInput()
        {
            var view = new ContentViewRequested(null, ContentKind.Recording, null);
            Assert.That(view.ContentId, Is.Empty);
            Assert.That(view.SourceItemId, Is.Empty);
            var analysis = new AudioAnalysisChanged("puzzle.z4_tape", "vo.osei_01", 0.5f, AudioFilterBand.Notch, true, 2f);
            Assert.That(analysis.Clarity01, Is.EqualTo(1f));
        }
    
        [Test]
        public void FakeEnemySpawnMarkers_FiltersByZone()
        {
            var markers = new FakeEnemySpawnMarkers();
            markers.Add(new EnemySpawnMarker("spawn.z2_listener_1", EnemyIds.Listener, ZoneIds.Level1, new Vector3(1f, 0f, 2f), Quaternion.identity, "route.z2_canteen"));
            markers.Add(new EnemySpawnMarker("spawn.z3_watcher_1", EnemyIds.Watcher, ZoneIds.Clinical, new Vector3(0f, 0f, 0f), Quaternion.identity, null));
            markers.AddRoute("route.z2_canteen", new Vector3(0f, 0f, 0f), new Vector3(5f, 0f, 0f));
            var found = new List<EnemySpawnMarker>();
            var route = new List<Vector3>();

            Assert.That(markers.GetMarkers(ZoneIds.Level1, found), Is.EqualTo(1));
            Assert.That(found[0].ArchetypeId, Is.EqualTo(EnemyIds.Listener));
            Assert.That(markers.GetPatrolRoute(found[0].PatrolRouteId, route), Is.EqualTo(2));
            Assert.That(markers.GetPatrolRoute("route.unknown", route), Is.EqualTo(0));
        }
    
        [Test]
        public void GameLayers_AreUserLayers_AndMatrixFollowsArchitecture()
        {
            var seen = new HashSet<int>();
            foreach (var layer in GameLayers.All)
            {
                Assert.That(layer.Key, Is.InRange(8, 31), layer.Value);
                Assert.That(seen.Add(layer.Key), Is.True);
            }

            Assert.That(GameLayers.ShouldCollide(GameLayers.Trigger, GameLayers.Player), Is.True);
            Assert.That(GameLayers.ShouldCollide(GameLayers.Enemy, GameLayers.Trigger), Is.True);
            Assert.That(GameLayers.ShouldCollide(GameLayers.Trigger, GameLayers.WorldStatic), Is.False);
            Assert.That(GameLayers.ShouldCollide(GameLayers.Trigger, GameLayers.Trigger), Is.False);
            Assert.That(GameLayers.ShouldCollide(GameLayers.FirstPersonView, GameLayers.Player), Is.False);
            Assert.That(GameLayers.ShouldCollide(GameLayers.Player, GameLayers.WorldStatic), Is.True);
            Assert.That(GameLayers.ShouldCollide(0, GameLayers.Trigger), Is.False);
        }
    }
}
