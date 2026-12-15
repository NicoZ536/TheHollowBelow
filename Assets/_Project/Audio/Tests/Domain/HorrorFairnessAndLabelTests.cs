using System.Linq;
using HollowBelow.Audio.Domain;
using HollowBelow.Contracts.Coupling;
using HollowBelow.Contracts.Testing;
using NUnit.Framework;

namespace HollowBelow.Audio.Tests
{
    public class HorrorFairnessAndLabelTests
    {
        private sealed class CouplingAdapter : ICouplingReading
        {
            private readonly ICouplingState _state;
            public CouplingAdapter(ICouplingState state) { _state = state; }
            public float Coupling01 => _state.Coupling01;
            public bool IsDampened => _state.IsDampened;
        }

        [Test]
        public void ThresholdsMatchTheContract()
        {
            Assert.That(SoundLabelPolicy.LabelsUnreliable, Is.EqualTo(CouplingThresholds.LabelsUnreliable));
            Assert.That(SoundLabelPolicy.ChoirPerceives, Is.EqualTo(CouplingThresholds.ChoirPerceivesPlayer));
        }

        [Test]
        public void NoPhantomsFromSearchingOn()
        {
            var director = new HorrorDirector(HorrorCatalog.CreateDefault(), new SystemRandomSource(21));
            foreach (var threat in new[] { ThreatTier.Searching, ThreatTier.Hunting })
            {
                var context = new HorrorContext { Phase = PacingPhase.BuildUp, PhaseIntensity = 1f, Susceptibility = 1f, Threat = threat, HasFlag = _ => true };
                Assert.That(director.IsAllowed(context), Is.False, threat.ToString());
                for (int i = 0; i < 6000; i++) Assert.That(director.Update(context, 0.1f).HasValue, Is.False);
            }
            var calmThreat = new HorrorContext { Phase = PacingPhase.BuildUp, PhaseIntensity = 1f, Susceptibility = 1f, Threat = ThreatTier.Suspicious, HasFlag = _ => true };
            Assert.That(director.IsAllowed(calmThreat), Is.True, "Suspicious still allows (subtle) phantoms");
        }

        [Test]
        public void LabelsAreReliableBelowHalfCoupling()
        {
            var coupling = new FakeCouplingState();
            coupling.Set(0.3f);
            var reading = new CouplingAdapter(coupling);
            var pools = Collect(new SoundLabelPolicy(new SystemRandomSource(5)), reading, false);
            Assert.That(pools, Is.Not.Empty);
            Assert.That(pools.All(p => p == SoundLabelPolicy.CorrectPool), Is.True);
        }

        [Test]
        public void LabelsBecomeUnreliableWithCoupling()
        {
            var coupling = new FakeCouplingState();
            coupling.Set(0.6f);
            var mid = Collect(new SoundLabelPolicy(new SystemRandomSource(6)), new CouplingAdapter(coupling), false);
            coupling.Set(0.9f);
            var high = Collect(new SoundLabelPolicy(new SystemRandomSource(6)), new CouplingAdapter(coupling), false);
            double Share(System.Collections.Generic.List<string> l) => l.Count(p => p == SoundLabelPolicy.UnsurePool) / (double)l.Count;
            Assert.That(Share(mid), Is.InRange(0.3, 0.7));
            Assert.That(Share(high), Is.GreaterThan(Share(mid)));
        }

        [Test]
        public void PhantomsAreNeverLabelledWithConfidenceAndThreatSilencesAda()
        {
            var coupling = new FakeCouplingState();
            coupling.Set(0.2f);
            Assert.That(Collect(new SoundLabelPolicy(new SystemRandomSource(7)), new CouplingAdapter(coupling), true), Is.Empty);
            coupling.Set(0.8f);
            var phantomPools = Collect(new SoundLabelPolicy(new SystemRandomSource(7)), new CouplingAdapter(coupling), true);
            Assert.That(phantomPools.All(p => p == SoundLabelPolicy.UnsurePool), Is.True);
            var policy = new SoundLabelPolicy(new SystemRandomSource(8));
            for (int i = 0; i < 200; i++) Assert.That(policy.Choose(new CouplingAdapter(coupling), false, true), Is.Null);
        }

        [Test]
        public void CooldownSpacesLabels()
        {
            var coupling = new FakeCouplingState();
            var policy = new SoundLabelPolicy(new ScriptedRandom(0f));
            Assert.That(policy.Choose(new CouplingAdapter(coupling), false, false), Is.EqualTo(SoundLabelPolicy.CorrectPool));
            Assert.That(policy.Choose(new CouplingAdapter(coupling), false, false), Is.Null);
            policy.Update(SoundLabelPolicy.CooldownSeconds);
            Assert.That(policy.Choose(new CouplingAdapter(coupling), false, false), Is.Not.Null);
        }

        private static System.Collections.Generic.List<string> Collect(SoundLabelPolicy policy, ICouplingReading reading, bool phantom)
        {
            var result = new System.Collections.Generic.List<string>();
            for (int i = 0; i < 2000; i++)
            {
                policy.Update(SoundLabelPolicy.CooldownSeconds);
                string pool = policy.Choose(reading, phantom, false);
                if (pool != null) result.Add(pool);
            }
            return result;
        }
    }
}
