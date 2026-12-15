using System;
using System.Collections.Generic;
using System.IO;
using HollowBelow.Core.Events;
using HollowBelow.Core.Save;
using HollowBelow.Core.Serialization;
using HollowBelow.Core.Settings;
using NUnit.Framework;

namespace HollowBelow.Core.Tests
{
    public class MiniJsonTests
    {
        [Test]
        public void ParsesNestedStructures()
        {
            var root = (Dictionary<string, object>)MiniJson.Parse("{\"a\":[1,2.5,-3e2],\"b\":{\"c\":true,\"d\":null},\"e\":\"x\\\"y\\u0041\"}");

            var list = (List<object>)root["a"];
            Assert.That(list, Is.EqualTo(new object[] { 1d, 2.5d, -300d }));
            var inner = (Dictionary<string, object>)root["b"];
            Assert.That(inner["c"], Is.EqualTo(true));
            Assert.That(inner["d"], Is.Null);
            Assert.That(root["e"], Is.EqualTo("x\"yA"));
        }

        [TestCase("")]
        [TestCase("{")]
        [TestCase("{\"a\":}")]
        [TestCase("[1,]")]
        [TestCase("{\"a\":1}x")]
        [TestCase("{\"a\":1,\"a\":2}")]
        [TestCase("\"unterminated")]
        [TestCase("tru")]
        public void RejectsMalformedJson(string json)
        {
            Assert.Throws<JsonParseException>(() => MiniJson.Parse(json));
        }

        [Test]
        public void RejectsExcessiveNesting()
        {
            string json = new string('[', MiniJson.MaxDepth + 2) + new string(']', MiniJson.MaxDepth + 2);
            Assert.Throws<JsonParseException>(() => MiniJson.Parse(json));
        }

        [Test]
        public void StringEscaping_RoundTrips()
        {
            const string original = "quote\" backslash\\ newline\n tab\t ctrl\u0001 umlaut ä";
            var builder = new System.Text.StringBuilder();
            MiniJson.WriteString(builder, original);
            Assert.That(MiniJson.Parse(builder.ToString()), Is.EqualTo(original));
        }
    }

    public class SaveCodecTests
    {
        [Test]
        public void RoundTrip_PreservesAllValueKinds()
        {
            var game = new SaveGame { GameVersion = "0.1.0", SavedAtUtc = "2026-12-15T10:00:00.0000000Z", PlaytimeSeconds = 1234.5, Label = "Ward A", ZoneId = "zone.z2_medical" };
            var section = new SaveSection(3);
            section.WriteInt("count", -42);
            section.WriteFloat("health", 0.1f);
            section.WriteBool("door_open", true);
            section.WriteString("name", "Läna \"quoted\"");
            section.WriteStringList("items", new[] { "item.a", "item.b" });
            game.SetSection("player", section);

            SaveGame copy = SaveJsonCodec.Deserialize(SaveJsonCodec.Serialize(game));

            Assert.That(copy.GameVersion, Is.EqualTo("0.1.0"));
            Assert.That(copy.PlaytimeSeconds, Is.EqualTo(1234.5));
            Assert.That(copy.ZoneId, Is.EqualTo("zone.z2_medical"));
            Assert.That(copy.TryGetSection("player", out SaveSection s), Is.True);
            Assert.That(s.Version, Is.EqualTo(3));
            Assert.That(s.GetInt("count", 0), Is.EqualTo(-42));
            Assert.That(s.GetFloat("health", 0f), Is.EqualTo(0.1f)); // exact float round trip
            Assert.That(s.GetBool("door_open", false), Is.True);
            Assert.That(s.GetString("name", null), Is.EqualTo("Läna \"quoted\""));
            Assert.That(s.TryGetStringList("items", out IReadOnlyList<string> items), Is.True);
            Assert.That(items, Is.EqualTo(new[] { "item.a", "item.b" }));
        }

        [Test]
        public void Serialize_IsDeterministic()
        {
            var a = new SaveGame();
            var s1 = new SaveSection(1);
            s1.WriteInt("b", 1);
            s1.WriteInt("a", 2);
            a.SetSection("z", s1);
            a.SetSection("y", new SaveSection(1));

            string first = SaveJsonCodec.Serialize(a);
            string second = SaveJsonCodec.Serialize(SaveJsonCodec.Deserialize(first));

            Assert.That(second, Is.EqualTo(first));
            Assert.That(first.IndexOf("\"y\"", StringComparison.Ordinal), Is.LessThan(first.IndexOf("\"z\"", StringComparison.Ordinal)));
        }

