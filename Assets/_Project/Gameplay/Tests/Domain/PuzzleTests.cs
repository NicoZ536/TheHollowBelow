using HollowBelow.Contracts.Story;
using HollowBelow.Core.Events;
using HollowBelow.Gameplay.Documents;
using HollowBelow.Gameplay.Doors;
using HollowBelow.Gameplay.Items;
using HollowBelow.Gameplay.Progression;
using HollowBelow.Gameplay.Puzzles;
using NUnit.Framework;
using UnityEngine;

namespace HollowBelow.Gameplay.Tests
{
    public sealed class FakeStoryState : IStoryState
    {
        private readonly System.Collections.Generic.Dictionary<string, bool> _flags = new System.Collections.Generic.Dictionary<string, bool>();
        private readonly System.Collections.Generic.Dictionary<string, int> _counters = new System.Collections.Generic.Dictionary<string, int>();
        public bool GetFlag(string flagId) => _flags.TryGetValue(flagId, out bool v) && v;
        public void SetFlag(string flagId, bool value) => _flags[flagId] = value;
        public int GetCounter(string counterId) => _counters.TryGetValue(counterId, out int v) ? v : 0;
        public void SetCounter(string counterId, int value) => _counters[counterId] = value;
    }

    public sealed class PuzzleTests
    {
        private sealed class FixedDifficulty : IDifficultyService
        {
            public FixedDifficulty(DifficultyLevel level) { Current = DifficultyProfile.For(level); }
            public DifficultyProfile Current { get; private set; }
            public void SetLevel(DifficultyLevel level) => Current = DifficultyProfile.For(level);
        }

        private EventBus _bus;
        private FakePowerGrid _power;
        private OpenableRegistry _openables;
        private FakeStoryState _story;
        private KnowledgeLog _knowledge;
        private PuzzleRegistry _registry;
        private Inventory _inventory;

        [SetUp]
        public void SetUp()
        {
            _bus = new EventBus();
            _power = new FakePowerGrid();
            _openables = new OpenableRegistry();
            _story = new FakeStoryState();
            _knowledge = new KnowledgeLog(_bus);
            _registry = new PuzzleRegistry(new PuzzleEffectContext(_bus, _power, _openables, _story, _knowledge));
            var catalog = new ItemCatalog();
            BaseItems.RegisterInto(catalog);
            _inventory = new Inventory(catalog, _bus);
        }

        [Test]
        public void FuseBoxRequiresAllFusesThenPowersGridAndUnlocksDoor()
        {
            var door = new OpenableModel("door.z4_generator", OpenableKind.Door, Vector3.zero, null) { Lock = OpenableLock.Sealed };
            _openables.Register(door);
            var outcome = new PuzzleOutcome();
            outcome.PowerGridsOn.Add("grid.z4_main");
            outcome.UnlockOpenables.Add("door.z4_generator");
            outcome.StoryFlags.Add("flag.power_restored_z4");
            var box = new FuseBoxPuzzle("puzzle.z4_fusebox", new[] { FuseSlotState.Good, FuseSlotState.Burnt, FuseSlotState.Empty }, outcome);
            _registry.Register(box);
            using var solved = new EventRecorder<PuzzleSolved>(_bus);

            PuzzleFeedback spark = box.ThrowMainBreaker();
            Assert.That(spark.Accepted, Is.False);
            Assert.That(spark.NoiseRadius, Is.GreaterThan(5f), "sparking attracts creatures");
            Assert.That(box.InsertFuse(1, _inventory).MessageKey, Is.EqualTo("puzzle.hint.remove_burnt_fuse"));
            Assert.That(box.RemoveBurnt(1).Accepted, Is.True);
            Assert.That(box.InsertFuse(1, _inventory).MessageKey, Is.EqualTo("puzzle.hint.missing_fuse"));
            _inventory.TryAdd(ItemIds.Fuse, 2);
            Assert.That(box.InsertFuse(1, _inventory).Accepted, Is.True);
            Assert.That(box.InsertFuse(2, _inventory).Accepted, Is.True);
            Assert.That(_inventory.HasItem(ItemIds.Fuse), Is.False);
            Assert.That(box.ThrowMainBreaker().Accepted, Is.True);

            Assert.That(box.IsSolved, Is.True);
            Assert.That(_power.IsPowered("grid.z4_main"), Is.True);
            Assert.That(door.Lock, Is.EqualTo(OpenableLock.None));
            Assert.That(_story.GetFlag("flag.power_restored_z4"), Is.True);
            Assert.That(solved.Events.Count, Is.EqualTo(1));
        }

