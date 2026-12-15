using System;
using HollowBelow.Audio.Domain;
using HollowBelow.Contracts.Audio;
using HollowBelow.Contracts.Puzzles;
using HollowBelow.Core.Events;
using HollowBelow.Core.Services;
using HollowBelow.Core.Ticking;

namespace HollowBelow.Audio
{
    /// <summary>
    /// Makes the tape analysis station audible (ADR-023: logic gameplay-ai, presentation story-audio): the hidden recording,
    /// tape noise and mains hum loop together and follow AudioAnalysisChanged (clarity, filter band, speed, direction).
    /// Stops when the puzzle is solved or after a few seconds without changes (player walked away).
    /// </summary>
    public sealed class AudioAnalysisPresenter : IInitializable, ITickable, IDisposable
    {
        public const string NoiseCue = "sfx.recorder.tape_noise";
        public const string HumCue = "sfx.recorder.mains_hum";
        public const float IdleTimeoutSeconds = 12f;

        private readonly IServiceRegistry _services;
        private readonly IEventBus _events;
        private readonly AudioCueService _cues;
        private IDisposable _tick, _changedSub, _solvedSub;
        private AudioHandle _voice, _noise, _hum;
        private string _puzzleId = string.Empty;
        private string _recordingId = string.Empty;
        private float _idle;
        private TapeAnalysisLayers _layers;

        public AudioAnalysisPresenter(IServiceRegistry services, IEventBus events, AudioCueService cues)
        {
            _services = services;
            _events = events;
            _cues = cues;
        }

        public bool IsActive => _noise.IsValid || _voice.IsValid;

        public void Initialize()
        {
            _changedSub = _events.Subscribe<AudioAnalysisChanged>(OnChanged);
            _solvedSub = _events.Subscribe<PuzzleSolved>(OnSolved);
            if (_services.TryResolve(out ITickScheduler scheduler)) _tick = scheduler.Register(this, TickPhase.LateUpdate, 125, 0.5f);
        }

        public void Tick(float deltaTime)
        {
            if (!IsActive) return;
            _idle += deltaTime;
            if (_idle >= IdleTimeoutSeconds)
            {
                StopAll();
                return;
            }
            // The recording is a one-shot VO cue: loop it while the station is in use.
            if (_voice.IsValid && !_cues.IsPlaying(_voice))
            {
                _voice = _cues.Play(AudioCueRequest.UI(_recordingId));
                Apply(_voice, _layers.VoiceVolume, _layers);
            }
        }

        public void Dispose()
        {
            _tick?.Dispose();
            _changedSub?.Dispose();
            _solvedSub?.Dispose();
        }

        private void OnChanged(AudioAnalysisChanged evt)
        {
            _idle = 0f;
            if (!string.Equals(evt.RecordingId, _recordingId, StringComparison.Ordinal) || !IsActive)
            {
                StopAll();
                _recordingId = evt.RecordingId;
                _puzzleId = evt.PuzzleId;
                if (_cues.HasCue(evt.RecordingId)) _voice = _cues.Play(AudioCueRequest.UI(evt.RecordingId));
                _noise = _cues.Play(AudioCueRequest.UI(NoiseCue));
                _hum = _cues.Play(AudioCueRequest.UI(HumCue));
            }
            _layers = TapeAnalysisMix.Evaluate(evt.PlaybackSpeed, (AnalysisFilterBand)(int)evt.Band, evt.Reversed, evt.Clarity01);
            Apply(_voice, _layers.VoiceVolume, _layers);
            Apply(_noise, _layers.NoiseVolume, _layers);
            Apply(_hum, _layers.HumVolume, _layers);
        }

        private void Apply(AudioHandle handle, float volume, in TapeAnalysisLayers layers)
        {
            if (!handle.IsValid) return;
            _cues.SetVolume(handle, volume);
            _cues.SetVoiceShape(handle, layers.Pitch, layers.LowPassHz, layers.HighPassHz);
        }

        private void OnSolved(PuzzleSolved evt)
        {
            if (string.Equals(evt.PuzzleId, _puzzleId, StringComparison.Ordinal)) StopAll();
        }

        private void StopAll()
        {
            if (_voice.IsValid) _cues.Stop(_voice, 0.6f);
            if (_noise.IsValid) _cues.Stop(_noise, 0.6f);
            if (_hum.IsValid) _cues.Stop(_hum, 0.6f);
            _voice = _noise = _hum = default;
            _recordingId = string.Empty;
        }
    }
}
