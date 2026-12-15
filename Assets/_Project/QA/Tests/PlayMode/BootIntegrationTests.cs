// THE HOLLOW BELOW - M0 integration tests (Owner: qa-integration, Q-01 example + Q-05). Not executed in Unity yet.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using HollowBelow.Contracts.Audio;
using HollowBelow.Contracts.Coupling;
using HollowBelow.Contracts.Inventory;
using HollowBelow.Contracts.Localization;
using HollowBelow.Contracts.Performance;
using HollowBelow.Contracts.Player;
using HollowBelow.Contracts.Puzzles;
using HollowBelow.Contracts.Rendering;
using HollowBelow.Contracts.Story;
using HollowBelow.Contracts.Testing;
using HollowBelow.Contracts.World;
using HollowBelow.Core.Engine;
using HollowBelow.Core.Events;
using HollowBelow.Core.Flow;
using HollowBelow.Core.Save;
using HollowBelow.Core.Services;
using HollowBelow.Core.Settings;
using HollowBelow.Core.Ticking;
using NUnit.Framework;
using UnityEngine.TestTools;

namespace HollowBelow.QA.Tests
{
    public class BootIntegrationTests
    {
        /// <summary>Service catalog, docs/ARCHITECTURE.md §5.3 (components such as IInteractable/IDamageable excluded).</summary>
        private static readonly Type[] RequiredServices =
        {
            typeof(IEventBus), typeof(ITickScheduler), typeof(IGameStateService), typeof(ISaveService), typeof(ISettingsService),
            typeof(IInventoryService), typeof(IPlayerLocator), typeof(IPlayerSpawner), typeof(IPlayerInputLock),
            typeof(IStoryState), typeof(IAudioCueService), typeof(ILocalizationService),
            typeof(ILevelStreamingService), typeof(ISpawnPointRegistry), typeof(IPowerGridService),
            typeof(IQualityService), typeof(IPerformanceMonitor),
            typeof(ICouplingState), typeof(IHumField), typeof(IPuzzleQuery), typeof(IWorldLayoutQuery),
            typeof(IEnemySpawnMarkers), // world-environment W-11 (#98)
        };

        [SetUp]
        public void SetUp() => GameTestHost.Boot();

        [TearDown]
        public void TearDown() => GameTestHost.Shutdown();

        [Test]
        public void EveryCatalogServiceIsRegisteredAfterBoot()
        {
            MethodInfo isRegistered = typeof(IServiceRegistry).GetMethod(nameof(IServiceRegistry.IsRegistered));
            var missing = new List<string>();
            foreach (Type contract in RequiredServices)
            {
                bool ok = (bool)isRegistered.MakeGenericMethod(contract).Invoke(Game.Services, null);
                if (!ok) missing.Add(contract.FullName);
            }
            Assert.That(missing, Is.Empty, "contracts without a registered implementation after boot");
        }

        [Test]
        public void ContractCanBeReplacedByFakeAndRestored()
        {
            Assert.That(Game.Services.TryResolve(out IPerformanceMonitor original), Is.True);
            var fake = new FakePerformanceMonitor();
            using (GameTestHost.Replace<IPerformanceMonitor>(fake))
            {
                Assert.That(Game.Services.Resolve<IPerformanceMonitor>(), Is.SameAs(fake));
            }
            Assert.That(Game.Services.Resolve<IPerformanceMonitor>(), Is.SameAs(original));
        }

        [Test]
        public void SaveAndLoadSmokeAcrossAllRegisteredSystems()
        {
            var save = Game.Services.Resolve<ISaveService>();
            const string slot = "qa_smoke";
            try
            {
                SaveOperationResult saved = save.Save(slot, new SaveMetadata("qa smoke", string.Empty, 0));
                Assert.That(saved.Success, Is.True, saved.ErrorMessage);
                Assert.That(saved.FailedParticipants, Is.Empty, "systems failed to capture their state");
                SaveOperationResult loaded = save.Load(slot);
                Assert.That(loaded.Success, Is.True, loaded.ErrorMessage);
                Assert.That(loaded.FailedParticipants, Is.Empty, "systems failed to restore their state");
            }
            finally
            {
                save.DeleteSlot(slot);
            }
        }

        /// <summary>
        /// Q-05 chain: a story trigger published through the contract event starts the story sequence, which advances
        /// the chapter (ChapterChanged). Uses the CH03 Watcher introduction (Story/Content/Dialogue/ch03_quiet_rooms.hollow).
        /// </summary>
        [UnityTest]
        public IEnumerator StoryTriggerStartsSequenceAndAdvancesChapter()
        {
            var story = Game.Services.Resolve<IStoryState>();
            story.SetFlag("flag.played.ch03_watcher_intro", false);
            var chapters = new List<string>();
            using (Game.Events.Subscribe<ChapterChanged>(e => chapters.Add(e.ChapterId)))
            {
                Game.Events.Publish(new StoryTriggerActivated("trigger.l2_observation_watcher"));
                for (int i = 0; i < 180 && chapters.Count == 0; i++) yield return null;
            }
            Assert.That(chapters, Does.Contain("chapter.ch03_quiet_rooms"),
                "trigger -> StoryDirector -> sequence -> chapter chain did not run");
        }

        [UnityTest]
        public IEnumerator ShutdownLeavesNoGlobalState()
        {
            yield return null;
            GameTestHost.Shutdown();
            Assert.That(Game.IsReady, Is.False);
            Assert.That(GameBootstrap.IsBooted, Is.False);
            GameTestHost.Boot();
            Assert.That(Game.IsReady, Is.True, "the game must be bootable again after shutdown");
        }
    }
}