        [Test]
        public void PowerRoutingOverloadsAboveCapacity()
        {
            var circuits = new[]
            {
                new PowerCircuit { Id = "lights", PowerGridId = "grid.lights", LoadKw = 30f, StartsOn = true },
                new PowerCircuit { Id = "ventilation", PowerGridId = "grid.vent", LoadKw = 50f, StartsOn = true },
                new PowerCircuit { Id = "elevator", PowerGridId = "grid.elevator", LoadKw = 60f, Required = true }
            };
            var puzzle = new PowerRoutingPuzzle("puzzle.z5_generator", 100f, circuits, null);
            _registry.Register(puzzle);

            puzzle.Toggle(2);
            PuzzleFeedback overload = puzzle.StartGenerator();
            Assert.That(overload.Accepted, Is.False);
            Assert.That(overload.NoiseRadius, Is.GreaterThan(10f));
            Assert.That(puzzle.IsCoolingDown, Is.True);
            Assert.That(puzzle.StartGenerator().MessageKey, Is.EqualTo("puzzle.hint.generator_cooling"));

            puzzle.Tick(10f);
            puzzle.Toggle(1); // ventilation off -> 90 kW
            Assert.That(puzzle.StartGenerator().Accepted, Is.True);
            Assert.That(puzzle.IsSolved, Is.True);
            Assert.That(_power.IsPowered("grid.elevator"), Is.True);
            Assert.That(_power.IsPowered("grid.vent"), Is.False);

            puzzle.Toggle(1); // live overload trips the generator
            Assert.That(puzzle.GeneratorRunning, Is.False);
            Assert.That(_power.IsPowered("grid.elevator"), Is.False);
        }

        [Test]
        public void CodeLockAcceptsCorrectCodeAndLocksOutOnHard()
        {
            var keypad = new CodeLockPuzzle("puzzle.lab_keypad", "4071", new[] { "info.code_part1", "info.code_part2" }, new FixedDifficulty(DifficultyLevel.Hard), null);
            _registry.Register(keypad);
            _knowledge.Unlock("info.code_part1");
            Assert.That(keypad.KnownFragments(_knowledge), Is.EqualTo(1));

            for (int attempt = 0; attempt < 3; attempt++)
            {
                foreach (int d in new[] { 1, 2, 3, 4 })
                {
                    keypad.PressDigit(d);
                }

                keypad.Submit();
            }

            Assert.That(keypad.IsLockedOut, Is.True);
            Assert.That(keypad.PressDigit(4).Accepted, Is.False);
            keypad.Tick(25f);
            foreach (int d in new[] { 4, 0, 7, 1 })
            {
                Assert.That(keypad.PressDigit(d).Accepted, Is.True);
            }

            Assert.That(keypad.PressDigit(9).Accepted, Is.False, "entry is limited to the code length");
            Assert.That(keypad.Submit().Accepted, Is.True);
            Assert.That(keypad.IsSolved, Is.True);
        }

        [Test]
        public void CodeLockNeverLocksOutOnStandard()
        {
            var keypad = new CodeLockPuzzle("puzzle.keypad_b", "11", null, new FixedDifficulty(DifficultyLevel.Standard), null);
            for (int i = 0; i < 10; i++)
            {
                keypad.PressDigit(2);
                keypad.Submit();
            }

            Assert.That(keypad.IsLockedOut, Is.False);
            Assert.Throws<System.ArgumentException>(() => new CodeLockPuzzle("puzzle.bad", "12a4", null, null, null));
        }

