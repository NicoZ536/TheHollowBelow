using HollowBelow.Core.Events;
using HollowBelow.Gameplay.Player;
using NUnit.Framework;

namespace HollowBelow.Gameplay.Tests
{
    public sealed class CouplingModelTests
    {
        private static void RunMinutes(CouplingModel model, float minutes, float hum, bool quiet)
        {
            for (int i = 0; i < minutes * 60; i++)
            {
                model.Tick(1f, hum, quiet);
            }
        }

        [Test]
        public void HumRaisesCouplingQuietRoomsLowerIt()
        {
            var model = new CouplingModel(null, null);
            RunMinutes(model, 10f, 1f, false);
            Assert.That(model.Coupling01, Is.EqualTo(0.25f).Within(0.002f));
            RunMinutes(model, 2f, 0f, true);
            Assert.That(model.Coupling01, Is.EqualTo(0.09f).Within(0.002f));
        }

        [Test]
        public void QuietCapDampensGain()
        {
            var normal = new CouplingModel(null, null);
            var capped = new CouplingModel(null, null);
            capped.SetDampened(true);
            RunMinutes(normal, 5f, 1f, false);
            RunMinutes(capped, 5f, 1f, false);
            Assert.That(capped.Coupling01, Is.EqualTo(normal.Coupling01 * 0.15f).Within(0.001f));
        }

        [Test]
        public void StoryFloorIsNeverUndercut()
        {
            var model = new CouplingModel(null, null);
            model.SetStoryFloor(0.4f);
            Assert.That(model.Coupling01, Is.EqualTo(0.4f));
            RunMinutes(model, 10f, 0f, true);
            Assert.That(model.Coupling01, Is.EqualTo(0.4f));
            model.SetStoryFloor(2f);
            Assert.That(model.StoryFloor01, Is.EqualTo(1f));
        }

        [Test]
        public void PublishesOnMeaningfulChangesAtMostTenHertz()
        {
            var bus = new EventBus();
            using var rec = new EventRecorder<CouplingUpdated>(bus);
            var model = new CouplingModel(null, bus);
            for (int i = 0; i < 600; i++)
            {
                model.Tick(1f / 60f, 1f, false); // 10 s: +0.0042 total
            }

            Assert.That(rec.Events.Count, Is.EqualTo(1), "initial value once, then nothing below the 0.01 threshold");
            model.SetDampened(true);
            Assert.That(rec.Events.Count, Is.EqualTo(2));
            Assert.That(rec.Last.IsDampened, Is.True);
            model.SetStoryFloor(0.5f);
            Assert.That(rec.Events.Count, Is.EqualTo(2), "rate limited (10 Hz)");
            model.Tick(0.2f, 0f, false);
            Assert.That(rec.Last.Coupling01, Is.EqualTo(0.5f));
        }

        [Test]
        public void SavedWithThePlayer()
        {
            var a = new CouplingModel(null, null);
            a.SetStoryFloor(0.2f);
            RunMinutes(a, 4f, 1f, false);
            a.SetDampened(true);
            var b = new CouplingModel(null, null);
            SaveRoundTrip.Copy(a, b);
            Assert.That(b.Coupling01, Is.EqualTo(a.Coupling01).Within(1e-4f));
            Assert.That(b.StoryFloor01, Is.EqualTo(0.2f).Within(1e-5f));
            Assert.That(b.IsDampened, Is.True);
        }
    }
}
