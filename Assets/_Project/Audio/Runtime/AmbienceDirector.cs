using System;
using System.Collections.Generic;
using HollowBelow.Audio.Domain;
using HollowBelow.Contracts.Audio;
using HollowBelow.Contracts.Coupling;
using HollowBelow.Contracts.Perception;
using HollowBelow.Contracts.World;
using HollowBelow.Core.Events;
using HollowBelow.Core.Logging;
using HollowBelow.Core.Services;
using HollowBelow.Core.Ticking;
using UnityEngine;

namespace HollowBelow.Audio
{
    /// <summary>
    /// Zone ambience, room tone, hum, choir layer, incidental details, room acoustics and tension (docs/systems/audio.md §4.3, §7).
    /// Inputs: ZoneStateChanged (zone rows of Content/audio_zones.tsv), AudioZoneChanged (audiozone.* rows: preset, bed, room tone, room layer),
    /// IHumField (hum presence, quiet rooms), CouplingChanged (choir layer, dampening), ThreatLevelChanged, NearestEnemyChanged,
    /// TensionPhaseChanged (pacing authority gameplay-ai, ADR-029). Ticks at 10 Hz.
    /// </summary>
    public sealed class AmbienceDirector : IInitializable, ITickable, IDisposable
    {
        public const string ZonesResourcePath = "HollowBelow/audio_zones";
        private const float TickInterval = 0.1f;
        private const float ReverbFadeSeconds = 1.5f;
        private static readonly string[] DetailCues =
        {
            "sfx.detail.drip", "sfx.detail.creak_metal", "sfx.detail.vent_flutter", "sfx.detail.salt_tick",
            "sfx.detail.pipe_ping", "sfx.detail.fluorescent_flicker", "sfx.detail.distant_door", "sfx.detail.wind_gust"
        };

        private readonly IServiceRegistry _services;
        private readonly IEventBus _events;
        private readonly AudioCueService _cues;
        private readonly AdaptiveSoundscapeModel _soundscape = new AdaptiveSoundscapeModel();
        private readonly PacingTension _tension = new PacingTension();
        private readonly IRandomSource _random = new SystemRandomSource();
        private readonly PoissonScheduler _details;
        private readonly List<IDisposable> _subscriptions = new List<IDisposable>();
        private readonly Dictionary<string, string> _bedByZone = new Dictionary<string, string>();
        private readonly Dictionary<string, string> _toneByZone = new Dictionary<string, string>();
        private Dictionary<string, AudioZoneSettings> _zones = new Dictionary<string, AudioZoneSettings>();

        private IHumField _humField;
        private IDisposable _tick;
        private GameObject _reverbObject;
        private AudioReverbZone _reverb;
        private ReverbPreset _reverbFrom;
        private ReverbPreset _reverbTo;
        private float _reverbBlend = 1f;
        private string _zoneBed = string.Empty, _zoneTone = string.Empty;
        private AudioZoneSettings _audioZone;
        private AudioHandle _bed, _roomTone, _layer, _hum, _choir, _drone, _body;
        private string _bedPlaying = string.Empty, _tonePlaying = string.Empty, _layerPlaying = string.Empty;
        private PacingPhase _phase = PacingPhase.Calm;
        private float _phaseIntensity;
        private float _scriptedTension;
        private float _humIntensity = 0.5f;
        private float _silenceTimer;

        public AmbienceDirector(IServiceRegistry services, IEventBus events, AudioCueService cues)
        {
            _services = services;
            _events = events;
            _cues = cues;
            _details = new PoissonScheduler(_random, 9f, 2.5f, 40f);
        }

