using System;
using System.Collections.Generic;
using HollowBelow.Audio.Domain;
using HollowBelow.Contracts.Audio;
using HollowBelow.Contracts.Ids;
using HollowBelow.Contracts.Player;
using HollowBelow.Core.Events;
using HollowBelow.Core.Flow;
using HollowBelow.Core.Logging;
using HollowBelow.Core.Services;
using HollowBelow.Core.Settings;
using HollowBelow.Core.Ticking;
using UnityEngine;

namespace HollowBelow.Audio
{
    /// <summary>
    /// Implementation of IAudioCueService (ARCHITECTURE §10.9): pooled AudioSources, voice limits and priorities,
    /// software buses, occlusion (≤ 1 raycast per source per 100 ms), air absorption, near-field, fades.
    /// One tickable in LateUpdate; no allocations while playing (PERFORMANCE_REQUIREMENTS §7).
    /// </summary>
    public sealed class AudioCueService : IAudioCueService, IInitializable, ITickable, IDisposable
    {
        public const int PoolSize = 40;
        public const float OcclusionInterval = 0.1f;
        public const int WorldStaticLayer = GameLayers.WorldStatic; // occluders (ARCHITECTURE §11.1)
        private const int MaxRayHits = 4;
        private const string LogChannel = "Audio";

        private readonly IServiceRegistry _services;
        private readonly IEventBus _events;
        private readonly PooledVoice[] _voices = new PooledVoice[PoolSize];
        private readonly List<VoiceInfo> _voiceInfos = new List<VoiceInfo>(PoolSize);
        private readonly Dictionary<string, VariationSelector> _selectors = new Dictionary<string, VariationSelector>(256);
        private readonly Dictionary<string, float> _lastPlayTime = new Dictionary<string, float>(256);
        private readonly HashSet<string> _warnedIds = new HashSet<string>();
        private readonly RaycastHit[] _hits = new RaycastHit[MaxRayHits];
        private readonly List<AcousticMaterialType> _hitMaterials = new List<AcousticMaterialType>(MaxRayHits);
        private readonly Dictionary<PhysicsMaterial, AcousticMaterialType> _materialCache = new Dictionary<PhysicsMaterial, AcousticMaterialType>();
        private readonly IRandomSource _random = new SystemRandomSource();
        private readonly VoiceLimiter _limiter = new VoiceLimiter(LimitsForRealVoices());

        private AudioCueLibrary _library;
        private AudioBusMixer _bus;
        private IPlayerLocator _player;
        private float _nextPlayerLookup;
        private GameObject _root;
        private IDisposable _tick;
        private IDisposable _settingSub;
        private IDisposable _stateSub;
        private IDisposable _impairmentSub;
        private int _nextHandle = 1;
        private int _occlusionCursor;
        private bool _hasListener;
        private Vector3 _listenerPosition;
        private Vector3 _listenerForward = Vector3.forward;
        private Vector3 _listenerRight = Vector3.right;

        public AudioCueService(IServiceRegistry services, IEventBus events)
        {
            _services = services ?? throw new ArgumentNullException(nameof(services));
            _events = events ?? throw new ArgumentNullException(nameof(events));
        }

        /// <summary>Bus/snapshot/ducking state shared with the other audio services of this assembly.</summary>
        internal AudioBusMixer Bus => _bus;

        internal AudioCueLibrary Library => _library;

        /// <summary>Microphone of the field recorder (S-10): sees every spatial sound that starts playing.</summary>
        internal IAudioTap Tap { get; set; }

        internal bool TryGetListener(out Vector3 position, out Vector3 forward)
        {
            position = _listenerPosition;
            forward = _listenerForward;
            return _hasListener;
        }

