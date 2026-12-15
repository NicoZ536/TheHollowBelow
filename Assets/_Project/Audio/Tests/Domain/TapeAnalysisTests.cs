using HollowBelow.Audio.Domain;
using HollowBelow.Contracts.Puzzles;
using NUnit.Framework;

namespace HollowBelow.Audio.Tests
{
    public class TapeAnalysisTests
    {
        private static TapeAnalysisLayers FromContract(in AudioAnalysisChanged evt) =>
            TapeAnalysisMix.Evaluate(evt.PlaybackSpeed, (AnalysisFilterBand)(int)evt.Band, evt.Reversed, evt.Clarity01);

        [Test]
        public void ClarityCrossfadesVoiceAgainstNoise()
        {
            var noisy = FromContract(new AudioAnalysisChanged("puzzle.z4_tape", "vo.orlik_fragment_5", 1f, AudioFilterBand.None, false, 0f));
            var clear = FromContract(new AudioAnalysisChanged("puzzle.z4_tape", "vo.orlik_fragment_5", 1f, AudioFilterBand.None, false, 1f));
            Assert.That(noisy.NoiseVolume, Is.GreaterThan(noisy.VoiceVolume));
            Assert.That(clear.VoiceVolume, Is.EqualTo(1f).Within(1e-5f));
            Assert.That(clear.NoiseVolume, Is.LessThan(0.2f));
        }

        [Test]
        public void FiltersSpeedAndDirection()
        {
            var band = FromContract(new AudioAnalysisChanged("p", "r", 0.5f, AudioFilterBand.BandPass, true, 0.5f));
            Assert.That(band.HighPassHz, Is.EqualTo(300f));
            Assert.That(band.LowPassHz, Is.EqualTo(3400f));
            Assert.That(band.Pitch, Is.EqualTo(-0.5f).Within(1e-5f), "reversed half speed");
            Assert.That(FromContract(new AudioAnalysisChanged("p", "r", 1f, AudioFilterBand.Notch, false, 0f)).HumVolume, Is.EqualTo(0f), "notch removes the hum");
            Assert.That(FromContract(new AudioAnalysisChanged("p", "r", 1f, AudioFilterBand.None, false, 0f)).HumVolume, Is.GreaterThan(0f));
            Assert.That(FromContract(new AudioAnalysisChanged("p", "r", 9f, AudioFilterBand.None, false, 0f)).Pitch, Is.EqualTo(TapeAnalysisMix.MaxSpeed));
            Assert.That(FromContract(new AudioAnalysisChanged("p", "r", 0f, AudioFilterBand.None, false, 0f)).Pitch, Is.EqualTo(1f), "invalid speed falls back to 1");
        }
    }
}