        [Test]
        public void NewerFormat_IsRejected()
        {
            string json = "{\"format\":" + (SaveGame.CurrentFormatVersion + 1) + ",\"sections\":{}}";
            Assert.Throws<SaveFormatException>(() => SaveJsonCodec.Deserialize(json));
        }

        [TestCase("not json")]
        [TestCase("[]")]
        [TestCase("{\"format\":1}")]
        [TestCase("{\"format\":1,\"sections\":{\"p\":{\"version\":1,\"values\":{\"k\":{\"t\":\"i\",\"v\":1.5}}}}}")]
        [TestCase("{\"format\":1,\"sections\":{\"p\":{\"version\":1,\"values\":{\"k\":{\"t\":\"x\",\"v\":1}}}}}")]
        [TestCase("{\"format\":1,\"sections\":{\"Bad Key\":{\"version\":1,\"values\":{}}}}")]
        public void InvalidContent_ThrowsSaveFormatException(string json)
        {
            Assert.Throws<SaveFormatException>(() => SaveJsonCodec.Deserialize(json));
        }

        [Test]
        public void NonFiniteFloats_CannotBeWritten()
        {
            var section = new SaveSection(1);
            Assert.Throws<ArgumentException>(() => section.WriteFloat("x", float.NaN));
            Assert.Throws<ArgumentException>(() => section.WriteFloat("x", float.PositiveInfinity));
        }

        [Test]
        public void InvalidKeys_AreRejected()
        {
            var section = new SaveSection(1);
            Assert.Throws<ArgumentException>(() => section.WriteInt("Bad Key", 1));
        }
    }

    public class SaveServiceTests : LoggingTestBase
    {
        private sealed class Counter : ISaveable
        {
            public Counter(string key, int value = 0)
            {
                SaveKey = key;
                Value = value;
            }

            public string SaveKey { get; }

            public int SaveVersion => 2;

            public int Value { get; set; }

            public int RestoredVersion { get; private set; } = -1;

            public bool ThrowOnCapture { get; set; }

            public void Capture(ISaveWriter writer)
            {
                if (ThrowOnCapture)
                {
                    throw new InvalidOperationException("capture");
                }

                writer.WriteInt("value", Value);
            }

            public void Restore(ISaveReader reader)
            {
                RestoredVersion = reader.Version;
                Value = reader.GetInt("value", 0);
            }
        }

        private static SaveService CreateService(ISaveStorage storage, IEventBus bus = null) =>
            new SaveService(storage, bus, "0.1.0", () => new DateTime(2026, 12, 15, 12, 0, 0, DateTimeKind.Utc));

        [Test]
        public void SaveThenLoad_RestoresRegisteredParticipants()
        {
            var storage = new MemorySaveStorage();
            var service = CreateService(storage);
            var counter = new Counter("counter.a", 5);
            service.Register(counter);

            Assert.That(service.Save("slot_1", new SaveMetadata("Label", "zone.z1", 10)).Success, Is.True);
            counter.Value = 99;
            SaveOperationResult result = service.Load("slot_1");

            Assert.That(result.Success, Is.True);
            Assert.That(counter.Value, Is.EqualTo(5));
            Assert.That(counter.RestoredVersion, Is.EqualTo(2));
            Assert.That(service.LoadedZoneId, Is.EqualTo("zone.z1"));
        }

        [Test]
        public void StreamingSemantics_UnregisterCaptures_RegisterRestores()
        {
            var service = CreateService(new MemorySaveStorage());
            var door = new Counter("door.z2_a", 1);
            service.Register(door);
            door.Value = 7;
            service.Unregister(door); // zone unloaded

            var reloadedDoor = new Counter("door.z2_a"); // zone loaded again, fresh object
            service.Register(reloadedDoor);

            Assert.That(reloadedDoor.Value, Is.EqualTo(7));
        }

        [Test]
        public void Load_ParticipantsWithoutData_ReceiveEmptySection()
        {
            var storage = new MemorySaveStorage();
            var service = CreateService(storage);
            service.Save("slot_1", default);
            var late = new Counter("late", 3);
            service.Register(late);

            service.Load("slot_1");

            Assert.That(late.RestoredVersion, Is.EqualTo(0));
            Assert.That(late.Value, Is.EqualTo(0));
        }

