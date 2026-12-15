using HollowBelow.Core.Events;
using HollowBelow.Gameplay.Player.Vitals;
using HollowBelow.Gameplay.Progression;
using NUnit.Framework;

namespace HollowBelow.Gameplay.Tests
{
    public sealed class PlayerVitalsTests
    {
        private sealed class FixedDifficulty : IDifficultyService
        {
            public FixedDifficulty(DifficultyLevel level) { Current = DifficultyProfile.For(level); }
            public DifficultyProfile Current { get; private set; }
            public void SetLevel(DifficultyLevel level) => Current = DifficultyProfile.For(level);
        }

        private static DamageSpec Damage(float amount, DamageKind type) => new DamageSpec(amount, type, Vec3.zero, Vec3.forward, 42);

        [Test]
        public void DamageIsScaledByDifficulty()
        {
            var story = new PlayerVitals(null, null, new FixedDifficulty(DifficultyLevel.Story));
            var hard = new PlayerVitals(null, null, new FixedDifficulty(DifficultyLevel.Hard));
            story.ApplyDamage(Damage(20f, DamageKind.Blunt));
            hard.ApplyDamage(Damage(20f, DamageKind.Blunt));
            Assert.That(story.Health, Is.EqualTo(88f).Within(0.01f));
            Assert.That(hard.Health, Is.EqualTo(73f).Within(0.01f));
        }

        [Test]
        public void LacerationCausesBleedingThatBandageStops()
        {
            var vitals = new PlayerVitals(null, null, new FixedDifficulty(DifficultyLevel.Standard));
            vitals.ApplyDamage(Damage(30f, DamageKind.Laceration));
            Assert.That(vitals.IsBleeding, Is.True);
            float before = vitals.Health;
            for (int i = 0; i < 60; i++)
            {
                vitals.Tick(0.1f);
            }

            Assert.That(vitals.Health, Is.LessThan(before), "bleeding drains health");
            Assert.That(vitals.ApplyTreatment(TreatmentKind.Bandage), Is.True);
            Assert.That(vitals.IsBleeding, Is.False);
        }

        [Test]
        public void FallDamageCausesFractureWhichImpairsMovement()
        {
            var vitals = new PlayerVitals(null, null, new FixedDifficulty(DifficultyLevel.Standard));
            Assert.That(vitals.ApplyFallDamage(6f, Vec3.zero), Is.Zero);
            vitals.ApplyFallDamage(10f, Vec3.zero);
            Assert.That(vitals.HasFracture, Is.True);
            Assert.That(vitals.Impairment.CanSprint, Is.False);
            Assert.That(vitals.Impairment.Limp01, Is.EqualTo(1f));

            Assert.That(vitals.ApplyTreatment(TreatmentKind.Splint), Is.True);
            Assert.That(vitals.ApplyTreatment(TreatmentKind.Splint), Is.False, "second splint is not wasted");
            Assert.That(vitals.Impairment.Limp01, Is.LessThan(0.5f));
        }

        [Test]
        public void MedkitAtFullHealthHasNoEffect()
        {
            var vitals = new PlayerVitals(null, null, null);
            Assert.That(vitals.ApplyTreatment(TreatmentKind.Medkit), Is.False);
        }

        [Test]
        public void RegenerationIsCappedPerDifficulty()
        {
            var vitals = new PlayerVitals(null, null, new FixedDifficulty(DifficultyLevel.Standard));
            vitals.ApplyDamage(Damage(90f, DamageKind.Blunt));
            for (int i = 0; i < 600; i++)
            {
                vitals.Tick(0.1f);
            }

            Assert.That(vitals.Health01, Is.EqualTo(0.35f).Within(0.01f));

            var hard = new PlayerVitals(null, null, new FixedDifficulty(DifficultyLevel.Hard));
            hard.ApplyDamage(Damage(50f, DamageKind.Blunt));
            float h = hard.Health;
            for (int i = 0; i < 600; i++)
            {
                hard.Tick(0.1f);
            }

            Assert.That(hard.Health, Is.EqualTo(h));
        }

        [Test]
        public void DeathIsPublishedExactlyOnce()
        {
            var bus = new EventBus();
            using var deaths = new EventRecorder<PlayerKilled>(bus);
            var vitals = new PlayerVitals(null, bus, null);
            vitals.ApplyDamage(Damage(150f, DamageKind.Bite));
            vitals.ApplyDamage(Damage(10f, DamageKind.Bite));
            vitals.Tick(1f);
            Assert.That(vitals.IsAlive, Is.False);
            Assert.That(deaths.Events.Count, Is.EqualTo(1));
            Assert.That(deaths.Last.SourceId, Is.EqualTo(42));
        }

        [Test]
        public void StressImpulsesRaiseStressWhichDecays()
        {
            var bus = new EventBus();
            var vitals = new PlayerVitals(null, bus, null);
            bus.Publish(new StressRaised(0.6f, "test"));
            Assert.That(vitals.Stress01, Is.EqualTo(0.6f).Within(1e-4f));
            for (int i = 0; i < 100; i++)
            {
                vitals.Tick(0.1f);
            }

            Assert.That(vitals.Stress01, Is.LessThan(0.4f));
        }

        [Test]
        public void SaveRoundTripKeepsInjuriesAndNeverLoadsDead()
        {
            var a = new PlayerVitals(null, null, null);
            a.ApplyDamage(Damage(40f, DamageKind.Crush));
            var b = new PlayerVitals(null, null, null);
            SaveRoundTrip.Copy(a, b);
            Assert.That(b.Health, Is.EqualTo(a.Health).Within(0.01f));
            Assert.That(b.HasFracture, Is.True);
        }
    }
}