        /// <summary>Smoothed tension 0..1 (mapped from TensionPhaseChanged + threat, not an own pacing model – ADR-029).</summary>
        public float Tension => _tension.Value;
        public ThreatTier Threat { get; private set; }
        public PacingPhase Phase => _phase;
        public float PhaseIntensity => _phaseIntensity;
        /// <summary>Authoritative coupling from gameplay-ai (ADR-021).</summary>
        public float Coupling { get; private set; }
        public bool Dampened { get; private set; }
        public bool InSafeRoom { get; private set; }
        public bool InQuietRoom { get; private set; }
        public float HumPresence { get; private set; }
        public bool HasNearestEnemy { get; private set; }
        public float NearestEnemyDistance { get; private set; } = float.MaxValue;
        public string NearestEnemyId { get; private set; } = string.Empty;

        public void Initialize()
        {
            _reverbObject = new GameObject("[HollowBelow.Audio.Reverb]");
            UnityEngine.Object.DontDestroyOnLoad(_reverbObject);
            _reverb = _reverbObject.AddComponent<AudioReverbZone>();
            _reverb.reverbPreset = AudioReverbPreset.User;
            _reverb.minDistance = 500f;
            _reverb.maxDistance = 1000f;
            ReverbPresetLibrary.TryGet(ReverbPresetLibrary.Default, out _reverbTo);
            ApplyReverb(_reverbTo, _reverbTo, 1f);

            LoadZoneTable();
            _services.TryResolve(out _humField);
            _subscriptions.Add(_events.Subscribe<ZoneStateChanged>(OnZoneState));
            _subscriptions.Add(_events.Subscribe<AudioZoneChanged>(OnAudioZone));
            _subscriptions.Add(_events.Subscribe<ThreatLevelChanged>(OnThreat));
            _subscriptions.Add(_events.Subscribe<NearestEnemyChanged>(OnNearestEnemy));
            _subscriptions.Add(_events.Subscribe<CouplingChanged>(OnCoupling));
            _subscriptions.Add(_events.Subscribe<TensionPhaseChanged>(OnPhase));
            _subscriptions.Add(_events.Subscribe<HumIntensityChanged>(OnHumIntensity));
            _subscriptions.Add(_events.Subscribe<AmbientSilenceRequested>(OnSilence));
            _subscriptions.Add(_events.Subscribe<ScriptedTensionRequested>(OnScriptedTension));
            if (_services.TryResolve(out ITickScheduler scheduler)) _tick = scheduler.Register(this, TickPhase.LateUpdate, 110, TickInterval);
        }

        public void Tick(float deltaTime)
        {
            bool hasListener = _cues.TryGetListener(out Vector3 listener, out Vector3 forward);
            if (_humField == null) _services.TryResolve(out _humField);
            HumPresence = hasListener && _humField != null ? _humField.GetPresence(listener) : 0.3f;
            InQuietRoom = hasListener && _humField != null && _humField.IsQuietRoom(listener);
            InSafeRoom = InQuietRoom || (_audioZone != null && _audioZone.SafeRoom);

            _tension.Update(_phase, Mathf.Max(_phaseIntensity, _scriptedTension), Threat, deltaTime);
            if (_silenceTimer > 0f) _silenceTimer -= deltaTime;

            var bus = _cues.Bus;
            bus.SafeRoom = InSafeRoom;
            bus.QuietRoom = InQuietRoom;
            bus.Hunted = Threat == ThreatTier.Hunting;
            bus.Dampened = Dampened;
            bus.Ducking.SetTrigger(DuckTriggers.CreatureNear, HasNearestEnemy && NearestEnemyDistance < 8f);

            var weights = _soundscape.Update(new SoundscapeInputs
            {
                Tension = _tension.Value,
                ChoirInfluence = Coupling,
                ZoneLiveliness = _audioZone != null ? _audioZone.Liveliness : 0.5f,
                ZoneHumPresence = HumPresence,
                SilenceRequested = _silenceTimer > 0f,
                InSafeRoom = InSafeRoom,
                Hiding = bus.Hiding,
                Dampened = Dampened
            }, deltaTime);

            string bed = _audioZone != null && _audioZone.Bed.Length > 0 ? _audioZone.Bed : _zoneBed;
            string tone = _audioZone != null && _audioZone.RoomTone.Length > 0 ? _audioZone.RoomTone : _zoneTone;
            EnsureLayer(ref _bed, ref _bedPlaying, bed, weights.Base);
            EnsureLayer(ref _roomTone, ref _tonePlaying, tone, Mathf.Max(weights.Base, 0.35f));
            EnsureLayer(ref _layer, ref _layerPlaying, _audioZone != null ? _audioZone.Layer : string.Empty, Mathf.Max(weights.Base, InQuietRoom ? 1f : 0f));
            EnsureFixedLayer(ref _hum, "amb.hum.array_40hz", weights.Hum * HumVoicing.Level(_humIntensity));
            if (_hum.IsValid) _cues.SetVoiceShape(_hum, HumVoicing.PitchRatio(_humIntensity, Coupling), 22000f, 10f);
            EnsureFixedLayer(ref _choir, "amb.hum.choir_layer", weights.Choir);
            EnsureFixedLayer(ref _drone, "amb.tension.drone_low", weights.TensionLayer);
            EnsureFixedLayer(ref _body, "amb.quiet_room.body", InQuietRoom ? weights.Body : 0f);

            if (_reverbBlend < 1f)
            {
                _reverbBlend = Mathf.Min(1f, _reverbBlend + deltaTime / ReverbFadeSeconds);
                ApplyReverb(_reverbFrom, _reverbTo, _reverbBlend);
            }

            if (hasListener && weights.Detail > 0.05f && _details.Tick(deltaTime, weights.DetailRate)) PlayDetail(listener, forward, weights.Detail);
        }

