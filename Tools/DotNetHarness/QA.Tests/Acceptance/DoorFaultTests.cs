// QA fault-case tests for locked doors (Owner: qa-integration). Black-box against HollowBelow.Gameplay.Doors.
// Project brief: "Was passiert, wenn eine Tür keinen gültigen Schlüssel besitzt?"
using System.Collections.Generic;
using HollowBelow.Core.Events;
using HollowBelow.Gameplay;
using HollowBelow.Gameplay.Doors;
using NUnit.Framework;

namespace HollowBelow.QA.Tests.Acceptance
{
    public class DoorFaultTests
    {
        private sealed class Items : IItemStore
        {
            public readonly Dictionary<string, int> Counts = new Dictionary<string, int>();
            public bool HasItem(string itemId) => itemId != null && Counts.TryGetValue(itemId, out var c) && c > 0;
            public int GetCount(string itemId) => itemId != null && Counts.TryGetValue(itemId, out var c) ? c : 0;
            public bool TryAdd(string itemId, int count = 1) { Counts[itemId] = GetCount(itemId) + count; return true; }
            public bool TryRemove(string itemId, int count = 1)
            {
                if (GetCount(itemId) < count) return false;
                Counts[itemId] -= count;
                return true;
            }
        }

        private const string Keycard = "item.keycard_medical";
        private EventBus _bus;
        private Items _items;
        private readonly List<OpenableStateChanged> _changes = new List<OpenableStateChanged>();

        [SetUp]
        public void SetUp()
        {
            _bus = new EventBus();
            _items = new Items();
            _changes.Clear();
            _bus.Subscribe<OpenableStateChanged>(e => _changes.Add(e));
        }

        private OpenableModel LockedDoor(string keyId = Keycard, bool consume = false)
        {
            return new OpenableModel("door.qa_test", OpenableKind.Door, default, new OpenableConfig(), _bus, null, _items)
            {
                Lock = OpenableLock.Key,
                KeyItemId = keyId,
                ConsumeKey = consume,
            };
        }

        private static void Run(OpenableModel door, float seconds)
        {
            for (float t = 0; t < seconds; t += 0.02f) door.Tick(0.02f);
        }

        [Test]
        public void WithoutKey_DoorStaysClosedAndLocked()
        {
            var door = LockedDoor();
            var result = door.PlayerInteract(_items, quietly: false);
            Run(door, 3f);
            Assert.That(result.Result, Is.EqualTo(InteractOutcome.Blocked));
            Assert.That(door.IsOpen, Is.False);
            Assert.That(door.Openness, Is.EqualTo(0f));
            Assert.That(door.Lock, Is.EqualTo(OpenableLock.Key), "a failed attempt must not unlock the door");
            Assert.That(_changes, Is.Empty, "no open event without a key");
            Assert.That(result.NoiseRadius, Is.GreaterThan(0f), "rattling a locked door is audible to enemies");
        }

        [Test]
        public void WrongKey_IsRejected()
        {
            _items.TryAdd("item.keycard_security");
            var door = LockedDoor();
            Assert.That(door.PlayerInteract(_items, false).Result, Is.EqualTo(InteractOutcome.Blocked));
            Assert.That(_items.GetCount("item.keycard_security"), Is.EqualTo(1), "a wrong key must not be consumed");
        }

        [Test]
        public void MisconfiguredDoorWithoutKeyId_NeverOpensForThePlayer()
        {
            _items.TryAdd(Keycard);
            var door = LockedDoor(keyId: "");
            Assert.That(door.PlayerInteract(_items, false).Result, Is.EqualTo(InteractOutcome.Blocked));
            Assert.That(door.IsOpen, Is.False);
        }

        [Test]
        public void NoInventoryAvailable_IsBlockedNotAnException()
        {
            var door = LockedDoor();
            OpenableActionResult result = default;
            Assert.DoesNotThrow(() => result = door.PlayerInteract(null, false));
            Assert.That(result.Result, Is.EqualTo(InteractOutcome.Blocked));
        }

        [Test]
        public void ValidConsumableKey_OpensOnceAndIsUsedUpOnce()
        {
            _items.TryAdd(Keycard);
            var door = LockedDoor(consume: true);
            Assert.That(door.PlayerInteract(_items, false).Result, Is.EqualTo(InteractOutcome.Success));
            Run(door, 3f);
            Assert.That(door.IsOpen, Is.True);
            Assert.That(_items.GetCount(Keycard), Is.EqualTo(0));
            door.PlayerInteract(_items, false); // close
            Run(door, 3f);
            Assert.That(door.PlayerInteract(_items, false).Result, Is.EqualTo(InteractOutcome.Success),
                "once unlocked, the door must not ask for the consumed key again");
        }

        [Test]
        public void UnlockedStateSurvivesSaveAndLoad()
        {
            _items.TryAdd(Keycard);
            var door = LockedDoor();
            door.PlayerInteract(_items, false);
            var storage = new HollowBelow.Core.Save.MemorySaveStorage();
            var save = new HollowBelow.Core.Save.SaveService(storage, null, "qa");
            save.Register(door);
            Assert.That(save.Save("slot_door", default).Success, Is.True);
            save.Unregister(door);

            var reloaded = LockedDoor();
            var save2 = new HollowBelow.Core.Save.SaveService(storage, null, "qa");
            save2.Register(reloaded);
            Assert.That(save2.Load("slot_door").Success, Is.True);
            Assert.That(reloaded.Lock, Is.EqualTo(OpenableLock.None), "an unlocked door must not relock after loading");
        }
    }
}
