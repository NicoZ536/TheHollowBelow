using System.Collections.Generic;
using HollowBelow.Audio.Domain;
using HollowBelow.Contracts.Perception;
using NUnit.Framework;

namespace HollowBelow.Audio.Tests
{
    public class RecorderAndRadioTests
    {
        [Test]
        public void RecordsOnlyRealSoundsInRangeWhileRecording()
        {
            var buffer = new RecorderBuffer();
            Assert.That(buffer.Capture("sfx.env.drip", 0f, 2f, 1f, false), Is.False, "not recording");
            buffer.StartRecording(10f);
            Assert.That(buffer.Capture("sfx.hor.breath_near_ear", 10.5f, 0.3f, 1f, true), Is.False, "phantoms never on tape");
            Assert.That(buffer.Capture("sfx.env.drip", 11f, 30f, 1f, false), Is.False, "out of range");
            Assert.That(buffer.Capture("sfx.enemy.listener.tongue_click", 12f, 3f, 1f, false), Is.True);
            Assert.That(buffer.Capture("sfx.enemy.hunter.keys", 13f, 6f, 1f, false), Is.True);
            buffer.StopRecording(14f);
            Assert.That(buffer.Count, Is.EqualTo(2));
            Assert.That(buffer.Duration, Is.EqualTo(4f).Within(1e-4f));
            Assert.That(buffer[0].Level, Is.GreaterThan(buffer[1].Level), "closer sounds are louder on tape");
        }

        [Test]
        public void RecordingStopsAtMaximumLength()
        {
            var buffer = new RecorderBuffer();
            buffer.StartRecording(0f);
            buffer.Update(RecorderBuffer.MaxSeconds + 1f);
            Assert.That(buffer.IsRecording, Is.False);
            Assert.That(buffer.Duration, Is.EqualTo(RecorderBuffer.MaxSeconds));
        }

        [Test]
        public void PlaybackReplaysInOrderAndProducesNoise()
        {
            var buffer = new RecorderBuffer();
            buffer.StartRecording(0f);
            buffer.Capture("sfx.a", 1f, 1f, 1f, false);
            buffer.Capture("sfx.b", 3f, 1f, 0.5f, false);
            buffer.StopRecording(4f);
            Assert.That(buffer.StartPlayback(100f), Is.True);
            var due = new List<RecordedSound>();
            buffer.PollPlayback(101.5f, due);
            Assert.That(due.Count, Is.EqualTo(1));
            Assert.That(due[0].CueId, Is.EqualTo("sfx.a"));
            buffer.PollPlayback(104f, due);
            Assert.That(due.Count, Is.EqualTo(2));
            buffer.Update(104.1f);
            Assert.That(buffer.IsPlaying, Is.False);

            float radius = RecorderBuffer.NoiseRadius(due[0].Level);
            var noise = new NoiseEvent(default, radius, NoiseCategory.Distraction, 1, true);
            Assert.That(noise.RadiusMeters, Is.InRange(RecorderBuffer.MinNoiseRadius, RecorderBuffer.MaxNoiseRadius));
            Assert.That(RecorderBuffer.NoiseRadius(1f), Is.GreaterThan(RecorderBuffer.NoiseRadius(0.1f)));
        }

        [Test]
        public void EmptyRecordingCannotPlay()
        {
            var buffer = new RecorderBuffer();
            Assert.That(buffer.StartPlayback(0f), Is.False);
        }

        [Test]
        public void RadioInterferenceOnlyFromAHunterAndOnlyWhenOn()
        {
            var radio = new RadioModel();
            Assert.That(radio.UpdateNearestEnemy(true, "enemy.hunter", 6f), Is.EqualTo(0f), "radio off");
            radio.Toggle();
            Assert.That(radio.UpdateNearestEnemy(true, "enemy.listener", 6f), Is.EqualTo(0f), "only the Hunter carries a radio");
            float near = radio.UpdateNearestEnemy(true, "enemy.hunter", 6f);
            float far = radio.UpdateNearestEnemy(true, "enemy.hunter", 35f);
            Assert.That(near, Is.GreaterThan(far));
            Assert.That(radio.UpdateNearestEnemy(true, "enemy.hunter", 50f), Is.EqualTo(0f));
            radio.UpdateNearestEnemy(true, "enemy.hunter", 10f);
            Assert.That(radio.HunterTransmissionsClear, Is.False, "channel 1");
            Assert.That(radio.NextChannel(), Is.EqualTo(2));
            Assert.That(radio.HunterTransmissionsClear, Is.True);
            Assert.That(radio.BurstInterval, Is.LessThan(12f));
            radio.UpdateNearestEnemy(false, string.Empty, 0f);
            Assert.That(float.IsPositiveInfinity(radio.BurstInterval));
        }
    }
}
