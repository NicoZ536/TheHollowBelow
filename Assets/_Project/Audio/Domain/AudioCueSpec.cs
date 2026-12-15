using System;
using HollowBelow.Core.Ids;

namespace HollowBelow.Audio.Domain
{
    /// <summary>
    /// Engine-free playback settings of an audio cue. The Runtime AudioCueDefinition (ScriptableObject) pairs it with clips.
    /// See docs/systems/audio.md, "Cue definitions".
    /// </summary>
    [Serializable]
    public sealed class AudioCueSpec
    {
        public string Id = string.Empty;
        public AudioCategory Category = AudioCategory.Environment;
        public SelectionMode Selection = SelectionMode.RandomNoRepeat;
        public int NoRepeatDepth = 1;

        public float VolumeDb;
        public float VolumeRandomDb = 1.5f;
        public float PitchSemitones;
        public float PitchRandomSemitones = 0.5f;

        public SpatialMode Spatial = SpatialMode.ThreeD;
        public AttenuationCurve Curve = AttenuationCurve.InverseSquare;
        public float MinDistance = 1f;
        public float MaxDistance = 25f;
        public bool Occludable = true;
        /// <summary>0..1, scales the occlusion loss (1 = physically correct).</summary>
        public float OcclusionStrength = 1f;

        public bool Loop;
        /// <summary>0 = highest priority, 255 = lowest.</summary>
        public int Priority = 128;
        public float CooldownSeconds;
        public int MaxInstances = 4;
        public StealPolicy Steal = StealPolicy.StealOldest;

        /// <summary>Loudness the gameplay hearing system perceives (0 = AI cannot hear it). Only for player-made sounds.</summary>
        public float NoiseLoudness;

        /// <summary>Closed caption key or literal text in square brackets, e.g. "[Metal scrape]".</summary>
        public string CaptionKey = string.Empty;

        /// <summary>Validates the definition and returns a human readable problem, or null when valid.</summary>
        public string Validate()
        {
            if (string.IsNullOrWhiteSpace(Id)) return "Id is empty.";
            if (!StableIds.IsValid(Id)) return $"'{Id}' is not a valid Stable ID (e.g. sfx.door_metal_open).";
            string category = StableIds.GetCategory(Id);
            if (category != "sfx" && category != "vo" && category != "amb" && category != "mus") return $"{Id}: cue ids use category sfx, vo, amb or mus.";
            if (!IsFinite(VolumeDb) || !IsFinite(VolumeRandomDb) || !IsFinite(PitchSemitones) || !IsFinite(PitchRandomSemitones)
                || !IsFinite(MinDistance) || !IsFinite(MaxDistance) || !IsFinite(OcclusionStrength) || !IsFinite(CooldownSeconds) || !IsFinite(NoiseLoudness))
                return $"{Id}: all numeric values must be finite.";
            if (MaxDistance <= MinDistance && Spatial != SpatialMode.TwoD) return $"{Id}: MaxDistance must be greater than MinDistance.";
            if (MinDistance <= 0f && Spatial != SpatialMode.TwoD) return $"{Id}: MinDistance must be positive.";
            if (MaxInstances < 1) return $"{Id}: MaxInstances must be at least 1.";
            if (Priority < 0 || Priority > 255) return $"{Id}: Priority must be within 0..255.";
            if (VolumeRandomDb < 0f || PitchRandomSemitones < 0f) return $"{Id}: random ranges must not be negative.";
            if (NoRepeatDepth < 0) return $"{Id}: NoRepeatDepth must not be negative.";
            return null;
        }

        private static bool IsFinite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);

        /// <summary>Rolls the per-instance volume (dB) and pitch ratio.</summary>
        public void RollInstance(IRandomSource random, out float volumeDb, out float pitchRatio)
        {
            volumeDb = VolumeDb + random.Spread(VolumeRandomDb);
            pitchRatio = AudioMath.SemitonesToRatio(PitchSemitones + random.Spread(PitchRandomSemitones));
        }
    }
}
