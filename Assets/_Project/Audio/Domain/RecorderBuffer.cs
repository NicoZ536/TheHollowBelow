using System;
using System.Collections.Generic;

namespace HollowBelow.Audio.Domain
{
    /// <summary>One captured sound of the field recorder.</summary>
    public struct RecordedSound
    {
        public string CueId;
        /// <summary>Seconds after recording start.</summary>
        public float Offset;
        /// <summary>0..1 level at the microphone (distance-attenuated).</summary>
        public float Level;
    }

    /// <summary>
    /// The field recorder's memory (ADR-024, S-10). Records only real, spatial sounds within pickup range – phantoms are never on
    /// tape (a fairness tell announced in the documents). Playback replays the sounds in order and reports a gameplay noise
    /// radius, so a recording can lure creatures (published as NoiseEvent by the runtime; phantoms never are).
    /// </summary>
    public sealed class RecorderBuffer
    {
        public const int Capacity = 48;
        public const float MaxSeconds = 20f;
        public const float PickupRangeMeters = 15f;
        public const float MinNoiseRadius = 4f;
        public const float MaxNoiseRadius = 14f;

        private readonly RecordedSound[] _sounds = new RecordedSound[Capacity];
        private float _recordStart;
        private float _playStart;
        private int _playIndex;

        public int Count { get; private set; }
        public bool IsRecording { get; private set; }
        public bool IsPlaying { get; private set; }
        /// <summary>Length of the last recording in seconds.</summary>
        public float Duration { get; private set; }

        public RecordedSound this[int index] => _sounds[index];

        /// <summary>Starts a new recording, replacing the old one.</summary>
        public void StartRecording(float time)
        {
            IsPlaying = false;
            IsRecording = true;
            Count = 0;
            Duration = 0f;
            _recordStart = time;
        }

        public void StopRecording(float time)
        {
            if (!IsRecording) return;
            IsRecording = false;
            Duration = Math.Min(MaxSeconds, Math.Max(0f, time - _recordStart));
        }

        /// <summary>Advances time: stops recording automatically at <see cref="MaxSeconds"/>.</summary>
        public void Update(float time)
        {
            if (IsRecording && time - _recordStart >= MaxSeconds) StopRecording(time);
            if (IsPlaying && _playIndex >= Count && time - _playStart >= Duration) IsPlaying = false;
        }

        /// <summary>Offers a sound to the microphone. Returns true when it was recorded.</summary>
        public bool Capture(string cueId, float time, float distanceMeters, float sourceLevel01, bool isPhantom)
        {
            if (!IsRecording || isPhantom || string.IsNullOrEmpty(cueId) || Count >= Capacity) return false;
            if (distanceMeters > PickupRangeMeters || time - _recordStart > MaxSeconds) return false;
            float level = AudioMath.Clamp01(sourceLevel01) * AttenuationModel.Evaluate(AttenuationCurve.InverseSquare, distanceMeters, 1f, PickupRangeMeters);
            if (level < 0.02f) return false;
            _sounds[Count++] = new RecordedSound { CueId = cueId, Offset = time - _recordStart, Level = level };
            return true;
        }

        public bool StartPlayback(float time)
        {
            if (IsRecording || Count == 0) return false;
            IsPlaying = true;
            _playStart = time;
            _playIndex = 0;
            return true;
        }

        public void StopPlayback() => IsPlaying = false;

        /// <summary>Appends all sounds due at <paramref name="time"/> to <paramref name="due"/> (no allocation with a reused list).</summary>
        public void PollPlayback(float time, List<RecordedSound> due)
        {
            if (!IsPlaying) return;
            float elapsed = time - _playStart;
            while (_playIndex < Count && _sounds[_playIndex].Offset <= elapsed) due.Add(_sounds[_playIndex++]);
        }

        /// <summary>Gameplay noise radius of a replayed sound (device speaker, louder recordings carry further).</summary>
        public static float NoiseRadius(float level01) => AudioMath.Lerp(MinNoiseRadius, MaxNoiseRadius, AudioMath.Clamp01(level01));
    }

    /// <summary>
    /// Ada's radio (ADR-024): on/off, channel 1 (Lotte, Jens) or 2 (site security – the Hunter's shoulder radio). Interference
    /// from the Hunter rises with proximity (NearestEnemyChanged); on channel 2 his transmissions are clear, on channel 1 they
    /// bleed through as static bursts. Interference is a fair proximity warning – it never fires without a real Hunter.
    /// </summary>
    public sealed class RadioModel
    {
        public const float InterferenceRangeMeters = 40f;

        public bool IsOn { get; private set; }
        public int Channel { get; private set; } = 1;
        public float Interference { get; private set; }
        public bool HunterTransmissionsClear => IsOn && Channel == 2 && Interference > 0f;

        public void SetOn(bool on)
        {
            IsOn = on;
            if (!on) Interference = 0f;
        }

        public void Toggle() => SetOn(!IsOn);

        public int NextChannel()
        {
            Channel = Channel == 1 ? 2 : 1;
            return Channel;
        }

        /// <summary>Updates interference from the nearest enemy (only the Hunter carries a radio).</summary>
        public float UpdateNearestEnemy(bool hasEnemy, string enemyId, float distanceMeters)
        {
            bool hunter = hasEnemy && enemyId == "enemy.hunter";
            Interference = IsOn && hunter ? 1f - AudioMath.InverseLerp(5f, InterferenceRangeMeters, distanceMeters) : 0f;
            return Interference;
        }

        /// <summary>Mean seconds between interference bursts (shorter when the Hunter is close); infinity when none.</summary>
        public float BurstInterval => Interference <= 0f ? float.PositiveInfinity : AudioMath.Lerp(12f, 1.5f, Interference);
    }
}
