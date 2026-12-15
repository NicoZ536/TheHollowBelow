using UnityEngine;

namespace HollowBelow.Contracts.Audio
{
    /// <summary>Opaque handle for a playing cue. Default value = invalid.</summary>
    public readonly struct AudioHandle
    {
        public AudioHandle(int id)
        {
            Id = id;
        }

        public int Id { get; }

        public bool IsValid => Id != 0;
    }

    /// <summary>Playback request. Cue ids use category "sfx"/"vo"/"amb"/"mus", e.g. "sfx.door_metal_open".</summary>
    public readonly struct AudioCueRequest
    {
        private AudioCueRequest(string cueId, Vector3 position, Transform follow, bool is2D, float volume01)
        {
            CueId = cueId ?? string.Empty;
            Position = position;
            Follow = follow;
            Is2D = is2D;
            Volume01 = volume01 < 0f ? 0f : (volume01 > 1f ? 1f : volume01);
        }

        public string CueId { get; }

        public Vector3 Position { get; }

        /// <summary>Optional transform the source follows (moving enemies). Takes precedence over Position.</summary>
        public Transform Follow { get; }

        public bool Is2D { get; }

        public float Volume01 { get; }

        public static AudioCueRequest At(string cueId, Vector3 position, float volume01 = 1f) =>
            new AudioCueRequest(cueId, position, null, false, volume01);

        public static AudioCueRequest Attached(string cueId, Transform follow, float volume01 = 1f) =>
            new AudioCueRequest(cueId, Vector3.zero, follow, false, volume01);

        public static AudioCueRequest UI(string cueId, float volume01 = 1f) =>
            new AudioCueRequest(cueId, Vector3.zero, null, true, volume01);
    }

    /// <summary>
    /// All gameplay SFX/VO go through this service (pooling, voice limits, mixer routing, occlusion).
    /// Implemented by story-audio. Unknown cue ids log a warning once and return an invalid handle.
    /// </summary>
    public interface IAudioCueService
    {
        bool HasCue(string cueId);

        AudioHandle Play(in AudioCueRequest request);

        void Stop(AudioHandle handle, float fadeOutSeconds = 0f);

        bool IsPlaying(AudioHandle handle);
    }

    /// <summary>Temporary hearing impairment (tinnitus/muffle) after explosions, concussion, psychological episodes.</summary>
    public readonly struct HearingImpairmentRequested
    {
        public HearingImpairmentRequested(float intensity01, float durationSeconds)
        {
            Intensity01 = intensity01;
            DurationSeconds = durationSeconds;
        }

        public float Intensity01 { get; }

        public float DurationSeconds { get; }
    }
}
