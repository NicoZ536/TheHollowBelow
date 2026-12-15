using HollowBelow.Audio.Domain;
using UnityEngine;
using UnityEngine.Audio;

namespace HollowBelow.Audio
{
    /// <summary>
    /// Optional AudioMixer binding (docs/systems/audio.md §5.1 mode b). Without it, the AudioBusMixer mixes in software.
    /// Loaded from Resources/HollowBelow/AudioMixerProfile.
    /// </summary>
    [CreateAssetMenu(menuName = "Hollow Below/Audio/Mixer Profile", fileName = "AudioMixerProfile")]
    public sealed class AudioMixerProfile : ScriptableObject
    {
        public const string ResourcePath = "HollowBelow/AudioMixerProfile";

        // Exposed parameter names the mixer asset must provide (values in dB).
        public const string VolMaster = "Vol_Master";
        public const string VolMusic = "Vol_Music";
        public const string VolSfx = "Vol_SFX";
        public const string VolVoice = "Vol_Voice";
        public const string VolAmbience = "Vol_Ambience";
        public const string VolUi = "Vol_UI";
        public const string LowPassWorld = "LP_World";

        [SerializeField] private AudioMixer _mixer;
        [SerializeField] private AudioMixerGroup _music;
        [SerializeField] private AudioMixerGroup _sfxPlayer;
        [SerializeField] private AudioMixerGroup _sfxWorld;
        [SerializeField] private AudioMixerGroup _sfxEnemies;
        [SerializeField] private AudioMixerGroup _voice;
        [SerializeField] private AudioMixerGroup _ambience;
        [SerializeField] private AudioMixerGroup _ui;

        public AudioMixer Mixer => _mixer;

        public AudioMixerGroup GroupFor(MixerGroup group)
        {
            switch (group)
            {
                case MixerGroup.Music: return _music;
                case MixerGroup.SfxPlayer: return _sfxPlayer;
                case MixerGroup.SfxEnemies: return _sfxEnemies;
                case MixerGroup.Voice: return _voice;
                case MixerGroup.Ambience: return _ambience;
                case MixerGroup.UI: return _ui;
                default: return _sfxWorld;
            }
        }

        /// <summary>Sets an exposed parameter; returns false (once logged by caller) if the mixer does not expose it.</summary>
        public bool TrySet(string parameter, float value) => _mixer != null && _mixer.SetFloat(parameter, value);
    }
}
