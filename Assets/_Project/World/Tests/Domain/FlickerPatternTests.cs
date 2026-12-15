using System;
using HollowBelow.World.Domain;
using NUnit.Framework;

namespace HollowBelow.World.Tests
{
    public sealed class FlickerPatternTests
    {
        [Test]
        public void SameSeed_ProducesTheSameSignal()
        {
            var a = new FlickerPattern(FlickerMode.Sputter, 1234);
            var b = new FlickerPattern(FlickerMode.Sputter, 1234);
            for (int i = 0; i < 2000; i++)
            {
                Assert.That(a.Evaluate(0.016f), Is.EqualTo(b.Evaluate(0.016f)));
            }
        }

        [Test]
        public void SignalStaysWithinZeroAndOne()
        {
            foreach (FlickerMode mode in Enum.GetValues(typeof(FlickerMode)))
            {
                var pattern = new FlickerPattern(mode, 99);
                for (int i = 0; i < 5000; i++)
                {
                    float v = pattern.Evaluate(0.016f);
                    Assert.That(v, Is.InRange(0f, 1f), mode.ToString());
                }
            }
        }

        [Test]
        public void ReduceFlashing_LimitsTheRateOfChange()
        {
            var pattern = new FlickerPattern(FlickerMode.Dying, 7) { ReduceFlashing = true };
            float previous = pattern.Evaluate(0.016f);
            for (int i = 0; i < 10000; i++)
            {
                float v = pattern.Evaluate(0.016f);
                Assert.That(Math.Abs(v - previous), Is.LessThanOrEqualTo(1.5f * 0.016f + 1e-5f));
                previous = v;
            }
        }

        [Test]
        public void Sputter_IsMostlyOn()
        {
            var pattern = new FlickerPattern(FlickerMode.Sputter, 42);
            int on = 0;
            const int Samples = 20000;
            for (int i = 0; i < Samples; i++)
            {
                on += pattern.Evaluate(0.016f) > 0.5f ? 1 : 0;
            }

            Assert.That(on / (float)Samples, Is.GreaterThan(0.8f));
        }
    }
}
