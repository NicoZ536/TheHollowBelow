using System.Collections.Generic;
using HollowBelow.Contracts.Audio;
using HollowBelow.Contracts.Inventory;
using HollowBelow.Contracts.Story;
using HollowBelow.Contracts.Testing;
using HollowBelow.Contracts.World;
using HollowBelow.Core.Events;
using NUnit.Framework;
using UnityEngine;

namespace HollowBelow.Contracts.Tests
{
    public class ContractFakesTests
    {
        [Test]
        public void Inventory_AddRemove_PublishesAndRespectsCounts()
        {
            var bus = new EventBus();
            var changes = new List<InventoryChanged>();
            bus.Subscribe<InventoryChanged>(changes.Add);
            var inventory = new FakeInventory(bus, maxPerItem: 3);

            Assert.That(inventory.TryAdd("item.battery", 2), Is.True);
            Assert.That(inventory.TryAdd("item.battery", 2), Is.False);
            Assert.That(inventory.TryRemove("item.battery", 3), Is.False);
            Assert.That(inventory.TryRemove("item.battery", 2), Is.True);
            Assert.That(inventory.HasItem("item.battery"), Is.False);
            Assert.That(changes.Count, Is.EqualTo(2));
            Assert.That(changes[1].NewCount, Is.EqualTo(0));
        }

        [Test]
        public void Audio_UnknownCue_ReturnsInvalidHandle()
        {
            var audio = new FakeAudioCueService(new[] { "sfx.door_open" });

            AudioHandle missing = audio.Play(AudioCueRequest.UI("sfx.unknown"));
            AudioHandle handle = audio.Play(AudioCueRequest.At("sfx.door_open", new Vector3(1f, 2f, 3f)));

            Assert.That(missing.IsValid, Is.False);
            Assert.That(audio.IsPlaying(handle), Is.True);
            audio.Stop(handle);
            Assert.That(audio.IsPlaying(handle), Is.False);
            Assert.That(audio.Played.Count, Is.EqualTo(1));
        }

        [Test]
        public void StoryState_PublishesFlagChangesOnce()
        {
            var bus = new EventBus();
            int published = 0;
            bus.Subscribe<StoryFlagChanged>(_ => published++);
            var story = new FakeStoryState(bus);

            story.SetFlag("flag.test", true);
            story.SetFlag("flag.test", true);

            Assert.That(story.GetFlag("flag.test"), Is.True);
            Assert.That(published, Is.EqualTo(1));
        }

        [Test]
        public void Player_InputLockIsReferenceCounted()
        {
            var player = new FakePlayer();
            var a = player.Acquire("menu");
            var b = player.Acquire("cutscene");
            a.Dispose();
            a.Dispose();

            Assert.That(player.IsLocked, Is.True);
            b.Dispose();
            Assert.That(player.IsLocked, Is.False);
        }

        [Test]
        public void Streaming_ActivatesZoneWithStateSequence()
        {
            var bus = new EventBus();
            var states = new List<ZoneState>();
            bus.Subscribe<ZoneStateChanged>(e => states.Add(e.State));
            var streaming = new FakeLevelStreaming(bus);

            streaming.RequestActivateZone("zone.z1_entrance");

            Assert.That(streaming.ActiveZoneId, Is.EqualTo("zone.z1_entrance"));
            Assert.That(states, Is.EqualTo(new[] { ZoneState.Loading, ZoneState.Loaded, ZoneState.Active }));
        }

        [Test]
        public void PowerGrid_PublishesOnlyOnChange()
        {
            var bus = new EventBus();
            int published = 0;
            bus.Subscribe<PowerStateChanged>(_ => published++);
            var grid = new FakePowerGrid(bus);

            grid.SetPowered("grid.z4_main", true);
            grid.SetPowered("grid.z4_main", true);
            grid.SetPowered("grid.z4_main", false);

            Assert.That(published, Is.EqualTo(2));
        }

        [Test]
        public void Localization_MissingKeyIsBracketed()
        {
            var loc = new FakeLocalization();
            loc.Add("de", "ui.ok", "OK");

            Assert.That(loc.Get("ui.ok"), Is.EqualTo("OK"));
            Assert.That(loc.Get("ui.missing"), Is.EqualTo("[ui.missing]"));
            Assert.That(loc.SetLanguage("fr"), Is.False);
        }
    }
}
