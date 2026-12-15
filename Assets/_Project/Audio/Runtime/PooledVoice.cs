using HollowBelow.Audio.Domain;
using UnityEngine;

namespace HollowBelow.Audio
{
    /// <summary>One pooled AudioSource with its per-instance state. Owned and ticked by AudioCueService (no Update()).</summary>
    internal sealed class PooledVoice
    {
        public readonly GameObject GameObject;
        public readonly Transform Transform;
        public readonly AudioSource Source;
        public readonly AudioLowPassFilter LowPass;
        public readonly AudioHighPassFilter HighPass;
        public readonly OcclusionRayHistory RayHistory = new OcclusionRayHistory();
        public readonly OcclusionSmoother Smoother = new OcclusionSmoother();

        public int Handle;
        public AudioCueDefinition Definition;
        public Transform Follow;
        public bool HasFollow;
        public float StartTime;
        public float CueLinear;
        public float NextOcclusionTime;
        public float FadeDuration;
        public float FadeRemaining;
        public float FadeGain = 1f;
        public float ExternalVolume = 1f;
        /// <summary>Upper bound for the low-pass set by special effects (tape analysis); 22 kHz = none.</summary>
        public float MaxLowPassHz = 22000f;

        public PooledVoice(Transform parent, int index)
        {
            GameObject = new GameObject("Voice_" + index.ToString("00"));
            Transform = GameObject.transform;
            Transform.SetParent(parent, false);
            Source = GameObject.AddComponent<AudioSource>();
            Source.playOnAwake = false;
            Source.dopplerLevel = 0f;
            Source.rolloffMode = AudioRolloffMode.Custom;
            LowPass = GameObject.AddComponent<AudioLowPassFilter>();
            LowPass.cutoffFrequency = 22000f;
            LowPass.lowpassResonanceQ = 1f;
            HighPass = GameObject.AddComponent<AudioHighPassFilter>();
            HighPass.cutoffFrequency = 10f;
            HighPass.highpassResonanceQ = 1f;
            GameObject.SetActive(false);
        }

        public bool IsActive => Handle != 0;

        public void Release()
        {
            Source.Stop();
            Source.clip = null;
            Handle = 0;
            Definition = null;
            Follow = null;
            HasFollow = false;
            FadeDuration = 0f;
            FadeRemaining = 0f;
            FadeGain = 1f;
            MaxLowPassHz = 22000f;
            HighPass.cutoffFrequency = 10f;
            Source.pitch = 1f;
            RayHistory.Reset();
            Smoother.Reset();
            GameObject.SetActive(false);
        }
    }
}
