using System;
using System.Collections.Generic;
using HollowBelow.Audio.Domain;
using HollowBelow.Contracts.Audio;
using HollowBelow.Contracts.Inventory;
using HollowBelow.Contracts.Perception;
using HollowBelow.Core.Events;
using HollowBelow.Core.Services;
using HollowBelow.Core.Ticking;
using HollowBelow.Story;
using UnityEngine;

namespace HollowBelow.Audio
{
    /// <summary>
    /// Ada's field recorder (ADR-024, S-10). Input comes from gameplay-ai's EquipmentUsed for "item.field_recorder":
    /// Primary = record start/stop, Secondary = play back the recording, Toggle = show/hide the waveform analysis.
    /// The microphone hears every real spatial sound within 15 m (phantoms never). Playback is a real sound from the device and
    /// publishes NoiseEvent (Distraction) – a recording can lure a creature away.
    /// </summary>
    public sealed class FieldRecorderController : IInitializable, ITickable, IDisposable, IAudioTap
    {
        public const string ItemId = "item.field_recorder";
        private const int SourceId = 7001;

        private readonly IServiceRegistry _services;
        private readonly IEventBus _events;
        private readonly AudioCueService _cues;
        private readonly RecorderBuffer _buffer = new RecorderBuffer();
        private readonly List<RecordedSound> _due = new List<RecordedSound>(8);
        private readonly float[] _levels = new float[RecorderBuffer.Capacity];
        private IDisposable _tick, _equipmentSub;
        private bool _analysisVisible;
        private float _publishTimer;

        public FieldRecorderController(IServiceRegistry services, IEventBus events, AudioCueService cues)
        {
            _services = services;
            _events = events;
            _cues = cues;
        }

        public void Initialize()
        {
            _cues.Tap = this;
            _equipmentSub = _events.Subscribe<EquipmentUsed>(OnEquipmentUsed);
            if (_services.TryResolve(out ITickScheduler scheduler)) _tick = scheduler.Register(this, TickPhase.LateUpdate, 140);
        }

        public void Tick(float deltaTime)
        {
            if (!_buffer.IsRecording && !_buffer.IsPlaying) return;
            float now = Time.unscaledTime;
            bool wasRecording = _buffer.IsRecording;
            _buffer.Update(now);
            if (_buffer.IsPlaying)
            {
                _due.Clear();
                _buffer.PollPlayback(now, _due);
                for (int i = 0; i < _due.Count; i++) Replay(_due[i]);
            }
            _publishTimer -= deltaTime;
            if (_publishTimer <= 0f || wasRecording != _buffer.IsRecording)
            {
                Publish(now);
                _publishTimer = 0.25f;
            }
        }

        public void Dispose()
        {
            _tick?.Dispose();
            _equipmentSub?.Dispose();
            if (_cues.Tap == this) _cues.Tap = null;
        }

        void IAudioTap.OnSpatialSoundPlayed(string cueId, Vector3 position, float level01, bool phantom)
        {
            if (!_buffer.IsRecording || !_cues.TryGetListener(out Vector3 listener, out _)) return;
            // Do not record the recorder's own playback or UI.
            if (cueId.StartsWith("sfx.recorder.", StringComparison.Ordinal) || cueId.StartsWith("sfx.player.recorder", StringComparison.Ordinal)) return;
            _buffer.Capture(cueId, Time.unscaledTime, Vector3.Distance(listener, position), level01, phantom);
        }

        private void OnEquipmentUsed(EquipmentUsed evt)
        {
            if (evt.ItemId != ItemId || evt.Phase != EquipmentInputPhase.Performed) return;
            float now = Time.unscaledTime;
            switch (evt.Action)
            {
                case EquipmentAction.Primary:
                    if (_buffer.IsRecording)
                    {
                        _buffer.StopRecording(now);
                        PlayUi("sfx.player.recorder_stop");
                    }
                    else
                    {
                        _buffer.StartRecording(now);
                        PlayUi("sfx.player.recorder_rec");
                    }
                    break;
                case EquipmentAction.Secondary:
                    if (_buffer.IsPlaying)
                    {
                        _buffer.StopPlayback();
                        PlayUi("sfx.player.recorder_stop");
                    }
                    else if (_buffer.StartPlayback(now))
                    {
                        PlayUi("sfx.player.recorder_play");
                    }
                    break;
                case EquipmentAction.Toggle:
                    _analysisVisible = !_analysisVisible;
                    PlayUi("sfx.player.recorder_scrub");
                    break;
            }
            Publish(now);
        }

        private void Replay(RecordedSound sound)
        {
            if (!_cues.TryGetListener(out Vector3 listener, out Vector3 forward)) return;
            Vector3 device = listener + forward * 0.35f - Vector3.up * 0.3f;
            _cues.Play(AudioCueRequest.At(sound.CueId, device, sound.Level));
            _events.Publish(new NoiseEvent(device, RecorderBuffer.NoiseRadius(sound.Level), NoiseCategory.Distraction, SourceId, true));
        }

        private void Publish(float now)
        {
            int count = _buffer.Count;
            for (int i = 0; i < count; i++) _levels[i] = _buffer[i].Level;
            var mode = _buffer.IsRecording ? RecorderMode.Recording : _buffer.IsPlaying ? RecorderMode.Playing : RecorderMode.Idle;
            _events.Publish(new RecorderStateChanged(mode, _buffer.Duration, RecorderBuffer.MaxSeconds, _levels, count, _analysisVisible));
        }

        private void PlayUi(string cueId)
        {
            if (_cues.HasCue(cueId)) _cues.Play(AudioCueRequest.UI(cueId));
        }
    }
}
