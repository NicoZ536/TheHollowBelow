using System;
using HollowBelow.Core.Events;
using HollowBelow.Core.Save;
using HollowBelow.Gameplay.Items;
using HollowBelow.Gameplay.Progression;
using NUnit.Framework;

namespace HollowBelow.Gameplay.Tests
{
    public sealed class CheckpointTests
    {
        private sealed class Safety : ISaveSafetyQuery
        {
            public bool CanSaveNow { get; set; } = true;
            public string CurrentZoneId => "zone.z1_entrance";
        }

        private sealed class Difficulty : IDifficultyService
        {
            public DifficultyProfile Current { get; private set; } = DifficultyProfile.For(DifficultyLevel.Standard);
            public void SetLevel(DifficultyLevel level) => Current = DifficultyProfile.For(level);
        }

        private EventBus _bus;
        private SaveService _saves;
        private Difficulty _difficulty;
        private ProgressionState _progress;
        private Safety _safety;
        private CheckpointService _checkpoints;
        private DateTime _now;

        [SetUp]
        public void SetUp()
        {
            _bus = new EventBus();
            _now = new DateTime(2026, 12, 15, 10, 0, 0, DateTimeKind.Utc);
            _saves = new SaveService(new MemorySaveStorage(), _bus, "0.1.0", () => _now);
            _difficulty = new Difficulty();
            _progress = new ProgressionState(_difficulty);
            _saves.Register(_progress);
            _safety = new Safety();
            _checkpoints = new CheckpointService(_saves, _bus, _difficulty, _progress, _safety);
        }

        [TearDown]
        public void TearDown() => _checkpoints.Dispose();

        [Test]
        public void AutosaveWaitsUntilThreatIsGone()
        {
            _bus.Publish(new ThreatTierChanged(ThreatTier.None, ThreatTier.Hunting));
            _checkpoints.RequestAutosave("test", false);
            _checkpoints.Tick(1f);
            Assert.That(_saves.GetSlotIds(), Is.Empty);
            Assert.That(_checkpoints.HasPendingAutosave, Is.True);
            _bus.Publish(new ThreatTierChanged(ThreatTier.Hunting, ThreatTier.Suspicious));
            _checkpoints.Tick(1f);
            Assert.That(_saves.GetSlotIds(), Does.Contain(CheckpointService.AutosaveSlot));
        }

        [Test]
        public void AutosavesRespectMinimumInterval()
        {
            _checkpoints.RequestAutosave("a", false);
            _checkpoints.Tick(0.1f);
            Assert.That(_saves.TryGetSlotInfo(CheckpointService.AutosaveSlot, out SaveSlotInfo first), Is.True);
            _now = _now.AddMinutes(1);
            _checkpoints.RequestAutosave("b", false);
            _checkpoints.Tick(10f);
            _saves.TryGetSlotInfo(CheckpointService.AutosaveSlot, out SaveSlotInfo still);
            Assert.That(still.Label, Is.EqualTo("a"), "throttled");
            _checkpoints.Tick(100f);
            _saves.TryGetSlotInfo(CheckpointService.AutosaveSlot, out SaveSlotInfo later);
            Assert.That(later.Label, Is.EqualTo("b"));
        }

        [Test]
        public void CheckpointsWriteTheCheckpointSlotOncePerId()
        {
            _checkpoints.OnCheckpointReached("checkpoint.z2_before_chase", true);
            _checkpoints.Tick(0.1f);
            Assert.That(_saves.GetSlotIds(), Does.Contain(CheckpointService.CheckpointSlot));
            Assert.That(_saves.GetSlotIds(), Does.Not.Contain(CheckpointService.AutosaveSlot));
            _checkpoints.OnCheckpointReached("checkpoint.z2_before_chase", true);
            Assert.That(_checkpoints.HasPendingAutosave, Is.False);
            _checkpoints.OnChapterChanged("chapter.ch02_room_tone");
            _checkpoints.Tick(0.1f);
            Assert.That(_saves.GetSlotIds(), Does.Contain(CheckpointService.AutosaveSlot));
        }

        [Test]
        public void StoryBeatsForceSaveAndAreRecordedOnce()
        {
            _checkpoints.RequestAutosave("a", false);
            _checkpoints.Tick(0.1f);
            _checkpoints.OnStoryBeat("beat.act1_distress_call");
            _checkpoints.OnStoryBeat("beat.act1_distress_call");
            _checkpoints.Tick(0.1f);
            Assert.That(_saves.TryGetSlotInfo(CheckpointService.AutosaveSlot, out SaveSlotInfo info) && info.Label == "beat.act1_distress_call", Is.True, "beats ignore the interval");
            Assert.That(_progress.ReachedBeats.Count, Is.EqualTo(1));
        }