        public void Dispose()
        {
            _tick?.Dispose();
            for (int i = 0; i < _subscriptions.Count; i++) _subscriptions[i].Dispose();
            _subscriptions.Clear();
            if (_reverbObject != null) UnityEngine.Object.Destroy(_reverbObject);
        }

        private void LoadZoneTable()
        {
            var asset = Resources.Load<TextAsset>(ZonesResourcePath);
            if (asset == null)
            {
                Log.Warning("Audio", "Resources/" + ZonesResourcePath + " missing (run 'Hollow Below/Audio/Import Cue Manifest'); using default acoustics.");
                return;
            }
            var errors = new List<string>();
            _zones = AudioZoneTable.Parse(asset.text, null, null, errors);
            for (int i = 0; i < errors.Count; i++) Log.Error("Audio", "audio_zones.tsv " + errors[i]);
        }

        private void OnAudioZone(AudioZoneChanged evt)
        {
            if (!_zones.TryGetValue(evt.AudioZoneId, out var zone))
            {
                if (!string.IsNullOrEmpty(evt.AudioZoneId)) Log.Warning("Audio", "Unknown audio zone '" + evt.AudioZoneId + "' (add it to Audio/Content/audio_zones.tsv).");
                _audioZone = null;
                return;
            }
            _audioZone = zone;
            if (ReverbPresetLibrary.TryGet(zone.ReverbPreset, out var preset) && preset != _reverbTo)
            {
                _reverbFrom = _reverbTo;
                _reverbTo = preset;
                _reverbBlend = 0f;
            }
        }

        private void OnZoneState(ZoneStateChanged evt)
        {
            if (evt.State != ZoneState.Active) return;
            // Zone defaults come from the zone rows of audio_zones.tsv (bed ids defined by world-environment, ADR-030).
            if (_zones.TryGetValue(evt.ZoneId, out var zone))
            {
                _zoneBed = zone.Bed;
                _zoneTone = zone.RoomTone;
                return;
            }
            _zoneBed = CueFor(_bedByZone, evt.ZoneId, ".bed");
            _zoneTone = CueFor(_toneByZone, evt.ZoneId, ".room_tone");
        }

        private void OnHumIntensity(HumIntensityChanged evt) => _humIntensity = Mathf.Clamp01(evt.Intensity01);

        private void OnThreat(ThreatLevelChanged evt) => Threat = (ThreatTier)(int)evt.Current;

