using System;
using System.Collections.Generic;
using HollowBelow.Audio.Domain;
using HollowBelow.Contracts.Audio;
using HollowBelow.Contracts.Health;
using HollowBelow.Contracts.Perception;
using HollowBelow.Contracts.World;
using HollowBelow.Core.Events;
using HollowBelow.Core.Services;
using HollowBelow.Core.Ticking;
using UnityEngine;

namespace HollowBelow.Audio
{
    /// <summary>
    /// Zone ambience, room tone, hum, choir layer, incidental details, room acoustics and tension (docs/systems/audio.md §4.3, §7).
    /// Ticks at 10 Hz. Zone beds follow the naming convention amb.&lt;zone name&gt;.bed / .room_tone (zone.l1_staff → amb.l1_staff.bed).
    /// </summary>
    public sealed class AmbienceDirector : IInitializable, ITickable, IDisposable
    {
        private const float TickInterval = 0.1f;
        private static readonly string[] DetailCues =
        {
            "sfx.detail.drip", "sfx.detail.creak_metal", "sfx.detail.vent_flutter", "sfx.detail.salt_tick",
            "sfx.detail.pipe_ping", "sfx.detail.fluorescent_flicker", "sfx.detail.distant_door", "sfx.detail.wind_gust"
        };

        private readonly IServiceRegistry _services;
        private readonly IEventBus _events;
        private readonly AudioCueService _cues;
        private readonly AdaptiveSoundscapeModel _soundscape = new AdaptiveSoundscapeModel();
        private readonly TensionModel _tension = new TensionModel();
        private readonly IRandomSource _random = new SystemRandomSource();
        private readonly PoissonScheduler _details;
        private readonly List<ZoneProximity> _proximity = new List<ZoneProximity>(8);
        private readonly List<IDisposable> _subscriptions = new List<IDisposable>();
        private readonly Dictionary<string, string> _bedCueByZone = new Dictionary<string, string>();
        private readonly Dictionary<string, string> _toneCueByZone = new Dictionary<string, string>();

        private IDisposable _tick;
        private GameObject _reverbObject;
        private AudioReverbZone _reverb;
        private string _zoneId = string.Empty;
        private string _bedCue = string.Empty;
        private AudioHandle _bed, _roomTone, _hum, _choir, _drone, _body;
        private ThreatTier _threat;
        private float _stress;
        private float _scriptedTension;
        private float _silenceTimer;
        private float _choirInfluence;

        public AmbienceDirector(IServiceRegistry services, IEventBus events, AudioCueService cues)
        {
            _services = services;
            _events = events;
            _cues = cues;
            _details = new PoissonScheduler(_random, 9f, 2.5f, 40f);
        }

        /// <summary>Smoothed tension 0..1 shared with music and the horror director.</summary>
        public float Tension => _tension.Value;
        public float Stress => _stress;
        public ThreatTier Threat => _threat;
        public bool InSafeRoom { get; private set; }
        public bool InQuietRoom { get; private set; }
        public float ZoneHumPresence { get; private set; }

        /// <summary>
        /// Choir influence 0..1. TODO(interface-change): replace with the coupling contract announced by lead-architecture;
        /// until then derived from player stress and zone hum presence.
        /// </summary>
        public float ChoirInfluence => _choirInfluence;

        public void Initialize()
        {
            _reverbObject = new GameObject("[HollowBelow.Audio.Reverb]");
            UnityEngine.Object.DontDestroyOnLoad(_reverbObject);
            _reverb = _reverbObject.AddComponent<AudioReverbZone>();
            _reverb.reverbPreset = AudioReverbPreset.User;
            _reverb.minDistance = 500f;
            _reverb.maxDistance = 1000f;
            if (ReverbPresetLibrary.TryGet(ReverbPresetLibrary.Default, out var preset)) Apply(preset, 1f, null, 0f);

            _subscriptions.Add(_events.Subscribe<ZoneStateChanged>(OnZoneState));
            _subscriptions.Add(_events.Subscribe<ThreatLevelChanged>(e => _threat = (ThreatTier)(int)e.Current));
            _subscriptions.Add(_events.Subscribe<PlayerVitalsChanged>(e => _stress = e.Stress01));
            _subscriptions.Add(_events.Subscribe<AmbientSilenceRequested>(e => _silenceTimer = Mathf.Max(_silenceTimer, e.Seconds)));
            _subscriptions.Add(_events.Subscribe<ScriptedTensionRequested>(e => _scriptedTension = Mathf.Clamp01(e.Tension01)));
            if (_services.TryResolve(out ITickScheduler scheduler)) _tick = scheduler.Register(this, TickPhase.LateUpdate, 110, TickInterval);
        }

