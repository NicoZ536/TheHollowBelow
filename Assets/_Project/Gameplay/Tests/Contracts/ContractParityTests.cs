using System;
using HollowBelow.AI;
using HollowBelow.AI.Brain;
using HollowBelow.AI.Horror;
using HollowBelow.Contracts.Coupling;
using HollowBelow.Contracts.Flow;
using HollowBelow.Contracts.Health;
using HollowBelow.Contracts.Ids;
using HollowBelow.Contracts.Interaction;
using HollowBelow.Contracts.Inventory;
using HollowBelow.Contracts.Perception;
using HollowBelow.Contracts.Settings;
using HollowBelow.Gameplay.Player;
using HollowBelow.Gameplay.Progression;
using NUnit.Framework;

namespace HollowBelow.Gameplay.ContractTests
{
    /// <summary>
    /// The engine-free domain mirrors (Gameplay/Domain/Common/DomainPorts.cs and constants) must stay identical to the
    /// Contracts they are converted to 1:1 in the Runtime layer. Runs in the .NET harness and as Unity EditMode test.
    /// </summary>
    public sealed class ContractParityTests
    {
        private static void AssertSameEnum<TDomain, TContract>() where TDomain : struct, Enum where TContract : struct, Enum
        {
            string[] domainNames = Enum.GetNames(typeof(TDomain));
            foreach (string name in domainNames)
            {
                Assert.That(Enum.IsDefined(typeof(TContract), name), Is.True, typeof(TContract).Name + " lacks " + name);
                Assert.That(Convert.ToInt32(Enum.Parse(typeof(TContract), name)), Is.EqualTo(Convert.ToInt32(Enum.Parse(typeof(TDomain), name))),
                    typeof(TDomain).Name + "." + name);
            }
        }

        [Test]
        public void InteractionEnumsMatch()
        {
            AssertSameEnum<InteractKind, InteractionKind>();
            AssertSameEnum<InteractOutcome, InteractionResult>();
            Assert.That(Enum.GetNames(typeof(InteractKind)).Length, Is.EqualTo(Enum.GetNames(typeof(InteractionKind)).Length));
        }

        [Test]
        public void InventoryHealthPerceptionEnumsMatch()
        {
            AssertSameEnum<ItemChangeKind, InventoryChangeKind>();
            AssertSameEnum<DamageKind, DamageType>();
            AssertSameEnum<InjuryKinds, InjuryFlags>();
            AssertSameEnum<NoiseKind, NoiseCategory>();
            AssertSameEnum<ThreatTier, ThreatLevel>();
        }

        [Test]
        public void EnemyStatesAndPacingPhasesMatch()
        {
            AssertSameEnum<EnemyStateId, EnemyBehaviourState>();
            AssertSameEnum<PacingPhase, TensionPhase>();
        }

        [Test]
        public void PuzzleMirrorsMatch()
        {
            AssertSameEnum<Puzzles.AnalysisFilterBand, HollowBelow.Contracts.Puzzles.AudioFilterBand>();
        }

        [Test]
        public void SaveSlotsAndSettingKeysMatch()
        {
            Assert.That(CheckpointService.AutosaveSlot, Is.EqualTo(SaveSlots.Autosave));
            Assert.That(CheckpointService.CheckpointSlot, Is.EqualTo(SaveSlots.Checkpoint));
            Assert.That(CheckpointService.ManualSlotCount, Is.EqualTo(SaveSlots.ManualSlotCount));
            for (int i = 1; i <= SaveSlots.ManualSlotCount; i++)
            {
                Assert.That(CheckpointService.ManualSlotId(i), Is.EqualTo(SaveSlots.Manual(i)));
            }

            Assert.That(DifficultyService.DefaultSettingKey, Is.EqualTo(SettingKeys.Difficulty));
        }

        [Test]
        public void CouplingThresholdMatches()
        {
            Assert.That(EnemyEnvironment.ChoirPerceivesPlayerThreshold, Is.EqualTo(CouplingThresholds.ChoirPerceivesPlayer));
        }

        [Test]
        public void EverySurfaceIdHasAcousticsAndCreaturesUseCanonIds()
        {
            foreach (System.Reflection.FieldInfo field in typeof(SurfaceIds).GetFields())
            {
                if (field.FieldType != typeof(string))
                {
                    continue; // e.g. an "All" list
                }

                var id = (string)field.GetValue(null);
                Assert.That(SurfaceAcoustics.SurfaceFromMaterialName("PM_" + id.Substring("surface.".Length)), Is.EqualTo(id), "surface " + id);
            }

            Assert.That(new[] { EnemyIds.Listener, EnemyIds.Watcher, EnemyIds.Hunter },
                Is.EquivalentTo(new[] { "enemy.listener", "enemy.watcher", "enemy.hunter" }));
        }
    }
}
