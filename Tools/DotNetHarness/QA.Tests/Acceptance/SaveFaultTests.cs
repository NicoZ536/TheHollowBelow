// QA fault-case tests for the save system (Owner: qa-integration). Black-box against HollowBelow.Core.Save.
// Project brief: "Was passiert, wenn ein Speicherstand beschädigt ist?" The lead's own tests cover the
// primary->backup fallback; these add the cases where every copy is damaged or the data is wrong.
using System;
using System.Collections.Generic;
using HollowBelow.Core.Events;
using HollowBelow.Core.Save;
using NUnit.Framework;

namespace HollowBelow.QA.Tests.Acceptance
{
    public class SaveFaultTests
    {
        private sealed class Participant : ISaveable
        {
            public Participant(string key, int value) { SaveKey = key; Value = value; }
            public string SaveKey { get; }
            public int SaveVersion => 1;
            public int Value { get; set; }
            public string Text { get; set; } = "start";
            public bool ThrowOnRestore { get; set; }
            public int Restores { get; private set; }

            public void Capture(ISaveWriter writer)
            {
                writer.WriteInt("value", Value);
                writer.WriteString("text", Text);
            }

            public void Restore(ISaveReader reader)
            {
                Restores++;
                if (ThrowOnRestore) throw new InvalidOperationException("restore failed");
                Value = reader.GetInt("value", -1);
                Text = reader.TryGetString("text", out var t) ? t : "default";
            }
        }

        private MemorySaveStorage _storage;
        private EventBus _bus;
        private SaveService _service;
        private Participant _a;
        private Participant _b;
        private readonly List<LoadCompleted> _loads = new List<LoadCompleted>();

        [SetUp]
        public void SetUp()
        {
            _storage = new MemorySaveStorage();
            _bus = new EventBus();
            _loads.Clear();
            _bus.Subscribe<LoadCompleted>(e => _loads.Add(e));
            _service = new SaveService(_storage, _bus, "0.5.0", () => new DateTime(2026, 12, 15, 12, 0, 0, DateTimeKind.Utc));
            _a = new Participant("qa.a", 10);
            _b = new Participant("qa.b", 20);
            _service.Register(_a);
            _service.Register(_b);
            Assert.That(_service.Save("slot_1", new SaveMetadata("qa", "zone.z2_level1", 12)).Success, Is.True);
            _a.Value = 11;
            _b.Value = 21;
            Assert.That(_service.Save("slot_1", new SaveMetadata("qa", "zone.z2_level1", 13)).Success, Is.True);
            _a.Value = 99; // unsaved progress that a failed load must not destroy
            _b.Value = 98;
        }

        [TestCase("")]
        [TestCase("{")]
        [TestCase("{\"format\":")]
        [TestCase("not json at all")]
        [TestCase("\0\0\0\0")]
        [TestCase("[]")]
        [TestCase("{\"sections\":42}")]
        public void AllCopiesDamaged_LoadFailsCleanlyAndKeepsCurrentState(string garbage)
        {
            _storage.SetRaw("slot_1", SaveFileVariant.Primary, garbage);
            _storage.SetRaw("slot_1", SaveFileVariant.Backup, garbage);

            SaveOperationResult result = null;
            Assert.DoesNotThrow(() => result = _service.Load("slot_1"));

            Assert.That(result.Success, Is.False, "a damaged save must never report success");
            Assert.That(result.ErrorMessage, Is.Not.Empty, "the player needs a reason");
            Assert.That(_a.Value, Is.EqualTo(99), "failed load must not overwrite the running game");
            Assert.That(_b.Value, Is.EqualTo(98));
            Assert.That(_loads, Has.Count.EqualTo(1));
            Assert.That(_loads[0].Success, Is.False);
        }

        [Test]
        public void DamagedPrimaryButIntactBackup_RestoresPreviousSave()
        {
            _storage.SetRaw("slot_1", SaveFileVariant.Primary, "{\"truncated");
            var result = _service.Load("slot_1");
            Assert.That(result.Success, Is.True, result.ErrorMessage);
            Assert.That(result.Source, Is.EqualTo(SaveFileVariant.Backup));
            Assert.That(_a.Value, Is.EqualTo(10));
            Assert.That(_b.Value, Is.EqualTo(20));
        }

        [Test]
        public void ParticipantThatThrowsOnRestore_DoesNotBlockOthersAndIsReported()
        {
            _a.ThrowOnRestore = true;
            SaveOperationResult result = null;
            Assert.DoesNotThrow(() => result = _service.Load("slot_1"));
            Assert.That(_b.Value, Is.EqualTo(21), "other systems must still be restored");
            Assert.That(result.FailedParticipants, Does.Contain("qa.a"));
        }

        [Test]
        public void UnknownSlot_FailsWithoutTouchingState()
        {
            var result = _service.Load("slot_9");
            Assert.That(result.Success, Is.False);
            Assert.That(_a.Value, Is.EqualTo(99));
        }

        [TestCase("../escape")]
        [TestCase("")]
        [TestCase("Slot With Spaces")]
        public void InvalidSlotIdsAreRejectedNotWrittenToDisk(string slot)
        {
            SaveOperationResult result = null;
            try
            {
                result = _service.Save(slot, new SaveMetadata("qa", "", 0));
            }
            catch (ArgumentException)
            {
                return; // rejecting by exception at the API boundary is acceptable
            }
            Assert.That(result.Success, Is.False, "invalid slot id '" + slot + "' must not be accepted");
        }

        [Test]
        public void ParticipantWithoutDataInSave_GetsDefaults()
        {
            var late = new Participant("qa.late", 5) { Text = "changed" };
            _service.Register(late);
            var result = _service.Load("slot_1");
            Assert.That(result.Success, Is.True);
            Assert.That(late.Value, Is.EqualTo(-1), "a system missing from the save must reset to defaults, not keep stale state");
            Assert.That(late.Text, Is.EqualTo("default"));
        }
    }
}
