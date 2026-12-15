using System;
using System.Collections.Generic;
using System.Linq;
using HollowBelow.Contracts.Ids;
using HollowBelow.Contracts.World;
using HollowBelow.Core.Events;
using HollowBelow.World.Domain;
using HollowBelow.Core.Save;
using HollowBelow.World.Hum;
using HollowBelow.World.Power;
using HollowBelow.World.Triggers;
using HollowBelow.World.Streaming;
using NUnit.Framework;

namespace HollowBelow.World.Tests
{
    public sealed class LevelStreamingServiceTests
    {
        private EventBus _bus;
        private FakeSceneLoader _loader;
        private List<ZoneStateChanged> _zoneEvents;
        private List<PlayerRoomChanged> _roomEvents;
        private LevelStreamingService _service;

        [SetUp]
        public void SetUp()
        {
            _bus = new EventBus();
            _loader = new FakeSceneLoader();
            _zoneEvents = new List<ZoneStateChanged>();
            _roomEvents = new List<PlayerRoomChanged>();
            _bus.Subscribe<ZoneStateChanged>(e => _zoneEvents.Add(e));
            _bus.Subscribe<PlayerRoomChanged>(e => _roomEvents.Add(e));
            _service = new LevelStreamingService(LayoutTestUtility.LoadShippedLayout(), _bus, _loader, StreamingBudget.MacBookNeo, null);
        }

        [Test]
        public void ActivatingAZone_LoadsItsScenesAndNeighbours_ThenPublishesActive()
        {
            _service.RequestActivateZone("zone.z2_level1");
            Assert.That(_service.IsBusy, Is.True);

            _loader.CompleteAll();

            Assert.That(_service.IsBusy, Is.False);
            Assert.That(_service.ActiveZoneId, Is.EqualTo("zone.z2_level1"));
            Assert.That(_service.GetZoneState("zone.z2_level1"), Is.EqualTo(ZoneState.Active));
            Assert.That(_loader.Loaded, Does.Contain("Z2_Level1"));
            Assert.That(_loader.Loaded.Count, Is.EqualTo(3), "active zone + 2 neighbours (max. 3 resident zones)");
            Assert.That(_zoneEvents[_zoneEvents.Count - 1].State, Is.EqualTo(ZoneState.Active));
        }

        [Test]
        public void ScenesAreLoadedOneAtATime()
        {
            _service.RequestActivateZone("zone.z3_clinical");
            Assert.That(_loader.PendingCount, Is.EqualTo(1));
            _loader.CompleteNext();
            Assert.That(_loader.PendingCount, Is.EqualTo(1));
        }

        [Test]
        public void MissingArtScene_FallsBackToGreybox()
        {
            _loader.Missing.Add("Z3_Clinical");
            _service.RequestActivateZone("zone.z3_clinical");
            _loader.CompleteAll();
            Assert.That(_loader.Loaded, Does.Contain("GB_Z3_Clinical"));
            Assert.That(_loader.Loaded, Does.Not.Contain("Z3_Clinical"));
        }

        [Test]
        public void WalkingIntoANeighbourZone_SwitchesActiveWithoutReloading()
        {
            _service.UpdatePlayerPosition(25f, -539f, 20f); // corridor A, east end
            _loader.CompleteAll();
            Assert.That(_service.GetZoneState("zone.z3_clinical"), Is.EqualTo(ZoneState.Loaded), "clinic is preloaded");

            _service.UpdatePlayerPosition(40f, -559f, 35f); // clinic airlock
            _loader.CompleteAll();

            Assert.That(_service.ActiveZoneId, Is.EqualTo("zone.z3_clinical"));
            Assert.That(_service.GetZoneState("zone.z2_level1"), Is.EqualTo(ZoneState.Loaded));
            Assert.That(_roomEvents[_roomEvents.Count - 1].RoomId, Is.EqualTo("room.z3_airlock"));
            Assert.That(_roomEvents[_roomEvents.Count - 1].PreviousRoomId, Is.EqualTo("room.z2_corridor_a"));
            Assert.That(_loader.Loaded, Does.Not.Contain("Z1_Headframe"), "the surface is unloaded on level -2");
            Assert.That(_loader.Loaded, Does.Contain("Z4_SignalLab"), "next level is preloaded");
        }

