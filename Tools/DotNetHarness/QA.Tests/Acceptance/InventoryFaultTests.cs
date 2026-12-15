// QA fault-case tests for the inventory (Owner: qa-integration). Black-box against HollowBelow.Gameplay.Items.
using System.Collections.Generic;
using HollowBelow.Core.Events;
using HollowBelow.Core.Save;
using HollowBelow.Gameplay;
using HollowBelow.Gameplay.Items;
using NUnit.Framework;

namespace HollowBelow.QA.Tests.Acceptance
{
    public class InventoryFaultTests
    {
        private const string Fuse = "item.fuse";
        private const string Battery = "item.battery";
        private ItemCatalog _catalog;
        private EventBus _bus;
        private readonly List<ItemsChanged> _changes = new List<ItemsChanged>();

        [SetUp]
        public void SetUp()
        {
            _catalog = new ItemCatalog();
            _catalog.Register(new ItemDefinition(Fuse, ItemCategory.Puzzle, maxStack: 1));
            _catalog.Register(new ItemDefinition(Battery, ItemCategory.Battery, maxStack: 4));
            _bus = new EventBus();
            _changes.Clear();
            _bus.Subscribe<ItemsChanged>(e => _changes.Add(e));
        }

        private Inventory Create(int capacity = 4) => new Inventory(_catalog, _bus, capacity);

        [TestCase("item.does_not_exist")]
        [TestCase("")]
        [TestCase(null)]
        [TestCase("not a stable id")]
        public void UnknownOrInvalidItemId_IsRejectedWithoutSideEffects(string id)
        {
            var inv = Create();
            bool added = true;
            Assert.DoesNotThrow(() => added = inv.TryAdd(id));
            Assert.That(added, Is.False);
            Assert.That(inv.UsedSlots, Is.EqualTo(0));
            Assert.That(inv.HasItem(id), Is.False);
            Assert.That(_changes, Is.Empty, "no change event for a rejected item");
        }

        [TestCase(0)]
        [TestCase(-3)]
        public void NonPositiveCounts_AreRejected(int count)
        {
            var inv = Create();
            Assert.That(inv.TryAdd(Battery, count), Is.False);
            Assert.That(inv.GetCount(Battery), Is.EqualTo(0));
            inv.TryAdd(Battery, 2);
            Assert.That(inv.TryRemove(Battery, count), Is.False, "removing 0/negative must not change the stack");
            Assert.That(inv.GetCount(Battery), Is.EqualTo(2));
        }

        [Test]
        public void FullInventory_RejectsAndKeepsExistingItems()
        {
            var inv = Create(capacity: 1);
            Assert.That(inv.TryAdd(Fuse), Is.True);
            Assert.That(inv.TryAdd(Battery), Is.False, "no free slot");
            Assert.That(inv.HasItem(Fuse), Is.True);
            Assert.That(inv.HasItem(Battery), Is.False);
        }

        [Test]
        public void RemovingMoreThanOwned_FailsAtomically()
        {
            var inv = Create();
            inv.TryAdd(Battery, 3);
            Assert.That(inv.TryRemove(Battery, 5), Is.False);
            Assert.That(inv.GetCount(Battery), Is.EqualTo(3), "a failed removal must not remove part of the stack");
            Assert.That(inv.TryConsume("item.does_not_exist"), Is.False);
        }

        [Test]
        public void SaveWithItemRemovedFromCatalog_LoadsRemainingItems()
        {
            var inv = Create();
            inv.TryAdd(Fuse);
            inv.TryAdd(Battery, 2);
            var storage = new MemorySaveStorage();
            var save = new SaveService(storage, null, "qa");
            save.Register(inv);
            Assert.That(save.Save("slot_inv", default).Success, Is.True);

            // A later game version no longer knows item.fuse.
            var newCatalog = new ItemCatalog();
            newCatalog.Register(new ItemDefinition(Battery, ItemCategory.Battery, maxStack: 4));
            var reloaded = new Inventory(newCatalog, null);
            var save2 = new SaveService(storage, null, "qa");
            save2.Register(reloaded);
            SaveOperationResult result = null;
            Assert.DoesNotThrow(() => result = save2.Load("slot_inv"));
            Assert.That(result.Success, Is.True);
            Assert.That(reloaded.GetCount(Battery), Is.EqualTo(2), "known items survive");
            Assert.That(reloaded.HasItem(Fuse), Is.False, "unknown items are dropped, not crashed on");
        }
    }
}