        [Test]
        public void TerminalLoginClearanceAndObjective()
        {
            var journal = new DocumentJournal(_bus);
            var door = new OpenableModel("door.archive", OpenableKind.Door, Vector3.zero, null) { Lock = OpenableLock.Sealed };
            _openables.Register(door);
            var unlock = new TerminalEntry { Id = "release_archive", RequiredClearance = 2, IsObjective = true };
            unlock.Effects.UnlockOpenables.Add("door.archive");
            var logs = new TerminalEntry { Id = "read_logs", RequiredClearance = 1, RevealsDocumentId = "doc.terminal_log_07", SingleUse = false };
            var terminal = new TerminalPuzzle("puzzle.archive_terminal",
                new[] { new TerminalAccount { User = "dr.hale", Password = "Ostara-19", Clearance = 2 }, new TerminalAccount { User = "tech", Password = "tech", Clearance = 1 } },
                new[] { unlock, logs }, journal, null);
            _registry.Register(terminal);

            Assert.That(terminal.Login("DR.HALE", "ostara-19").Accepted, Is.False, "password is case sensitive");
            Assert.That(terminal.Login("tech", "tech").Accepted, Is.True);
            Assert.That(terminal.Execute("release_archive").MessageKey, Is.EqualTo("terminal.insufficient_clearance"));
            Assert.That(terminal.Execute("read_logs").Accepted, Is.True);
            Assert.That(journal.IsCollected("doc.terminal_log_07"), Is.True);
            terminal.Logout();
            Assert.That(terminal.Login(" Dr.Hale ", "Ostara-19").Accepted, Is.True);
            Assert.That(terminal.Execute("release_archive").Accepted, Is.True);
            Assert.That(terminal.IsSolved, Is.True);
            Assert.That(door.Lock, Is.EqualTo(OpenableLock.None));
            Assert.That(terminal.Execute("release_archive").Accepted, Is.False, "single use");
        }

        [Test]
        public void TerminalLocksOutAfterRepeatedFailures()
        {
            var terminal = new TerminalPuzzle("puzzle.t2", new[] { new TerminalAccount() }, null, null, null) { MaxFailedLogins = 2, LockoutSeconds = 5f };
            terminal.Login("x", "y");
            terminal.Login("x", "y");
            Assert.That(terminal.Screen, Is.EqualTo(TerminalScreen.LockedOut));
            Assert.That(terminal.Login("user", "password").Accepted, Is.False);
            terminal.Tick(6f);
            Assert.That(terminal.Login("user", "password").Accepted, Is.True);
        }

        [Test]
        public void AudioAnalysisClarityGrowsTowardsSolution()
        {
            var outcome = new PuzzleOutcome();
            outcome.KnowledgeIds.Add("info.tape_code");
            var puzzle = new AudioAnalysisPuzzle("puzzle.tape_03", "vo.tape_03", 0, AudioFilterBand.BandPass, true, outcome);
            _registry.Register(puzzle);
            float start = puzzle.Clarity01;
            puzzle.SetReversed(true);
            float reversed = puzzle.Clarity01;
            puzzle.SetBand(AudioFilterBand.BandPass);
            float band = puzzle.Clarity01;
            Assert.That(reversed, Is.GreaterThan(start));
            Assert.That(band, Is.GreaterThan(reversed));
            Assert.That(puzzle.Confirm().Accepted, Is.False);
            puzzle.SetSpeedIndex(0);
            Assert.That(puzzle.Clarity01, Is.EqualTo(1f).Within(1e-4f));
            Assert.That(puzzle.Confirm().Accepted, Is.True);
            Assert.That(_knowledge.IsUnlocked("info.tape_code"), Is.True);
        }