        [Test]
        public void NoAutosaveWhileUnsafeOrDead()
        {
            _safety.CanSaveNow = false;
            _checkpoints.RequestAutosave("cutscene", true);
            _checkpoints.Tick(1f);
            Assert.That(_saves.GetSlotIds(), Is.Empty);
            _safety.CanSaveNow = true;
            _bus.Publish(new PlayerKilled(DamageKind.Bite, 1));
            _checkpoints.Tick(1f);
            Assert.That(_saves.GetSlotIds(), Is.Empty, "pending save dropped on death");
            Assert.That(_progress.Deaths, Is.EqualTo(1));
        }

        [Test]
        public void ManualSaveOnHardConsumesTapeReel()
        {
            var catalog = new ItemCatalog();
            BaseItems.RegisterInto(catalog);
            var inv = new Inventory(catalog, null);
            _difficulty.SetLevel(DifficultyLevel.Hard);
            Assert.That(_checkpoints.ManualSave(1, "savepoint.z1_office", inv), Is.EqualTo(ManualSaveResult.MissingItem));
            inv.TryAdd(ItemIds.TapeReel, 2);
            Assert.That(_checkpoints.ManualSave(1, "savepoint.z1_office", inv), Is.EqualTo(ManualSaveResult.Saved));
            Assert.That(inv.GetCount(ItemIds.TapeReel), Is.EqualTo(1));
            _bus.Publish(new ThreatTierChanged(ThreatTier.None, ThreatTier.Searching));
            Assert.That(_checkpoints.ManualSave(2, "savepoint.z1_office", inv), Is.EqualTo(ManualSaveResult.UnsafeThreat));
            Assert.That(_checkpoints.ManualSave(0, "x", inv), Is.EqualTo(ManualSaveResult.InvalidSlot));
        }

        [Test]
        public void DeathCountSurvivesTheFlowReloadingACheckpoint()
        {
            _checkpoints.OnCheckpointReached("checkpoint.z2_before_chase", true);
            _checkpoints.Tick(1f);
            Assert.That(_progress.Deaths, Is.Zero);

            _bus.Publish(new PlayerKilled(DamageKind.Bite, 1));
            Assert.That(_progress.Deaths, Is.EqualTo(1));

            // The lead session flow loads the newest slot (SaveService publishes LoadCompleted).
            Assert.That(_saves.Load(CheckpointService.CheckpointSlot).Success, Is.True);
            Assert.That(_progress.Deaths, Is.EqualTo(1), "death +1 kept although the save had 0");

            _bus.Publish(new PlayerKilled(DamageKind.Bite, 1));
            _saves.Load(CheckpointService.CheckpointSlot);
            Assert.That(_progress.Deaths, Is.EqualTo(2));
            Assert.That(_checkpoints.HasPendingAutosave, Is.False);
        }

        [Test]
        public void DeathCarryIsAppliedOnlyOnceAndOnlyAfterADeath()
        {
            _checkpoints.OnCheckpointReached("checkpoint.a", true);
            _checkpoints.Tick(1f);
            _bus.Publish(new PlayerKilled(DamageKind.Bite, 1));
            Assert.That(_saves.Load(CheckpointService.CheckpointSlot).Success, Is.True);
            Assert.That(_progress.Deaths, Is.EqualTo(1));

            // A later load without a new death (e.g. from the main menu) restores the saved value.
            Assert.That(_saves.Load(CheckpointService.CheckpointSlot).Success, Is.True);
            Assert.That(_progress.Deaths, Is.Zero);
        }

        [Test]
        public void NextManualSlotFillsEmptySlotsThenOverwritesOldest()
        {
            Assert.That(_checkpoints.NextManualSlot(), Is.EqualTo(1));
            for (int i = 1; i <= CheckpointService.ManualSlotCount; i++)
            {
                _now = _now.AddMinutes(1);
                Assert.That(_checkpoints.ManualSave(_checkpoints.NextManualSlot(), "savepoint.a", null), Is.EqualTo(ManualSaveResult.Saved));
            }

            Assert.That(_checkpoints.NextManualSlot(), Is.EqualTo(1), "all full: oldest first");
        }

        [Test]
        public void ProgressionRestoresDifficultyOfTheSave()
        {
            _difficulty.SetLevel(DifficultyLevel.Hard);
            _checkpoints.RequestAutosave("x", true);
            _checkpoints.Tick(1f);
            _difficulty.SetLevel(DifficultyLevel.Story);
            Assert.That(_saves.Load(CheckpointService.AutosaveSlot).Success, Is.True);
            Assert.That(_difficulty.Current.Level, Is.EqualTo(DifficultyLevel.Hard));
        }
    }
}
