using System.Collections.Generic;
using HollowBelow.Contracts.Interaction;
using HollowBelow.Contracts.World;
using HollowBelow.Core.Events;
using HollowBelow.Gameplay.Doors;
using HollowBelow.Gameplay.Hiding;
using HollowBelow.Gameplay.Items;
using NUnit.Framework;
using UnityEngine;

namespace HollowBelow.Gameplay.Tests
{
    public sealed class FakePowerGrid : IPowerGridService
    {
        private readonly HashSet<string> _powered = new HashSet<string>();
        public bool IsPowered(string gridId) => _powered.Contains(gridId);
        public void SetPowered(string gridId, bool powered)
        {
            if (powered) { _powered.Add(gridId); } else { _powered.Remove(gridId); }
        }
    }

    public sealed class OpenableAndHidingTests
    {
        private static Inventory NewInventory()
        {
            var catalog = new ItemCatalog();
            BaseItems.RegisterInto(catalog);
            return new Inventory(catalog, null);
        }

        [Test]
        public void DoorOpensGraduallyAndQuietOpeningIsQuieter()
        {
            var bus = new EventBus();
            using var changes = new EventRecorder<OpenableStateChanged>(bus);
            var door = new OpenableModel("door.test", OpenableKind.Door, Vector3.zero, new OpenableConfig(), bus);
            OpenableActionResult loud = door.PlayerInteract(null, false);
            Assert.That(loud.Result, Is.EqualTo(InteractionResult.Success));
            door.Tick(0.2f);
            Assert.That(door.Openness, Is.GreaterThan(0f).And.LessThan(1f));
            door.Tick(2f);
            Assert.That(door.Openness, Is.EqualTo(1f));
            OpenableActionResult quiet = door.PlayerInteract(null, true);
            Assert.That(quiet.NoiseRadius, Is.LessThan(loud.NoiseRadius));
            Assert.That(changes.Events.Count, Is.EqualTo(2));
            Assert.That(changes.Last.Actor, Is.EqualTo(OpenableActor.Player));
        }

        [Test]
        public void KeyLockedDoorNeedsKeyAndOptionallyConsumesIt()
        {
            Inventory inv = NewInventory();
            var door = new OpenableModel("door.locked", OpenableKind.Door, Vector3.zero, null, null, null, inv)
            {
                Lock = OpenableLock.Key, KeyItemId = ItemIds.KeycardLevel1, ConsumeKey = true
            };
            Assert.That(door.TryGetPrompt(inv, out InteractionPrompt p) && p.IsBlocked, Is.True);
            Assert.That(door.PlayerInteract(inv, false).Result, Is.EqualTo(InteractionResult.Blocked));
            inv.TryAdd(ItemIds.KeycardLevel1);
            Assert.That(door.TryGetPrompt(inv, out p) && !p.IsBlocked, Is.True);
            Assert.That(door.PlayerInteract(inv, false).Result, Is.EqualTo(InteractionResult.Success));
            Assert.That(door.Lock, Is.EqualTo(OpenableLock.None));
            Assert.That(inv.HasItem(ItemIds.KeycardLevel1), Is.False);
        }

        [Test]
        public void JammedDoorNeedsCrowbarHoldAndIsLoud()
        {
            Inventory inv = NewInventory();
            var door = new OpenableModel("door.jam", OpenableKind.Door, Vector3.zero, null) { Lock = OpenableLock.Jammed };
            inv.TryAdd(ItemIds.Crowbar);
            Assert.That(door.TryGetPrompt(inv, out InteractionPrompt p), Is.True);
            Assert.That(p.HoldSeconds, Is.GreaterThan(1f));
            OpenableActionResult r = door.PlayerInteract(inv, true);
            Assert.That(r.Result, Is.EqualTo(InteractionResult.Success));
            Assert.That(r.NoiseRadius, Is.GreaterThan(8f), "forcing is never quiet");
        }

        [Test]
        public void ElectricDoorNeedsPower()
        {
            var grid = new FakePowerGrid();
            var door = new OpenableModel("door.lab", OpenableKind.Door, Vector3.zero, null, null, grid) { PowerGridId = "grid.z4_main" };
            Assert.That(door.PlayerInteract(null, false).Result, Is.EqualTo(InteractionResult.Blocked));
            grid.SetPowered("grid.z4_main", true);
            Assert.That(door.PlayerInteract(null, false).Result, Is.EqualTo(InteractionResult.Success));
        }

