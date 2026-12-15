using HollowBelow.Core.Events;
using HollowBelow.Gameplay.Items;
using HollowBelow.Gameplay.Player;
using HollowBelow.Gameplay.Player.Vitals;
using NUnit.Framework;

namespace HollowBelow.Gameplay.Tests
{
    public sealed class InventoryTests
    {
        private static ItemCatalog Catalog()
        {
            var catalog = new ItemCatalog();
            BaseItems.RegisterInto(catalog);
            return catalog;
        }

        [Test]
        public void StacksShareSlotsAndKeyItemsAreFree()
        {
            var inv = new Inventory(Catalog(), null, capacity: 2);
            Assert.That(inv.TryAdd(ItemIds.Battery, 4), Is.True);
            Assert.That(inv.UsedSlots, Is.EqualTo(1));
            Assert.That(inv.TryAdd(ItemIds.Battery, 1), Is.True, "fifth battery opens a second stack");
            Assert.That(inv.UsedSlots, Is.EqualTo(2));
            Assert.That(inv.TryAdd(ItemIds.Bandage), Is.False, "full");
            Assert.That(inv.GetCount(ItemIds.Bandage), Is.Zero);
            Assert.That(inv.TryAdd(ItemIds.KeycardLevel1), Is.True, "key items need no slot");
            Assert.That(inv.TryAdd(ItemIds.Screwdriver), Is.True);
        }

        [Test]
        public void UnknownItemsAndInvalidCountsAreRejected()
        {
            var inv = new Inventory(Catalog(), null);
            Assert.That(inv.TryAdd("item.does_not_exist"), Is.False);
            Assert.That(inv.TryAdd(ItemIds.Fuse, 0), Is.False);
            Assert.That(inv.TryRemove(ItemIds.Fuse), Is.False);
        }

        [Test]
        public void ChangesArePublished()
        {
            var bus = new EventBus();
            using var rec = new EventRecorder<ItemsChanged>(bus);
            var inv = new Inventory(Catalog(), bus);
            inv.TryAdd(ItemIds.Fuse, 2);
            inv.TryConsume(ItemIds.Fuse);
            Assert.That(rec.Events.Count, Is.EqualTo(2));
            Assert.That(rec.Last.Kind, Is.EqualTo(ItemChangeKind.Used));
            Assert.That(rec.Last.NewCount, Is.EqualTo(1));
        }

        [Test]
        public void SaveRoundTripKeepsOrderAndDropsRemovedItems()
        {
            var catalog = Catalog();
            var a = new Inventory(catalog, null);
            a.TryAdd(ItemIds.Medkit);
            a.TryAdd(ItemIds.Fuse, 3);
            a.TryAdd(ItemIds.KeycardLevel2);
            var b = new Inventory(catalog, null);
            SaveRoundTrip.Copy(a, b);
            Assert.That(b.Items, Is.EqualTo(new[] { ItemIds.Medkit, ItemIds.Fuse, ItemIds.KeycardLevel2 }));
            Assert.That(b.GetCount(ItemIds.Fuse), Is.EqualTo(3));

            var smaller = new ItemCatalog();
            smaller.Register(new ItemDefinition(ItemIds.Medkit, ItemCategory.Medicine));
            var c = new Inventory(smaller, null);
            SaveRoundTrip.Copy(a, c);
            Assert.That(c.Items, Is.EqualTo(new[] { ItemIds.Medkit }));
        }

        [Test]
        public void ItemIdsMustBeValid()
        {
            Assert.Throws<System.ArgumentException>(() => new ItemDefinition("doc.not_an_item", ItemCategory.Document));
            Assert.Throws<System.ArgumentException>(() => new ItemDefinition("item.Bad Id", ItemCategory.Key));
        }

        [Test]
        public void UsingMedicineConsumesOnlyWhenEffective()
        {
            var catalog = Catalog();
            var inv = new Inventory(catalog, null);
            var vitals = new PlayerVitals(null, null, null);
            var use = new ItemUseService(inv, catalog, null, () => vitals, () => null);
            inv.TryAdd(ItemIds.Medkit);
            Assert.That(use.TryUse(ItemIds.Medkit), Is.EqualTo(ItemUseResult.NoEffect));
            Assert.That(inv.HasItem(ItemIds.Medkit), Is.True);
            vitals.ApplyDamage(new DamageSpec(50f, DamageKind.Blunt, Vec3.zero, Vec3.zero, 0));
            Assert.That(use.TryUse(ItemIds.Medkit), Is.EqualTo(ItemUseResult.Used));
            Assert.That(inv.HasItem(ItemIds.Medkit), Is.False);
            Assert.That(vitals.Health, Is.GreaterThan(90f));
        }

        [Test]
        public void BatteryRechargesFlashlight()
        {
            var catalog = Catalog();
            var inv = new Inventory(catalog, null);
            var light = new FlashlightModel(new FlashlightConfig { BatteryLifeSeconds = 1f }, null);
            light.SetOn(true);
            light.Tick(2f);
            inv.TryAdd(ItemIds.Battery, 2);
            var use = new ItemUseService(inv, catalog, null, () => null, () => light);
            Assert.That(use.TryUse(ItemIds.Battery), Is.EqualTo(ItemUseResult.Used));
            Assert.That(light.Charge01, Is.EqualTo(1f));
            Assert.That(use.TryUse(ItemIds.Battery), Is.EqualTo(ItemUseResult.NoEffect));
            Assert.That(inv.GetCount(ItemIds.Battery), Is.EqualTo(1));
        }
    }
}

namespace HollowBelow.Gameplay.Tests
{
    public sealed class EquipmentAndWornItemTests
    {
        [NUnit.Framework.Test]
        public void QuietCapTogglesCouplingDampeningAndDevicesCanBeSelected()
        {
            var catalog = new Items.ItemCatalog();
            Items.BaseItems.RegisterInto(catalog);
            var inv = new Items.Inventory(catalog, null);
            var coupling = new Player.CouplingModel(null, null);
            var use = new Items.ItemUseService(inv, catalog, null, () => null, () => null, () => coupling);
            inv.TryAdd(Items.ItemIds.QuietCap);
            inv.TryAdd(Items.ItemIds.FieldRecorder);
            NUnit.Framework.Assert.That(use.TryUse(Items.ItemIds.QuietCap), NUnit.Framework.Is.EqualTo(Items.ItemUseResult.Used));
            NUnit.Framework.Assert.That(coupling.IsDampened, NUnit.Framework.Is.True);
            NUnit.Framework.Assert.That(inv.HasItem(Items.ItemIds.QuietCap), NUnit.Framework.Is.True, "worn items are not consumed");
            use.TryUse(Items.ItemIds.FieldRecorder);
            NUnit.Framework.Assert.That(use.ActiveDevice, NUnit.Framework.Is.EqualTo(Items.ItemIds.FieldRecorder));
        }
    }
}
