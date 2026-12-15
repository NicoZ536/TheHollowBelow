using System;
using System.Collections.Generic;
using HollowBelow.Contracts.World;
using HollowBelow.Core.Events;
using HollowBelow.World.Domain;
using HollowBelow.Core.Save;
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