        [Test]
        public void EnemyBreaksBreakableBarricadeOverSeveralHits()
        {
            var door = new OpenableModel("door.barricade", OpenableKind.Door, Vector3.zero, new OpenableConfig { BreakHealth = 3f })
            {
                Lock = OpenableLock.Barricaded, Breakable = true
            };
            Assert.That(door.EnemyPush(1f).Result, Is.EqualTo(InteractionResult.Busy));
            Assert.That(door.EnemyPush(1f).Result, Is.EqualTo(InteractionResult.Busy));
            Assert.That(door.EnemyPush(1f).Result, Is.EqualTo(InteractionResult.Success));
            Assert.That(door.IsBroken, Is.True);
            Assert.That(door.LastActor, Is.EqualTo(OpenableActor.Enemy));

            var sealedDoor = new OpenableModel("door.sealed", OpenableKind.Door, Vector3.zero, null) { Lock = OpenableLock.Sealed, Breakable = true };
            Assert.That(sealedDoor.EnemyPush(10f).Result, Is.EqualTo(InteractionResult.Blocked));
        }

        [Test]
        public void OpenableStatePersists()
        {
            var a = new OpenableModel("door.save", OpenableKind.Door, Vector3.zero, null) { Lock = OpenableLock.Key, KeyItemId = ItemIds.KeycardLevel1 };
            a.Unlock();
            a.ScriptSet(true, true);
            var b = new OpenableModel("door.save", OpenableKind.Door, Vector3.zero, null) { Lock = OpenableLock.Key, KeyItemId = ItemIds.KeycardLevel1 };
            SaveRoundTrip.Copy(a, b);
            Assert.That(b.Openness, Is.EqualTo(1f));
            Assert.That(b.Lock, Is.EqualTo(OpenableLock.None));
        }

        [Test]
        public void RegistryFindsDoorsNearby()
        {
            var registry = new OpenableRegistry();
            registry.Register(new OpenableModel("door.a", OpenableKind.Door, new Vector3(1, 0, 0), null));
            registry.Register(new OpenableModel("door.b", OpenableKind.Door, new Vector3(30, 0, 0), null));
            registry.Register(new OpenableModel("drawer.c", OpenableKind.Drawer, new Vector3(0, 0, 1), null));
            var found = new List<OpenableModel>();
            registry.FindDoorsNear(Vector3.zero, 5f, found);
            Assert.That(found.Count, Is.EqualTo(1));
            Assert.That(registry.TryGet("door.b", out _), Is.True);
        }

        [Test]
        public void HidingSpotTransitionsAndBreathHolding()
        {
            var spot = new HidingSpotModel("hide.locker_a", HidingSpotKind.Locker, Vector3.zero, Vector3.forward, new HidingConfig { BreathHoldSeconds = 2f });
            Assert.That(spot.BeginEnter(true), Is.GreaterThan(0f));
            Assert.That(spot.IsOccupied, Is.True);
            Assert.That(spot.IsConcealing, Is.False);
            spot.Tick(1f, 0f, out _);
            Assert.That(spot.IsConcealing, Is.True);

            spot.Tick(1f, 0.9f, out float breath);
            Assert.That(breath, Is.GreaterThan(0f), "panicked breathing is audible");
            spot.SetHoldingBreath(true);
            spot.Tick(1f, 0.9f, out breath);
            Assert.That(breath, Is.Zero);
            spot.Tick(1.1f, 0.9f, out breath);
            Assert.That(breath, Is.GreaterThan(5f), "gasp when out of breath");
            Assert.That(spot.IsHoldingBreath, Is.False);

            Assert.That(spot.BeginExit(), Is.True);
            spot.Tick(1f, 0f, out _);
            Assert.That(spot.IsOccupied, Is.False);
        }

        [Test]
        public void SearchingAnOccupiedSpotFindsThePlayer()
        {
            var spot = new HidingSpotModel("hide.bed", HidingSpotKind.UnderBed, Vector3.zero, Vector3.zero, null);
            Assert.That(spot.Search(1f), Is.False);
            spot.BeginEnter(false);
            spot.MarkEntryWitnessed();
            Assert.That(spot.EntryWitnessed, Is.True);
            Assert.That(spot.Search(2f), Is.True);
        }
    }
}