        [Test]
        public void ResidentZones_StayWithinBudget()
        {
            foreach (RoomDefinition room in LayoutTestUtility.LoadShippedLayout().Rooms)
            {
                _service.UpdatePlayerPosition(room.Rect.CenterX, room.Floor + 1f, room.Rect.CenterZ);
                _loader.CompleteAll();
                int resident = 0;
                foreach (ZoneDefinition zone in LayoutTestUtility.LoadShippedLayout().Zones)
                {
                    resident += _service.GetZoneState(zone.Id) == ZoneState.Unloaded ? 0 : 1;
                }

                Assert.That(resident, Is.LessThanOrEqualTo(StreamingBudget.MacBookNeo.MaxLoadedZones), room.Id);
                Assert.That(_service.ActiveZoneId, Is.EqualTo(room.ZoneId), room.Id);
            }
        }

        private sealed class FakeSceneLoader : ISceneLoader
        {
            private readonly Queue<Action> _pending = new Queue<Action>();

            public readonly HashSet<string> Loaded = new HashSet<string>();
            public readonly HashSet<string> Missing = new HashSet<string>();

            public int PendingCount => _pending.Count;

            public int LoadCount { get; private set; }

            public bool CanLoad(string sceneName) => !Missing.Contains(sceneName);

            public bool IsLoaded(string sceneName) => Loaded.Contains(sceneName);

            public void LoadAdditive(string sceneName, Action onComplete)
            {
                LoadCount++;
                _pending.Enqueue(() =>
                {
                    Loaded.Add(sceneName);
                    onComplete();
                });
            }

            public void Unload(string sceneName, Action onComplete)
            {
                _pending.Enqueue(() =>
                {
                    Loaded.Remove(sceneName);
                    onComplete();
                });
            }

            public void CompleteNext() => _pending.Dequeue()();

            public void CompleteAll()
            {
                int guard = 0;
                while (_pending.Count > 0 && guard++ < 1000)
                {
                    CompleteNext();
                }
            }
        }
    }

    public sealed class PowerGridServiceTests
    {
        [Test]
        public void InitialStatesComeFromTheLayout()
        {
            var service = new PowerGridService(LayoutTestUtility.LoadShippedLayout(), new EventBus(), null);
            Assert.That(service.IsPowered("grid.lab_main"), Is.False);
            Assert.That(service.IsPowered("grid.array"), Is.True);
            Assert.That(service.IsPowered("grid.unknown"), Is.False);
        }

        [Test]
        public void SetPowered_PublishesOnlyEffectiveChanges()
        {
            var bus = new EventBus();
            var events = new List<PowerStateChanged>();
            bus.Subscribe<PowerStateChanged>(e => events.Add(e));
            var service = new PowerGridService(LayoutTestUtility.LoadShippedLayout(), bus, null);

            service.SetPowered("grid.lab_main", true);
            service.SetPowered("grid.lab_main", true);

            Assert.That(events.Count, Is.EqualTo(1));
            Assert.That(events[0].GridId, Is.EqualTo("grid.lab_main"));
            Assert.That(events[0].Powered, Is.True);
        }

        [Test]
        public void CaptureAndRestore_RoundTripAndRepublish()
        {
            var bus = new EventBus();
            var events = new List<PowerStateChanged>();
            bus.Subscribe<PowerStateChanged>(e => events.Add(e));
            var service = new PowerGridService(LayoutTestUtility.LoadShippedLayout(), bus, null);
            service.SetPowered("grid.lab_main", true);
            service.SetPowered("grid.array", false);

            var section = new SaveSection(service.SaveVersion);
            service.Capture(section);

            var restored = new PowerGridService(LayoutTestUtility.LoadShippedLayout(), bus, null);
            events.Clear();
            restored.Restore(section);

            Assert.That(restored.IsPowered("grid.lab_main"), Is.True);
            Assert.That(restored.IsPowered("grid.array"), Is.False);
            Assert.That(events.Count, Is.EqualTo(2));

            // New game: an empty section resets to the layout defaults and tells listeners.
            events.Clear();
            restored.Restore(new SaveSection(service.SaveVersion));
            Assert.That(restored.IsPowered("grid.lab_main"), Is.False);
            Assert.That(events.Count, Is.EqualTo(2));
        }
    }

