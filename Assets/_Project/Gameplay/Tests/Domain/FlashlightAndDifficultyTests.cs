using HollowBelow.Contracts.Settings;
using HollowBelow.Core.Events;
using HollowBelow.Core.Save;
using HollowBelow.Core.Settings;
using HollowBelow.Gameplay.Player;
using HollowBelow.Gameplay.Progression;
using NUnit.Framework;

namespace HollowBelow.Gameplay.Tests
{
    public sealed class FlashlightAndDifficultyTests
    {
        [Test]
        public void FlashlightDrainsAndDiesThenBatteryRestores()
        {
            var light = new FlashlightModel(new FlashlightConfig { BatteryLifeSeconds = 10f }, null);
            light.SetOn(true);
            light.Tick(0.1f);
            Assert.That(light.Intensity01, Is.EqualTo(1f));
            for (int i = 0; i < 120; i++)
            {
                light.Tick(0.1f);
            }

            Assert.That(light.IsDepleted, Is.True);
            Assert.That(light.Intensity01, Is.Zero);
            Assert.That(light.IsEmittingLight, Is.False);
            light.InsertFreshBattery();
            light.Tick(0.1f);
            Assert.That(light.IsEmittingLight, Is.True);
        }

        [Test]
        public void LowBatteryDimsAndFlickers()
        {
            var light = new FlashlightModel(new FlashlightConfig { BatteryLifeSeconds = 100f }, null);
            light.SetOn(true);
            for (int i = 0; i < 920; i++)
            {
                light.Tick(0.1f);
            }

            float min = 1f, max = 0f;
            for (int i = 0; i < 150; i++)
            {
                light.Tick(0.02f);
                min = System.Math.Min(min, light.Intensity01);
                max = System.Math.Max(max, light.Intensity01);
            }

            Assert.That(max, Is.LessThan(1f));
            Assert.That(max - min, Is.GreaterThan(0.05f), "visible flicker");
        }

        [Test]
        public void ForcedOutageDarkensEvenWhenOn()
        {
            var light = new FlashlightModel(null, null);
            light.SetOn(true);
            light.ForceOff(1f);
            light.Tick(0.1f);
            Assert.That(light.Intensity01, Is.Zero);
            light.Tick(1f);
            Assert.That(light.Intensity01, Is.EqualTo(1f));
        }

        [Test]
        public void DifficultyFollowsSettingAndPublishes()
        {
            var bus = new EventBus();
            var settings = new SettingsService(new MemorySaveStorage(), bus);
            var difficulty = new DifficultyService(bus, settings);
            using var changes = new EventRecorder<DifficultyChanged>(bus);
            Assert.That(difficulty.Current.Level, Is.EqualTo(DifficultyLevel.Standard));
            settings.SetInt(SettingKeys.Difficulty, 2);
            Assert.That(difficulty.Current.Level, Is.EqualTo(DifficultyLevel.Hard));
            Assert.That(changes.Events.Count, Is.EqualTo(1));
            Assert.That(difficulty.Current.ManualSaveRequiresItem, Is.True);
        }

        [Test]
        public void ProfilesAreOrderedByChallenge()
        {
            DifficultyProfile s = DifficultyProfile.For(DifficultyLevel.Story);
            DifficultyProfile n = DifficultyProfile.For(DifficultyLevel.Standard);
            DifficultyProfile h = DifficultyProfile.For(DifficultyLevel.Hard);
            Assert.That(s.DamageTakenMultiplier, Is.LessThan(n.DamageTakenMultiplier));
            Assert.That(n.DamageTakenMultiplier, Is.LessThan(h.DamageTakenMultiplier));
            Assert.That(s.EnemyPerceptionMultiplier, Is.LessThan(h.EnemyPerceptionMultiplier));
            Assert.That(s.HealthRegenCap01, Is.GreaterThan(h.HealthRegenCap01));
        }
    }
}
