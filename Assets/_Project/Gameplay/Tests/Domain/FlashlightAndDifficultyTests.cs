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
        public void LitIntensityNeverDropsBelowFifteenPercentThenGoesOff()
        {
            var light = new FlashlightModel(new FlashlightConfig { BatteryLifeSeconds = 100f }, null) { ReduceFlashing = true };
            light.SetOn(true);
            float min = 1f;
            for (int i = 0; i < 10500; i++)
            {
                light.Tick(0.01f);
                if (light.Charge01 > 0f)
                {
                    Assert.That(light.Intensity01, Is.GreaterThanOrEqualTo(0.15f), "lit with charge left");
                    min = System.Math.Min(min, light.Intensity01);
                }
            }

            Assert.That(min, Is.EqualTo(0.15f).Within(0.01f), "dims down to the floor");
            Assert.That(light.IsDepleted, Is.True);
            Assert.That(light.Intensity01, Is.Zero, "then off");
        }

        [Test]
        public void AutomaticFlickerNeverExceedsThreeTogglesPerSecond()
        {
            var light = new FlashlightModel(new FlashlightConfig { BatteryLifeSeconds = 100f, FlickerFrequency = 40f }, null);
            light.SetOn(true);
            for (int i = 0; i < 9000; i++)
            {
                light.Tick(0.01f); // drain into the flicker range
            }

            light.ApplyInterference(10f, 1f);
            var transitions = new System.Collections.Generic.List<float>();
            bool lit = light.Intensity01 > 0f;
            float time = 0f;
            for (int i = 0; i < 600; i++)
            {
                light.Tick(0.01f);
                time += 0.01f;
                bool now = light.Intensity01 > 0f;
                if (now != lit)
                {
                    transitions.Add(time);
                    lit = now;
                }

                if (now)
                {
                    Assert.That(light.Intensity01, Is.GreaterThanOrEqualTo(0.15f));
                }
            }

            Assert.That(transitions.Count, Is.GreaterThan(3), "it does flicker");
            for (int i = 3; i < transitions.Count; i++)
            {
                Assert.That(transitions[i] - transitions[i - 3], Is.GreaterThanOrEqualTo(0.999f), "max 3 toggles in any second");
            }
        }

        [Test]
        public void ReduceFlashingTurnsFlickerIntoDimmingAndPlayerMashingIsRateLimited()
        {
            var light = new FlashlightModel(new FlashlightConfig { BatteryLifeSeconds = 100f, FlickerFrequency = 40f }, null) { ReduceFlashing = true };
            light.SetOn(true);
            for (int i = 0; i < 9000; i++)
            {
                light.Tick(0.01f);
            }

            light.ApplyInterference(5f, 1f);
            for (int i = 0; i < 300; i++)
            {
                light.Tick(0.01f);
                Assert.That(light.Intensity01, Is.GreaterThan(0f), "no blackouts with reduce flashing");
            }

            for (int i = 0; i < 400; i++)
            {
                light.Tick(0.01f); // let the window empty
            }

            for (int i = 0; i < 4; i++)
            {
                light.Toggle();
                light.Tick(0.01f);
            }

            Assert.That(light.IsOn, Is.True, "four presses -> wanted on");
            Assert.That(light.TogglesInLastSecond, Is.EqualTo(3), "only three visible switches in the window");
            Assert.That(light.Intensity01, Is.Zero, "fourth switch is held back");
            for (int i = 0; i < 100; i++)
            {
                light.Tick(0.01f);
            }

            Assert.That(light.Intensity01, Is.GreaterThan(0f), "caught up within a second");
        }

        [Test]
        public void EmptyBatterySwitchesOffImmediatelyEvenWhenTheWindowIsFull()
        {
            var light = new FlashlightModel(new FlashlightConfig { BatteryLifeSeconds = 1f }, null) { ReduceFlashing = true };
            light.Toggle();
            light.Tick(0.01f);
            light.Toggle();
            light.Tick(0.01f);
            light.Toggle();
            light.Tick(0.01f);
            Assert.That(light.TogglesInLastSecond, Is.EqualTo(3));
            for (int i = 0; i < 100 && !light.IsDepleted; i++)
            {
                light.Tick(0.01f);
            }

            Assert.That(light.IsDepleted, Is.True);
            Assert.That(light.Intensity01, Is.Zero);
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
            settings.SetInt(DifficultyService.DefaultSettingKey, 2);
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