        [Test]
        public void DuplicateKey_Throws_SameInstanceIsIgnored()
        {
            var service = CreateService(new MemorySaveStorage());
            var a = new Counter("same");
            service.Register(a);
            service.Register(a);
            Assert.Throws<InvalidOperationException>(() => service.Register(new Counter("same")));
        }

        [Test]
        public void CorruptPrimary_FallsBackToBackup()
        {
            var storage = new MemorySaveStorage();
            var service = CreateService(storage);
            var counter = new Counter("c", 1);
            service.Register(counter);
            service.Save("slot_1", default); // primary = 1
            counter.Value = 2;
            service.Save("slot_1", default); // primary = 2, backup = 1
            storage.SetRaw("slot_1", SaveFileVariant.Primary, "{corrupt");

            SaveOperationResult result = service.Load("slot_1");

            Assert.That(result.Success, Is.True);
            Assert.That(result.Source, Is.EqualTo(SaveFileVariant.Backup));
            Assert.That(counter.Value, Is.EqualTo(1));
        }

        [Test]
        public void MissingSlot_FailsWithoutChangingState()
        {
            var service = CreateService(new MemorySaveStorage());
            var counter = new Counter("c", 4);
            service.Register(counter);

            SaveOperationResult result = service.Load("missing");

            Assert.That(result.Success, Is.False);
            Assert.That(counter.Value, Is.EqualTo(4));
        }

        [Test]
        public void FailingCapture_KeepsPreviousData_AndReportsKey()
        {
            var storage = new MemorySaveStorage();
            var service = CreateService(storage);
            var counter = new Counter("c", 1);
            service.Register(counter);
            service.Save("slot_1", default);
            counter.Value = 2;
            counter.ThrowOnCapture = true;

            SaveOperationResult result = service.Save("slot_1", default);
            counter.ThrowOnCapture = false;
            service.Load("slot_1");

            Assert.That(result.Success, Is.True);
            Assert.That(result.FailedParticipants, Is.EqualTo(new[] { "c" }));
            Assert.That(counter.Value, Is.EqualTo(1));
        }

        [Test]
        public void Events_ArePublished()
        {
            var bus = new EventBus();
            var service = CreateService(new MemorySaveStorage(), bus);
            var saves = new List<SaveCompleted>();
            var loads = new List<LoadCompleted>();
            bus.Subscribe<SaveCompleted>(saves.Add);
            bus.Subscribe<LoadCompleted>(loads.Add);

            service.Save("slot_1", new SaveMetadata("x", "zone.z3", 0));
            service.Load("slot_1");
            service.Load("nope");

            Assert.That(saves.Count, Is.EqualTo(1));
            Assert.That(loads.Count, Is.EqualTo(2));
            Assert.That(loads[0].Success && loads[0].ZoneId == "zone.z3", Is.True);
            Assert.That(loads[1].Success, Is.False);
        }

        [Test]
        public void SlotInfo_And_InvalidSlotIds()
        {
            var service = CreateService(new MemorySaveStorage());
            service.Save("slot_1", new SaveMetadata("Ward", "zone.z2", 42));

            Assert.That(service.TryGetSlotInfo("slot_1", out SaveSlotInfo info), Is.True);
            Assert.That(info.Label, Is.EqualTo("Ward"));
            Assert.That(info.PlaytimeSeconds, Is.EqualTo(42));
            Assert.That(info.SavedAtUtc, Does.StartWith("2026-12-15T12:00:00"));
            Assert.That(service.Save("../evil", default).Success, Is.False);
            Assert.That(service.GetSlotIds(), Is.EqualTo(new[] { "slot_1" }));
            Assert.That(service.DeleteSlot("slot_1"), Is.True);
        }

        [Test]
        public void ResetWorldState_ResetsParticipants()
        {
            var service = CreateService(new MemorySaveStorage());
            var counter = new Counter("c", 1);
            service.Register(counter);
            service.Save("slot_1", default);

            service.ResetWorldState();

            Assert.That(counter.Value, Is.EqualTo(0));
            Assert.That(service.LoadedZoneId, Is.Empty);
        }
    }

    public class FileSaveStorageTests
    {
        private string _directory;

        [SetUp]
        public void CreateDirectory()
        {
            _directory = Path.Combine(Path.GetTempPath(), "hollow_save_tests_" + Guid.NewGuid().ToString("N"));
        }

        [TearDown]
        public void DeleteDirectory()
        {
            if (Directory.Exists(_directory))
            {
                Directory.Delete(_directory, true);
            }
        }