        public void Tick(float deltaTime)
        {
            bool hasListener = _cues.TryGetListener(out Vector3 listener, out Vector3 forward);
            UpdateRooms(hasListener, listener);

            _tension.Update(_threat, _stress, _scriptedTension, deltaTime);
            if (_silenceTimer > 0f) _silenceTimer -= deltaTime;
            _choirInfluence = Mathf.Max(_stress, ZoneHumPresence * 0.5f);

            var bus = _cues.Bus;
            bus.SafeRoom = InSafeRoom;
            bus.QuietRoom = InQuietRoom;
            bus.Hunted = _threat == ThreatTier.Hunting;

            var weights = _soundscape.Update(new SoundscapeInputs
            {
                Tension = _tension.Value,
                ChoirInfluence = _choirInfluence,
                ZoneLiveliness = _liveliness,
                ZoneHumPresence = ZoneHumPresence,
                SilenceRequested = _silenceTimer > 0f,
                InSafeRoom = InSafeRoom,
                Hiding = bus.Hiding,
                Dampened = bus.Dampened
            }, deltaTime);

            EnsureLayer(ref _bed, _bedCue, weights.Base);
            EnsureLayer(ref _roomTone, ToneCue(), Mathf.Max(weights.Base, 0.35f));
            EnsureLayer(ref _hum, "amb.hum.array_40hz", weights.Hum);
            EnsureLayer(ref _choir, "amb.hum.choir_layer", weights.Choir);
            EnsureLayer(ref _drone, "amb.tension.drone_low", weights.TensionLayer);
            EnsureLayer(ref _body, "amb.quiet_room.body", InQuietRoom ? weights.Body : 0f);

            if (hasListener && weights.Detail > 0.05f && _details.Tick(deltaTime, weights.DetailRate))
            {
                PlayDetail(listener, forward, weights.Detail);
            }
        }

        public void Dispose()
        {
            _tick?.Dispose();
            for (int i = 0; i < _subscriptions.Count; i++) _subscriptions[i].Dispose();
            _subscriptions.Clear();
            if (_reverbObject != null) UnityEngine.Object.Destroy(_reverbObject);
        }

        private float _liveliness = 0.5f;

        private void UpdateRooms(bool hasListener, Vector3 listener)
        {
            _proximity.Clear();
            bool safe = false, quiet = false;
            float hum = 0.4f, liveliness = 0.5f;
            int topPriority = int.MinValue;
            string bed = null;
            var volumes = AudioZoneVolume.ActiveVolumes;
            if (hasListener)
            {
                for (int i = 0; i < volumes.Count; i++)
                {
                    var v = volumes[i];
                    float penetration = v.Penetration(listener);
                    if (penetration < -v.BlendWidth) continue;
                    _proximity.Add(new ZoneProximity { PresetId = v.ReverbPreset, Penetration = penetration, BlendWidth = v.BlendWidth, Priority = v.Priority });
                    if (penetration <= 0f || v.Priority < topPriority) continue;
                    topPriority = v.Priority;
                    safe = v.IsSafeRoom;
                    quiet = v.IsQuietRoom;
                    hum = v.HumPresence;
                    liveliness = v.Liveliness;
                    bed = v.BedOverride;
                }
            }
            InSafeRoom = safe;
            InQuietRoom = quiet;
            ZoneHumPresence = hum;
            _liveliness = liveliness;
            _bedCue = string.IsNullOrEmpty(bed) ? BedCue() : bed;

            var weights = ReverbBlendModel.Compute(_proximity);
            if (weights.Count == 0) return;
            ReverbPresetLibrary.TryGet(weights[0].PresetId, out var a);
            ReverbPreset b = null;
            float wb = 0f;
            if (weights.Count > 1 && ReverbPresetLibrary.TryGet(weights[1].PresetId, out b)) wb = weights[1].Weight / (weights[0].Weight + weights[1].Weight);
            if (a != null) Apply(a, 1f - wb, b, wb);
        }