        public void Initialize()
        {
            _library = Resources.Load<AudioCueLibrary>(AudioCueLibrary.ResourcePath);
            if (_library == null)
            {
                Log.Warning(LogChannel, "No AudioCueLibrary at Resources/" + AudioCueLibrary.ResourcePath + ". Run 'Hollow Below/Audio/Import Cue Manifest'. All cues are silent until then.");
                _library = ScriptableObject.CreateInstance<AudioCueLibrary>();
            }
            _services.TryResolve(out ISettingsService settings);
            _bus = new AudioBusMixer(settings, Resources.Load<AudioMixerProfile>(AudioMixerProfile.ResourcePath));

            _root = new GameObject("[HollowBelow.Audio]");
            UnityEngine.Object.DontDestroyOnLoad(_root);
            for (int i = 0; i < PoolSize; i++) _voices[i] = new PooledVoice(_root.transform, i);

            if (_services.TryResolve(out ITickScheduler scheduler)) _tick = scheduler.Register(this, TickPhase.LateUpdate, 100);
            else Log.Error(LogChannel, "ITickScheduler missing – audio will not update.");
            _settingSub = _events.Subscribe<SettingChanged>(OnSettingChanged);
            _stateSub = _events.Subscribe<GameStateChanged>(OnGameStateChanged);
            _impairmentSub = _events.Subscribe<HearingImpairmentRequested>(OnHearingImpairment);
        }

        public bool HasCue(string cueId) => _library != null && _library.TryGet(cueId, out var def) && def.Clips != null && def.Clips.Length > 0;

        public AudioHandle Play(in AudioCueRequest request) => Play(request, false);

        /// <summary>Plays a cue; <paramref name="phantom"/> marks sounds that exist only in Ada's perception (never recorded).</summary>
        internal AudioHandle Play(in AudioCueRequest request, bool phantom)
        {
            if (!_library.TryGet(request.CueId, out var def))
            {
                WarnOnce(request.CueId, "Unknown audio cue '" + request.CueId + "'.");
                return default;
            }
            var clips = def.Clips;
            if (clips == null || clips.Length == 0)
            {
                WarnOnce(request.CueId, "Audio cue '" + request.CueId + "' has no clips yet (asset status: missing).");
                return default;
            }

            var spec = def.Spec;
            float now = Time.unscaledTime;
            if (spec.CooldownSeconds > 0f && _lastPlayTime.TryGetValue(spec.Id, out float last) && now - last < spec.CooldownSeconds) return default;

            int slot = AcquireSlot(spec);
            if (slot < 0) return default;
            _lastPlayTime[spec.Id] = now;

            if (!_selectors.TryGetValue(spec.Id, out var selector) || selector.Count != clips.Length)
            {
                selector = new VariationSelector(clips.Length, spec.Selection, spec.NoRepeatDepth, _random);
                _selectors[spec.Id] = selector;
            }
            var clip = clips[selector.Next()];
            if (clip == null)
            {
                WarnOnce(request.CueId, "Audio cue '" + request.CueId + "' has an empty clip slot.");
                return default;
            }

            spec.RollInstance(_random, out float volumeDb, out float pitch);
            var voice = _voices[slot];
            voice.Handle = NextHandle();
            voice.Definition = def;
            voice.CueLinear = AudioMath.DbToLinear(volumeDb);
            voice.ExternalVolume = request.Volume01;
            voice.StartTime = now;
            voice.Follow = request.Follow;
            voice.HasFollow = request.Follow != null;
            voice.FadeGain = 1f;
            voice.NextOcclusionTime = now;

            bool is2D = request.Is2D || spec.Spatial == SpatialMode.TwoD;
            var source = voice.Source;
            source.clip = clip;
            source.loop = spec.Loop;
            source.pitch = pitch;
            source.priority = spec.Priority;
            source.spatialBlend = is2D ? 0f : 1f;
            source.spread = def.Spread;
            source.panStereo = 0f;
            source.ignoreListenerPause = def.Group == MixerGroup.UI;
            source.outputAudioMixerGroup = _bus.UsesMixer ? _bus.Profile.GroupFor(def.Group) : null;
            if (!is2D)
            {
                source.minDistance = spec.MinDistance;
                source.maxDistance = spec.MaxDistance;
                source.SetCustomCurve(AudioSourceCurveType.CustomRolloff, RolloffCurves.Get(spec.Curve));
            }
            voice.Transform.position = voice.HasFollow ? request.Follow.position : request.Position;
            voice.LowPass.cutoffFrequency = 22000f;
            voice.GameObject.SetActive(true);
            ApplyVolume(voice, 0f);
            source.Play();
            if (Tap != null && !is2D) Tap.OnSpatialSoundPlayed(spec.Id, voice.Transform.position, voice.CueLinear * voice.ExternalVolume, phantom);
            return new AudioHandle(voice.Handle);
        }