    public sealed class HumFieldServiceTests
    {
        [Test]
        public void ImplementsTheContract_WithQuietRoomsAndGlobalIntensity()
        {
            var bus = new EventBus();
            var events = new List<HumIntensityChanged>();
            bus.Subscribe<HumIntensityChanged>(e => events.Add(e));
            FacilityLayout layout = LayoutTestUtility.LoadShippedLayout();
            IHumField field = new HumFieldService(layout, bus, null);

            layout.TryGetRoom("room.z3_quiet_room_1", out RoomDefinition quiet);
            var inQuiet = new UnityEngine.Vector3(quiet.Rect.CenterX, quiet.Floor + 1.6f, quiet.Rect.CenterZ);
            layout.TryGetRoom("room.z6_gallery_north", out RoomDefinition gallery);
            var inGallery = new UnityEngine.Vector3(gallery.Rect.CenterX, gallery.Floor + 1.6f, gallery.Rect.CenterZ);

            Assert.That(field.IsQuietRoom(inQuiet), Is.True);
            Assert.That(field.GetPresence(inQuiet), Is.EqualTo(0f));
            Assert.That(field.GetPresence(inGallery), Is.GreaterThan(0.5f));

            field.SetGlobalIntensity(0f);
            Assert.That(field.GetPresence(inGallery), Is.EqualTo(0f));
            Assert.That(events.Count, Is.EqualTo(1));
            Assert.That(events[0].Intensity01, Is.EqualTo(0f));
        }

        [Test]
        public void GlobalIntensity_SurvivesSaveAndLoad()
        {
            var bus = new EventBus();
            FacilityLayout layout = LayoutTestUtility.LoadShippedLayout();
            var service = new HumFieldService(layout, bus, null);
            service.SetGlobalIntensity(0.25f);
            var section = new SaveSection(service.SaveVersion);
            service.Capture(section);

            var loaded = new HumFieldService(layout, bus, null);
            var events = new List<HumIntensityChanged>();
            bus.Subscribe<HumIntensityChanged>(e => events.Add(e));
            loaded.Restore(section);

            Assert.That(loaded.GlobalIntensity01, Is.EqualTo(0.25f).Within(1e-5f));
            Assert.That(events.Count, Is.EqualTo(1), "restore always resynchronises listeners");
        }
    }

    public sealed class SurfaceAndAudioZoneContractTests
    {
        [Test]
        public void LayoutSurfaces_AreKnownSurfaceIds()
        {
            foreach (RoomDefinition room in LayoutTestUtility.LoadShippedLayout().Rooms)
            {
                Assert.That(SurfaceIds.All, Does.Contain(room.FloorSurface), room.Id);
                Assert.That(SurfaceIds.All, Does.Contain(room.WallSurface), room.Id);
            }
        }

        [Test]
        public void LayoutZones_AreTheCanonicalZoneIds()
        {
            FacilityLayout layout = LayoutTestUtility.LoadShippedLayout();
            Assert.That(ZoneIds.All, Is.EquivalentTo(layout.Zones.Select(z => z.Id)));
        }

        [Test]
        public void StreamingService_PublishesAudioZoneChanges()
        {
            var bus = new EventBus();
            var events = new List<AudioZoneChanged>();
            bus.Subscribe<AudioZoneChanged>(e => events.Add(e));
            var service = new LevelStreamingService(LayoutTestUtility.LoadShippedLayout(), bus, new NullLoader(), StreamingBudget.MacBookNeo, null);

            service.UpdatePlayerPosition(-22f, -538.4f, 10f); // canteen
            service.UpdatePlayerPosition(-27f, -538.4f, 25f); // quarters 01
            service.UpdatePlayerPosition(-21f, -538.4f, 25f); // quarters 02: same acoustic zone, no event

            Assert.That(events.Select(e => e.AudioZoneId).ToArray(), Is.EqualTo(new[] { "audiozone.z2_canteen", "audiozone.z2_quarters_room" }));
            Assert.That(events[1].PreviousAudioZoneId, Is.EqualTo("audiozone.z2_canteen"));
        }

        private sealed class NullLoader : ISceneLoader
        {
            public bool CanLoad(string sceneName) => false;

            public bool IsLoaded(string sceneName) => false;

            public void LoadAdditive(string sceneName, Action onComplete) => onComplete();

            public void Unload(string sceneName, Action onComplete) => onComplete();
        }
    }

    public sealed class WorldLayoutQueryTests
    {
        [Test]
        public void TryGetLock_ReturnsTheLayoutRequirements()
        {
            IWorldLayoutQuery query = new HollowBelow.World.Bootstrap.WorldLayoutQuery(LayoutTestUtility.LoadShippedLayout());

            Assert.That(query.TryGetLock("door.z6_descent_ramp", out var items, out var flags, out var grids), Is.True);
            Assert.That(items, Is.Empty);
            Assert.That(flags, Is.EqualTo(new[] { "flag.osei_found" }));
            Assert.That(grids, Is.EqualTo(new[] { "grid.lab_main" }));

            Assert.That(query.TryGetLock("door.z4_security_gate", out items, out _, out _), Is.True);
            Assert.That(items, Is.EqualTo(new[] { "item.keycard_inscription" }));

            Assert.That(query.TryGetLock("door.unknown", out items, out flags, out grids), Is.False);
            Assert.That(items, Is.Empty);
        }