        private void Apply(ReverbPreset a, float wa, ReverbPreset b, float wb)
        {
            float Mix(float x, float y) => b == null ? x : x * wa + y * wb;
            _reverb.decayTime = Mix(a.DecayTime, b?.DecayTime ?? 0f);
            _reverb.decayHFRatio = Mix(a.DecayHfRatio, b?.DecayHfRatio ?? 0f);
            _reverb.room = Mathf.RoundToInt(Mix(a.Room, b?.Room ?? 0f));
            _reverb.roomHF = Mathf.RoundToInt(Mix(a.RoomHf, b?.RoomHf ?? 0f));
            _reverb.roomLF = Mathf.RoundToInt(Mix(a.RoomLf, b?.RoomLf ?? 0f));
            _reverb.reflections = Mathf.RoundToInt(Mix(a.Reflections, b?.Reflections ?? 0f));
            _reverb.reflectionsDelay = Mix(a.ReflectionsDelay, b?.ReflectionsDelay ?? 0f);
            _reverb.reverb = Mathf.RoundToInt(Mix(a.ReverbLevel, b?.ReverbLevel ?? 0f));
            _reverb.reverbDelay = Mix(a.ReverbDelay, b?.ReverbDelay ?? 0f);
            _reverb.diffusion = Mix(a.Diffusion, b?.Diffusion ?? 0f);
            _reverb.density = Mix(a.Density, b?.Density ?? 0f);
            _reverb.HFReference = a.HfReference;
            _reverb.LFReference = a.LfReference;
        }

        private void PlayDetail(Vector3 listener, Vector3 forward, float weight)
        {
            string cue = DetailCues[_random.NextInt(0, DetailCues.Length)];
            // Random direction behind or beside the listener (outside the view cone), 4–15 m away.
            float angle = _random.Range(70f, 290f);
            Vector3 dir = Quaternion.AngleAxis(angle, Vector3.up) * forward;
            Vector3 position = listener + dir * _random.Range(4f, 15f) + Vector3.up * _random.Range(-1f, 2f);
            _cues.Play(AudioCueRequest.At(cue, position, Mathf.Clamp01(weight)));
        }

        private void EnsureLayer(ref AudioHandle handle, string cueId, float weight)
        {
            if (weight <= 0.01f || string.IsNullOrEmpty(cueId))
            {
                if (handle.IsValid) { _cues.Stop(handle, 1.5f); handle = default; }
                return;
            }
            if (!handle.IsValid || !_cues.IsPlaying(handle))
            {
                handle = _cues.Play(AudioCueRequest.UI(cueId, weight));
                return;
            }
            _cues.SetVolume(handle, weight);
        }

        private void OnZoneState(ZoneStateChanged evt)
        {
            if (evt.State != ZoneState.Active || evt.ZoneId == _zoneId) return;
            _zoneId = evt.ZoneId;
            if (_bed.IsValid) { _cues.Stop(_bed, 3f); _bed = default; }
            if (_roomTone.IsValid) { _cues.Stop(_roomTone, 3f); _roomTone = default; }
        }

        private string BedCue() => CueFor(_bedCueByZone, ".bed");

        private string ToneCue() => CueFor(_toneCueByZone, ".room_tone");

        private string CueFor(Dictionary<string, string> cache, string suffix)
        {
            if (string.IsNullOrEmpty(_zoneId)) return string.Empty;
            if (cache.TryGetValue(_zoneId, out string cue)) return cue;
            int dot = _zoneId.IndexOf('.');
            cue = "amb." + (dot >= 0 ? _zoneId.Substring(dot + 1) : _zoneId) + suffix;
            cache.Add(_zoneId, cue);
            return cue;
        }
    }
}