        public void Stop(AudioHandle handle, float fadeOutSeconds = 0f)
        {
            var voice = Find(handle);
            if (voice == null) return;
            if (fadeOutSeconds <= 0f)
            {
                voice.Release();
                return;
            }
            voice.FadeDuration = fadeOutSeconds;
            voice.FadeRemaining = fadeOutSeconds;
        }

        public bool IsPlaying(AudioHandle handle) => Find(handle) != null;

        /// <summary>Signed pitch and band limits of a playing cue (tape analysis). Negative pitch plays backwards.</summary>
        internal void SetVoiceShape(AudioHandle handle, float pitch, float lowPassHz, float highPassHz)
        {
            var voice = Find(handle);
            if (voice == null) return;
            voice.Source.pitch = pitch;
            voice.MaxLowPassHz = Mathf.Clamp(lowPassHz, 10f, 22000f);
            voice.HighPass.cutoffFrequency = Mathf.Clamp(highPassHz, 10f, 22000f);
        }

        /// <summary>Changes the instance volume (0..1) of a playing cue, e.g. ambience layer weights.</summary>
        internal void SetVolume(AudioHandle handle, float volume01)
        {
            var voice = Find(handle);
            if (voice != null) voice.ExternalVolume = Mathf.Clamp01(volume01);
        }

        public void Tick(float deltaTime)
        {
            UpdateListener();
            _bus.Tick(deltaTime);
            float now = Time.unscaledTime;
            int raysThisFrame = 0;

            for (int i = 0; i < PoolSize; i++)
            {
                var voice = _voices[i];
                if (!voice.IsActive) continue;

                if (voice.HasFollow)
                {
                    if (voice.Follow == null) { voice.Release(); continue; }
                    voice.Transform.position = voice.Follow.position;
                }

                if (!voice.Source.isPlaying && !AudioListener.pause && !voice.Source.loop)
                {
                    voice.Release();
                    continue;
                }

                if (voice.FadeDuration > 0f)
                {
                    voice.FadeRemaining -= deltaTime;
                    if (voice.FadeRemaining <= 0f) { voice.Release(); continue; }
                    voice.FadeGain = voice.FadeRemaining / voice.FadeDuration;
                }

                // Staggered occlusion: each voice at most every 100 ms, and at most PoolSize/4 rays per frame.
                if (_hasListener && voice.Definition.Spec.Occludable && voice.Source.spatialBlend > 0f
                    && now >= voice.NextOcclusionTime && raysThisFrame < PoolSize / 4 && i % 4 == _occlusionCursor)
                {
                    CastOcclusionRay(voice);
                    voice.NextOcclusionTime = now + OcclusionInterval;
                    raysThisFrame++;
                }

                ApplyVolume(voice, deltaTime);
            }
            _occlusionCursor = (_occlusionCursor + 1) & 3;
        }

        public void Dispose()
        {
            _tick?.Dispose();
            _settingSub?.Dispose();
            _stateSub?.Dispose();
            _impairmentSub?.Dispose();
            if (_root != null) UnityEngine.Object.Destroy(_root);
        }

