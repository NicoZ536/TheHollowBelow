using HollowBelow.Audio.Domain;
using HollowBelow.Contracts.Settings;
using HollowBelow.Core.Settings;
using UnityEngine;

namespace HollowBelow.Audio
{
    /// <summary>
    /// Bus gains, snapshots, ducking and hearing impairment (docs/systems/audio.md §5). Works in software (per-voice gain and
    /// low-pass) or drives an AudioMixer through exposed parameters when an AudioMixerProfile exists.
    /// </summary>
    internal sealed class AudioBusMixer
    {
        private const int GroupCount = 7;

        private readonly ISettingsService _settings;
        private readonly AudioMixerProfile _profile;
        private readonly float[] _settingGainDb = new float[GroupCount];
        private readonly float[] _gainLinear = new float[GroupCount];
        private float _masterDb;
        private bool _reducedRange;

        public AudioBusMixer(ISettingsService settings, AudioMixerProfile profile)
        {
            _settings = settings;
            _profile = profile != null && profile.Mixer != null ? profile : null;
            Ducking = DuckingModel.CreateDefault();
            Impairment = new HearingImpairmentModel();
            for (int i = 0; i < GroupCount; i++) _gainLinear[i] = 1f;
            ReadSettings();
        }

        public DuckingModel Ducking { get; }
        public HearingImpairmentModel Impairment { get; }
        public bool UsesMixer => _profile != null;
        public AudioMixerProfile Profile => _profile;

        // Snapshot states (set by the services that know them).
        public bool Hiding { get; set; }
        public bool SafeRoom { get; set; }
        public bool QuietRoom { get; set; }
        public bool Hunted { get; set; }
        public bool Dampened { get; set; }

        /// <summary>Low-pass for World/Ambience/Enemies voices in software mode (Hz).</summary>
        public float WorldLowPassHz { get; private set; } = 22000f;

        public float GainFor(MixerGroup group) => _gainLinear[(int)group];

        public void ReadSettings()
        {
            if (_settings == null) return;
            _masterDb = VolumeToDb(_settings.GetFloat(SettingKeys.MasterVolume, 1f));
            _settingGainDb[(int)MixerGroup.Music] = VolumeToDb(_settings.GetFloat(SettingKeys.MusicVolume, 0.8f));
            float sfx = VolumeToDb(_settings.GetFloat(SettingKeys.SfxVolume, 1f));
            _settingGainDb[(int)MixerGroup.SfxPlayer] = sfx;
            _settingGainDb[(int)MixerGroup.SfxWorld] = sfx;
            _settingGainDb[(int)MixerGroup.SfxEnemies] = sfx;
            _settingGainDb[(int)MixerGroup.Voice] = VolumeToDb(_settings.GetFloat(SettingKeys.VoiceVolume, 1f));
            _settingGainDb[(int)MixerGroup.Ambience] = VolumeToDb(_settings.GetFloat(SettingKeys.AmbienceVolume, 1f));
            _settingGainDb[(int)MixerGroup.UI] = sfx;
            _reducedRange = _settings.GetInt(SettingKeys.DynamicRange, 0) == 1;
        }

        public void Tick(float deltaTime)
        {
            Ducking.SetTrigger(DuckTriggers.Hiding, Hiding);
            Ducking.SetTrigger(DuckTriggers.SafeRoom, SafeRoom || QuietRoom);
            Ducking.Update(deltaTime);
            Impairment.Update(deltaTime);

            for (int i = 0; i < GroupCount; i++)
            {
                var group = (MixerGroup)i;
                float db = _masterDb + _settingGainDb[i] + DuckFor(group) + SnapshotDb(group);
                if (_reducedRange) db += ReducedRangeDb(group);
                if (IsWorld(group)) db += Impairment.WorldAttenuationDb;
                _gainLinear[i] = AudioMath.DbToLinear(db);
            }

            float lowPass = Impairment.MuffleCutoffHz;
            if (Dampened) lowPass = Mathf.Min(lowPass, 1200f);
            if (Hiding) lowPass = Mathf.Min(lowPass, 3000f);
            WorldLowPassHz = lowPass;

            if (_profile != null) PushToMixer();
        }

        public static bool IsWorld(MixerGroup group) =>
            group == MixerGroup.SfxWorld || group == MixerGroup.Ambience || group == MixerGroup.SfxEnemies;

        private float DuckFor(MixerGroup group)
        {
            switch (group)
            {
                case MixerGroup.Music: return Ducking.GetCurrentDb(DuckTargets.Music);
                case MixerGroup.Ambience: return Ducking.GetCurrentDb(DuckTargets.Ambience);
                case MixerGroup.SfxWorld: return Ducking.GetCurrentDb(DuckTargets.Sfx);
                case MixerGroup.SfxEnemies: return Ducking.GetCurrentDb(DuckTargets.Creatures);
                case MixerGroup.Voice: return Ducking.GetCurrentDb(DuckTargets.Dialogue);
                default: return 0f;
            }
        }

        private float SnapshotDb(MixerGroup group)
        {
            float db = 0f;
            if (QuietRoom && group != MixerGroup.SfxPlayer && group != MixerGroup.Voice && group != MixerGroup.UI) db -= 28f; // to −40 dB with SafeRoom ducking
            if (Hunted)
            {
                if (group == MixerGroup.Ambience) db -= 6f;
                if (group == MixerGroup.SfxEnemies) db += 2f;
            }
            if (Hiding && group == MixerGroup.SfxPlayer) db += 3f;
            if (Dampened && IsWorld(group)) db -= 8f;
            return db;
        }

        private static float ReducedRangeDb(MixerGroup group)
        {
            switch (group)
            {
                case MixerGroup.Ambience: return 4f;
                case MixerGroup.Voice: return 2f;
                case MixerGroup.Music: return -4f;
                default: return 0f;
            }
        }

        private void PushToMixer()
        {
            // In mixer mode the per-voice gain stays at the cue level; the mixer applies group gains.
            _profile.TrySet(AudioMixerProfile.VolMaster, _masterDb);
            _profile.TrySet(AudioMixerProfile.VolMusic, AudioMath.LinearToDb(_gainLinear[(int)MixerGroup.Music]) - _masterDb);
            _profile.TrySet(AudioMixerProfile.VolSfx, AudioMath.LinearToDb(_gainLinear[(int)MixerGroup.SfxWorld]) - _masterDb);
            _profile.TrySet(AudioMixerProfile.VolVoice, AudioMath.LinearToDb(_gainLinear[(int)MixerGroup.Voice]) - _masterDb);
            _profile.TrySet(AudioMixerProfile.VolAmbience, AudioMath.LinearToDb(_gainLinear[(int)MixerGroup.Ambience]) - _masterDb);
            _profile.TrySet(AudioMixerProfile.VolUi, AudioMath.LinearToDb(_gainLinear[(int)MixerGroup.UI]) - _masterDb);
            _profile.TrySet(AudioMixerProfile.LowPassWorld, WorldLowPassHz);
        }

        /// <summary>Settings store linear 0..1; perceived loudness follows dB.</summary>
        public static float VolumeToDb(float volume01) => AudioMath.LinearToDb(Mathf.Clamp01(volume01));
    }
}