        private void OnNearestEnemy(NearestEnemyChanged evt)
        {
            HasNearestEnemy = evt.HasEnemy;
            NearestEnemyDistance = evt.HasEnemy ? evt.DistanceMeters : float.MaxValue;
            NearestEnemyId = evt.EnemyId;
        }

        private void OnCoupling(CouplingChanged evt)
        {
            Coupling = Mathf.Clamp01(evt.Coupling01);
            Dampened = evt.IsDampened;
        }

        private void OnPhase(TensionPhaseChanged evt)
        {
            _phase = (PacingPhase)(int)evt.Current;
            _phaseIntensity = evt.Intensity01;
        }

        private void OnSilence(AmbientSilenceRequested evt) => _silenceTimer = Mathf.Max(_silenceTimer, evt.Seconds);

        private void OnScriptedTension(ScriptedTensionRequested evt) => _scriptedTension = Mathf.Clamp01(evt.Tension01);

        private void ApplyReverb(ReverbPreset a, ReverbPreset b, float t)
        {
            if (a == null || b == null) return;
            _reverb.decayTime = Mathf.Lerp(a.DecayTime, b.DecayTime, t);
            _reverb.decayHFRatio = Mathf.Lerp(a.DecayHfRatio, b.DecayHfRatio, t);
            _reverb.room = Mathf.RoundToInt(Mathf.Lerp(a.Room, b.Room, t));
            _reverb.roomHF = Mathf.RoundToInt(Mathf.Lerp(a.RoomHf, b.RoomHf, t));
            _reverb.roomLF = Mathf.RoundToInt(Mathf.Lerp(a.RoomLf, b.RoomLf, t));
            _reverb.reflections = Mathf.RoundToInt(Mathf.Lerp(a.Reflections, b.Reflections, t));
            _reverb.reflectionsDelay = Mathf.Lerp(a.ReflectionsDelay, b.ReflectionsDelay, t);
            _reverb.reverb = Mathf.RoundToInt(Mathf.Lerp(a.ReverbLevel, b.ReverbLevel, t));
            _reverb.reverbDelay = Mathf.Lerp(a.ReverbDelay, b.ReverbDelay, t);
            _reverb.diffusion = Mathf.Lerp(a.Diffusion, b.Diffusion, t);
            _reverb.density = Mathf.Lerp(a.Density, b.Density, t);
            _reverb.HFReference = b.HfReference;
            _reverb.LFReference = b.LfReference;
        }

        private void PlayDetail(Vector3 listener, Vector3 forward, float weight)
        {
            string cue = DetailCues[_random.NextInt(0, DetailCues.Length)];
            // Behind or beside the listener (outside the view cone), 4–15 m away.
            Vector3 dir = Quaternion.AngleAxis(_random.Range(70f, 290f), Vector3.up) * forward;
            Vector3 position = listener + dir * _random.Range(4f, 15f) + Vector3.up * _random.Range(-1f, 2f);
            _cues.Play(AudioCueRequest.At(cue, position, Mathf.Clamp01(weight)));
        }

        private void EnsureLayer(ref AudioHandle handle, ref string playing, string cueId, float weight)
        {
            if (handle.IsValid && !string.Equals(playing, cueId, StringComparison.Ordinal))
            {
                _cues.Stop(handle, 3f);
                handle = default;
            }
            playing = cueId ?? string.Empty;
            EnsureFixedLayer(ref handle, cueId, weight);
        }

        private void EnsureFixedLayer(ref AudioHandle handle, string cueId, float weight)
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

        private static string CueFor(Dictionary<string, string> cache, string zoneId, string suffix)
        {
            if (string.IsNullOrEmpty(zoneId)) return string.Empty;
            if (cache.TryGetValue(zoneId, out string cue)) return cue;
            int dot = zoneId.IndexOf('.');
            cue = "amb." + (dot >= 0 ? zoneId.Substring(dot + 1) : zoneId) + suffix;
            cache.Add(zoneId, cue);
            return cue;
        }
    }
}