        [Test]
        public void Write_KeepsBackup_AndLists()
        {
            var storage = new FileSaveStorage(_directory);
            storage.Write("slot_1", "first");
            storage.Write("slot_1", "second");

            Assert.That(storage.TryRead("slot_1", SaveFileVariant.Primary, out string primary), Is.True);
            Assert.That(storage.TryRead("slot_1", SaveFileVariant.Backup, out string backup), Is.True);
            Assert.That(primary, Is.EqualTo("second"));
            Assert.That(backup, Is.EqualTo("first"));
            Assert.That(storage.TryRead("slot_1", SaveFileVariant.Pending, out _), Is.False);
            Assert.That(storage.ListSlots(), Is.EqualTo(new[] { "slot_1" }));
        }

        [Test]
        public void InterruptedCommit_PendingIsReadable()
        {
            var storage = new FileSaveStorage(_directory);
            Directory.CreateDirectory(_directory);
            File.WriteAllText(Path.Combine(_directory, "slot_2.json.tmp"), "pending");

            Assert.That(storage.Exists("slot_2"), Is.True);
            Assert.That(storage.TryRead("slot_2", SaveFileVariant.Pending, out string content), Is.True);
            Assert.That(content, Is.EqualTo("pending"));
            Assert.That(storage.ListSlots(), Is.EqualTo(new[] { "slot_2" }));
        }

        [Test]
        public void Delete_RemovesAllVariants()
        {
            var storage = new FileSaveStorage(_directory);
            storage.Write("slot_1", "a");
            storage.Write("slot_1", "b");

            Assert.That(storage.Delete("slot_1"), Is.True);
            Assert.That(storage.Exists("slot_1"), Is.False);
        }

        [Test]
        public void PathTraversal_IsRejected()
        {
            var storage = new FileSaveStorage(_directory);
            Assert.Throws<ArgumentException>(() => storage.Write("../outside", "x"));
        }
    }

    public class SettingsServiceTests : LoggingTestBase
    {
        [Test]
        public void SetGet_PublishesOnlyOnChange()
        {
            var bus = new EventBus();
            var settings = new SettingsService(new MemorySaveStorage(), bus);
            var changes = new List<string>();
            bus.Subscribe<SettingChanged>(e => changes.Add(e.Key));

            Assert.That(settings.GetFloat("audio.master_volume", 0.5f), Is.EqualTo(0.5f));
            settings.SetFloat("audio.master_volume", 0.8f);
            settings.SetFloat("audio.master_volume", 0.8f);
            settings.SetBool("a11y.head_bob", false);

            Assert.That(settings.GetFloat("audio.master_volume", 0.5f), Is.EqualTo(0.8f));
            Assert.That(settings.GetBool("a11y.head_bob", true), Is.False);
            Assert.That(changes, Is.EqualTo(new[] { "audio.master_volume", "a11y.head_bob" }));
        }

        [Test]
        public void PersistAndReload()
        {
            var storage = new MemorySaveStorage();
            var first = new SettingsService(storage, null);
            first.SetString("loc.language", "en");
            first.SetInt("gfx.quality_tier", 2);
            Assert.That(first.SaveToDisk(), Is.True);

            var bus = new EventBus();
            var changes = new List<string>();
            bus.Subscribe<SettingChanged>(e => changes.Add(e.Key));
            var second = new SettingsService(storage, bus);

            Assert.That(second.LoadFromDisk(), Is.True);
            Assert.That(second.GetString("loc.language", "de"), Is.EqualTo("en"));
            Assert.That(second.GetInt("gfx.quality_tier", 1), Is.EqualTo(2));
            Assert.That(changes, Is.EquivalentTo(new[] { "loc.language", "gfx.quality_tier" }));
        }

        [Test]
        public void ResetToDefault_RemovesValue()
        {
            var settings = new SettingsService(new MemorySaveStorage(), null);
            settings.SetBool("ctrl.invert_y", true);
            settings.ResetToDefault("ctrl.invert_y");

            Assert.That(settings.HasValue("ctrl.invert_y"), Is.False);
            Assert.That(settings.GetBool("ctrl.invert_y", false), Is.False);
        }

        [Test]
        public void LoadWithoutFile_ReturnsFalse_AndRejectsBadInput()
        {
            var settings = new SettingsService(new MemorySaveStorage(), null);
            Assert.That(settings.LoadFromDisk(), Is.False);
            Assert.Throws<ArgumentException>(() => settings.SetFloat("gfx.render_scale", float.NaN));
            Assert.Throws<ArgumentException>(() => settings.SetInt("Not Valid", 1));
        }
    }
}