        private void ApplyVolume(PooledVoice voice, float deltaTime)
        {
            var def = voice.Definition;
            var spec = def.Spec;
            float gain = voice.CueLinear * voice.ExternalVolume * voice.FadeGain;
            if (!_bus.UsesMixer) gain *= _bus.GainFor(def.Group);

            float cutoff = 22000f;
            if (voice.Source.spatialBlend > 0f && _hasListener)
            {
                Vector3 offset = voice.Transform.position - _listenerPosition;
                float distance = offset.magnitude;
                cutoff = AttenuationModel.AirAbsorptionCutoffHz(distance);
                if (spec.Occludable)
                {
                    var occlusion = voice.Smoother.Update(voice.RayHistory.Evaluate(spec.OcclusionStrength), deltaTime);
                    gain *= AudioMath.DbToLinear(occlusion.VolumeDb);
                    if (occlusion.LowPassHz < cutoff) cutoff = occlusion.LowPassHz;
                }
                if (spec.Spatial == SpatialMode.ThreeDNearField)
                {
                    float lateral = distance > 0.0001f ? Vector3.Dot(offset / distance, _listenerRight) : 0f;
                    var near = NearFieldModel.Evaluate(distance, lateral, def.Spread);
                    voice.Source.spatialBlend = 1f - 0.6f * near.NearBlend;
                    voice.Source.panStereo = near.Pan * near.NearBlend;
                    voice.Source.spread = near.SpreadDegrees;
                }
            }
            if (!_bus.UsesMixer && AudioBusMixer.IsWorld(def.Group) && _bus.WorldLowPassHz < cutoff) cutoff = _bus.WorldLowPassHz;
            if (voice.MaxLowPassHz < cutoff) cutoff = voice.MaxLowPassHz;
            voice.Source.volume = Mathf.Clamp01(gain);
            voice.LowPass.cutoffFrequency = cutoff;
        }

        private void CastOcclusionRay(PooledVoice voice)
        {
            Vector3 target = voice.Transform.position;
            Vector3 toSource = target - _listenerPosition;
            float distance = toSource.magnitude;
            _hitMaterials.Clear();
            if (distance > 0.05f)
            {
                Vector3 side = Vector3.Cross(toSource / distance, Vector3.up);
                if (side.sqrMagnitude < 0.0001f) side = _listenerRight;
                target += side.normalized * voice.RayHistory.NextLateralOffset;
                Vector3 dir = target - _listenerPosition;
                float length = dir.magnitude;
                int count = Physics.RaycastNonAlloc(_listenerPosition, dir / length, _hits, length, 1 << WorldStaticLayer, QueryTriggerInteraction.Ignore);
                for (int h = 0; h < count; h++) _hitMaterials.Add(MaterialOf(_hits[h].collider));
            }
            voice.RayHistory.Record(_hitMaterials, _hitMaterials.Count);
        }

        private AcousticMaterialType MaterialOf(Collider collider)
        {
            var material = collider != null ? collider.sharedMaterial : null;
            if (material == null) return AcousticMaterialType.Concrete;
            if (_materialCache.TryGetValue(material, out var type)) return type;
            type = SurfaceAcoustics.FromPhysicsMaterialName(material.name);
            _materialCache.Add(material, type);
            return type;
        }

        private int AcquireSlot(AudioCueSpec spec)
        {
            _voiceInfos.Clear();
            int free = -1;
            for (int i = 0; i < PoolSize; i++)
            {
                var v = _voices[i];
                if (!v.IsActive)
                {
                    if (free < 0) free = i;
                    continue;
                }
                _voiceInfos.Add(new VoiceInfo
                {
                    Handle = v.Handle,
                    Category = v.Definition.Spec.Category,
                    EventId = v.Definition.Id,
                    Priority = v.Definition.Spec.Priority,
                    StartTime = v.StartTime,
                    AudibleVolume = v.Source.volume
                });
            }
            var result = _limiter.Request(spec, _voiceInfos, out int victim);
            if (result == VoiceRequestResult.Reject) return -1;
            if (result == VoiceRequestResult.AcceptBySteal)
            {
                var stolen = Find(new AudioHandle(victim));
                if (stolen == null) return free;
                stolen.Release();
                return Array.IndexOf(_voices, stolen);
            }
            if (free >= 0) return free;
            // Pool exhausted without category pressure: steal the least important, oldest voice.
            int best = -1;
            for (int i = 0; i < PoolSize; i++)
            {
                var v = _voices[i];
                if (v.Definition.Spec.Priority < spec.Priority) continue;
                if (best < 0 || v.Definition.Spec.Priority > _voices[best].Definition.Spec.Priority
                    || (v.Definition.Spec.Priority == _voices[best].Definition.Spec.Priority && v.StartTime < _voices[best].StartTime)) best = i;
            }
            if (best >= 0) _voices[best].Release();
            return best;
        }