        [Test]
        public void RepairStepsMustBeDoneInOrderWithParts()
        {
            var steps = new[]
            {
                new RepairStep { Id = "open_panel", RequiredItemId = ItemIds.Screwdriver },
                new RepairStep { Id = "replace_gear", RequiredItemId = ItemIds.Gear, ConsumesItem = true },
                new RepairStep { Id = "crank" }
            };
            var repair = new MechanicalRepairPuzzle("puzzle.lift_winch", steps, null);
            Assert.That(repair.PerformCurrentStep(_inventory).Accepted, Is.False);
            _inventory.TryAdd(ItemIds.Screwdriver);
            _inventory.TryAdd(ItemIds.Gear);
            Assert.That(repair.PerformCurrentStep(_inventory).Accepted, Is.True);
            Assert.That(repair.CurrentStep.Id, Is.EqualTo("replace_gear"));
            repair.PerformCurrentStep(_inventory);
            Assert.That(_inventory.HasItem(ItemIds.Gear), Is.False);
            Assert.That(_inventory.HasItem(ItemIds.Screwdriver), Is.True, "tools are kept");
            repair.PerformCurrentStep(_inventory);
            Assert.That(repair.IsSolved, Is.True);

            var restored = new MechanicalRepairPuzzle("puzzle.lift_winch", steps, null);
            SaveRoundTrip.Copy(repair, restored);
            Assert.That(restored.IsSolved, Is.True);
            Assert.That(restored.CurrentStep, Is.Null);
        }

        [Test]
        public void AccessControlNeedsPowerAndSufficientKeycardOrBypass()
        {
            var reader = new AccessControlPuzzle("puzzle.ward_reader", 2, "grid.z2", _power, null);
            _registry.Register(reader);
            _inventory.TryAdd(ItemIds.KeycardLevel3);
            Assert.That(reader.Swipe(_inventory).MessageKey, Is.EqualTo("puzzle.hint.no_power"));
            _power.SetPowered("grid.z2", true);
            Assert.That(reader.Swipe(_inventory).Accepted, Is.True, "level 3 opens level 2 readers");

            var other = new AccessControlPuzzle("puzzle.lab_reader", 3, "grid.z2", _power, null);
            var inv2 = new Inventory(new ItemCatalogWithBase(), null);
            inv2.TryAdd(ItemIds.KeycardLevel1);
            Assert.That(other.Swipe(inv2).MessageKey, Is.EqualTo("puzzle.hint.keycard_level"));
            Assert.That(other.CanBypass(inv2), Is.False);
            inv2.TryAdd(ItemIds.WireCutter);
            inv2.TryAdd(ItemIds.CopperWire);
            Assert.That(other.Bypass(inv2).NoiseRadius, Is.GreaterThan(5f));
            Assert.That(other.IsSolved, Is.True);
            Assert.That(inv2.HasItem(ItemIds.CopperWire), Is.False);
        }

        [Test]
        public void SolvedPuzzleRestoresWithoutReapplyingOutcome()
        {
            var outcome = new PuzzleOutcome();
            outcome.StoryTriggers.Add("trigger.fuse_done");
            var box = new FuseBoxPuzzle("puzzle.fb", new[] { FuseSlotState.Good }, outcome);
            _registry.Register(box);
            using var triggers = new EventRecorder<StoryTriggerActivated>(_bus);
            box.ThrowMainBreaker();
            var copy = new FuseBoxPuzzle("puzzle.fb", new[] { FuseSlotState.Empty }, outcome);
            _registry.Register(copy);
            SaveRoundTrip.Copy(box, copy);
            Assert.That(copy.IsSolved, Is.True);
            Assert.That(copy.GetSlot(0), Is.EqualTo(FuseSlotState.Good));
            Assert.That(triggers.Events.Count, Is.EqualTo(1));
        }

        private sealed class ItemCatalogWithBase : IItemCatalog
        {
            private readonly ItemCatalog _inner = new ItemCatalog();
            public ItemCatalogWithBase() { BaseItems.RegisterInto(_inner); }
            public bool TryGet(string itemId, out ItemDefinition definition) => _inner.TryGet(itemId, out definition);
            public bool Contains(string itemId) => _inner.Contains(itemId);
            public System.Collections.Generic.IEnumerable<ItemDefinition> All => _inner.All;
        }
    }
}
