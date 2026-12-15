using System;
using HollowBelow.Audio.Domain;
using HollowBelow.Contracts.Audio;
using HollowBelow.Core.Events;
using HollowBelow.Core.Services;
using HollowBelow.Core.Ticking;
using HollowBelow.Story;
using UnityEngine;

namespace HollowBelow.Audio
{
    /// <summary>
    /// Adaptive music (docs/systems/audio.md §6). MusicStateMachine decides; this class crossfades two looping stems per state
    /// (A = base, B = intensity, B follows tension) and fires stingers. Bar-quantised scheduling follows once final stems
    /// with known tempo exist; until then transitions are timed crossfades.
    /// </summary>
    public sealed class MusicDirector : IInitializable, ITickable, IDisposable
    {
        private readonly IServiceRegistry _services;
        private readonly IEventBus _events;
        private readonly AudioCueService _cues;
        private readonly AmbienceDirector _ambience;
        private readonly MusicStateMachine _machine = new MusicStateMachine();
        private readonly string[] _stemA;
        private readonly string[] _stemB;

        private IDisposable _tick;
        private IDisposable _requestSub;
        private IDisposable _scriptSub;
        private MusicState? _override;
        private AudioHandle _a, _b;
        private float _bLevel;
        private float _stingerDuck;

        public MusicDirector(IServiceRegistry services, IEventBus events, AudioCueService cues, AmbienceDirector ambience)
        {
            _services = services;
            _events = events;
            _cues = cues;
            _ambience = ambience;
            var states = (MusicState[])Enum.GetValues(typeof(MusicState));
            _stemA = new string[states.Length];
            _stemB = new string[states.Length];
            for (int i = 0; i < states.Length; i++)
            {
                string name = states[i].ToString().ToLowerInvariant();
                _stemA[i] = "mus." + name + ".stem_a";
                _stemB[i] = "mus." + name + ".stem_b";
            }
        }

        public MusicState Current => _machine.Current;

        public void Initialize()
        {
            _machine.StateChanged += OnStateChanged;
            _requestSub = _events.Subscribe<MusicStateRequested>(OnRequest);
            _scriptSub = _events.Subscribe<StoryScriptEventRaised>(OnScriptEvent);
            if (_services.TryResolve(out ITickScheduler scheduler)) _tick = scheduler.Register(this, TickPhase.LateUpdate, 120, 0.1f);
        }

        public void Tick(float deltaTime)
        {
            var threat = _ambience.Threat;
            _machine.Update(new MusicInputs
            {
                Tension = _ambience.Tension,
                ChaseActive = threat == ThreatTier.Hunting,
                CreatureAware = threat >= ThreatTier.Searching,
                InSafeRoom = _ambience.InSafeRoom,
                ScriptOverride = _override
            }, deltaTime);

            if (_b.IsValid)
            {
                float target = Mathf.Clamp01((_ambience.Tension - 0.2f) / 0.6f);
                _bLevel = Mathf.MoveTowards(_bLevel, target, deltaTime * 0.25f);
                _cues.SetVolume(_b, _bLevel);
            }
            if (_stingerDuck > 0f)
            {
                _stingerDuck -= deltaTime;
                if (_stingerDuck <= 0f) _cues.Bus.Ducking.SetTrigger(DuckTriggers.HorrorStinger, false);
            }
        }

        public void Dispose()
        {
            _tick?.Dispose();
            _requestSub?.Dispose();
            _scriptSub?.Dispose();
            _machine.StateChanged -= OnStateChanged;
        }

        // MUSIC commands of dialogue scripts (Story publishes them as StoryScriptEventRaised).
        private void OnScriptEvent(StoryScriptEventRaised evt)
        {
            if (evt.Kind == StoryScriptEventKind.Music) OnRequest(new MusicStateRequested(evt.Argument));
        }

        private void OnRequest(MusicStateRequested request)
        {
            if (request.State == "release") { _override = null; return; }
            if (MusicStateMachine.TryParse(request.State, out var state)) _override = state;
        }

        private void OnStateChanged(MusicTransition transition)
        {
            float fade = transition.FadeSeconds;
            if (_a.IsValid) _cues.Stop(_a, fade);
            if (_b.IsValid) _cues.Stop(_b, fade);
            _a = default;
            _b = default;

            if (!string.IsNullOrEmpty(transition.StingerEventId))
            {
                _cues.Play(AudioCueRequest.UI(transition.StingerEventId));
                _cues.Bus.Ducking.SetTrigger(DuckTriggers.HorrorStinger, true);
                _stingerDuck = 1.5f;
            }
            if (transition.To == MusicState.Silence) return;

            int index = (int)transition.To;
            _a = _cues.Play(AudioCueRequest.UI(_stemA[index]));
            _bLevel = 0f;
            _b = _cues.Play(AudioCueRequest.UI(_stemB[index], 0f));
        }
    }
}