        private PooledVoice Find(AudioHandle handle)
        {
            if (!handle.IsValid) return null;
            for (int i = 0; i < PoolSize; i++) if (_voices[i].Handle == handle.Id) return _voices[i];
            return null;
        }

        private int NextHandle()
        {
            int handle = _nextHandle++;
            if (_nextHandle == int.MaxValue) _nextHandle = 1;
            return handle;
        }

        private void UpdateListener()
        {
            if (_player == null && Time.unscaledTime >= _nextPlayerLookup)
            {
                _services.TryResolve(out _player);
                _nextPlayerLookup = Time.unscaledTime + 2f;
            }
            if (_player != null && _player.TryGetPose(out var pose))
            {
                _listenerPosition = pose.EyePosition;
                _listenerForward = pose.Forward.sqrMagnitude > 0.0001f ? pose.Forward.normalized : Vector3.forward;
                _listenerRight = Vector3.Cross(Vector3.up, _listenerForward).normalized;
                _hasListener = true;
            }
            else
            {
                _hasListener = false;
            }
        }

        private void OnSettingChanged(SettingChanged evt)
        {
            if (evt.Key == null || !evt.Key.StartsWith("audio.", StringComparison.Ordinal)) return;
            _bus.ReadSettings();
            if (evt.Key == Contracts.Settings.SettingKeys.MonoAudio && _services.TryResolve(out ISettingsService settings))
            {
                // Changing the speaker mode resets the audio system (Unity stops all sounds); acceptable in the options menu.
                var config = AudioSettings.GetConfiguration();
                var mode = settings.GetBool(Contracts.Settings.SettingKeys.MonoAudio, false) ? AudioSpeakerMode.Mono : AudioSpeakerMode.Stereo;
                if (config.speakerMode != mode)
                {
                    config.speakerMode = mode;
                    AudioSettings.Reset(config);
                }
            }
        }

        private void OnGameStateChanged(GameStateChanged evt)
        {
            bool paused = evt.Current == GameState.Paused;
            AudioListener.pause = paused;
            _bus.Ducking.SetTrigger(DuckTriggers.Pause, paused || evt.Current == GameState.MainMenu);
        }

        private void OnHearingImpairment(HearingImpairmentRequested evt) => _bus.Impairment.Request(evt.Intensity01, evt.DurationSeconds);

        private void WarnOnce(string id, string message)
        {
            if (_warnedIds.Add(id ?? string.Empty)) Log.Warning(LogChannel, message);
        }

        /// <summary>Category limits sized to the 32 real voices of PERFORMANCE_REQUIREMENTS §6.</summary>
        private static Dictionary<AudioCategory, int> LimitsForRealVoices()
        {
            var limits = VoiceLimiter.DefaultLimits();
            limits[AudioCategory.Creature] = 8;
            limits[AudioCategory.Environment] = 8;
            limits[AudioCategory.Ambience] = 6;
            return limits;
        }
    }

    /// <summary>Listens to spatial sounds as they start (field recorder microphone).</summary>
    internal interface IAudioTap
    {
        void OnSpatialSoundPlayed(string cueId, Vector3 position, float level01, bool phantom);
    }
}