        [Test]
        public void TryGetRoomAt_FindsRoomAndZone()
        {
            IWorldLayoutQuery query = new HollowBelow.World.Bootstrap.WorldLayoutQuery(LayoutTestUtility.LoadShippedLayout());

            Assert.That(query.TryGetRoomAt(new UnityEngine.Vector3(0f, -538.4f, 12f), out string roomId, out string zoneId), Is.True);
            Assert.That(roomId, Is.EqualTo("room.z2_reception"));
            Assert.That(zoneId, Is.EqualTo(ZoneIds.Level1));
            Assert.That(query.TryGetRoomAt(new UnityEngine.Vector3(5000f, 0f, 0f), out _, out _), Is.False);
        }
    }

    public sealed class EnemySpawnMarkerServiceTests
    {
        [Test]
        public void GetMarkers_ReturnsZoneMarkersWithContractArchetypes()
        {
            IEnemySpawnMarkers service = new HollowBelow.World.Enemies.EnemySpawnMarkerService(LayoutTestUtility.LoadShippedLayout());
            var results = new List<EnemySpawnMarker>(8);

            int count = service.GetMarkers(ZoneIds.Level1, results);

            Assert.That(count, Is.EqualTo(results.Count));
            Assert.That(count, Is.GreaterThanOrEqualTo(2));
            Assert.That(results.All(m => m.ArchetypeId == EnemyIds.Listener && m.ZoneId == ZoneIds.Level1), Is.True);
            Assert.That(service.GetMarkers(ZoneIds.Studio, results), Is.Zero);
            Assert.That(service.GetMarkers("zone.unknown", results), Is.Zero);
        }

        [Test]
        public void LayoutArchetypes_MatchEnemyIds()
        {
            Assert.That(HollowBelow.World.Domain.LayoutValidator.EnemyArchetypes, Is.EquivalentTo(EnemyIds.All));
        }

        [Test]
        public void GetPatrolRoute_ClosesLoopRoutes()
        {
            IEnemySpawnMarkers service = new HollowBelow.World.Enemies.EnemySpawnMarkerService(LayoutTestUtility.LoadShippedLayout());
            var points = new List<UnityEngine.Vector3>(16);

            int loop = service.GetPatrolRoute("route.z2_canteen_round", points);
            Assert.That(loop, Is.EqualTo(5), "4 waypoints + return to start");
            Assert.That(points[4].x, Is.EqualTo(points[0].x));
            Assert.That(points[4].z, Is.EqualTo(points[0].z));

            points.Clear();
            Assert.That(service.GetPatrolRoute("route.z2_corridor_a_sweep", points), Is.EqualTo(5), "back-and-forth routes are not closed");
            Assert.That(service.GetPatrolRoute("route.unknown", points), Is.Zero);
        }

        [Test]
        public void EveryRoutedMarker_HasARoute()
        {
            IEnemySpawnMarkers service = new HollowBelow.World.Enemies.EnemySpawnMarkerService(LayoutTestUtility.LoadShippedLayout());
            var markers = new List<EnemySpawnMarker>();
            foreach (string zone in ZoneIds.All)
            {
                service.GetMarkers(zone, markers);
            }

            var points = new List<UnityEngine.Vector3>();
            foreach (EnemySpawnMarker marker in markers.Where(m => m.PatrolRouteId.Length > 0))
            {
                points.Clear();
                Assert.That(service.GetPatrolRoute(marker.PatrolRouteId, points), Is.GreaterThanOrEqualTo(2), marker.MarkerId);
            }
        }
    }

    public sealed class TriggerMemoryTests
    {
        [Test]
        public void FiredTriggers_SurviveSaveAndLoad()
        {
            var memory = new TriggerMemory(null);
            memory.MarkFired("trigger.l1_canteen_listener");
            var section = new SaveSection(memory.SaveVersion);
            memory.Capture(section);

            var loaded = new TriggerMemory(null);
            loaded.Restore(section);

            Assert.That(loaded.HasFired("trigger.l1_canteen_listener"), Is.True);
            Assert.That(loaded.HasFired("trigger.l1_reception"), Is.False);
        }
    }
}
