using System;
using HollowBelow.Audio.Domain;
using HollowBelow.Contracts.Audio;
using HollowBelow.Contracts.Perception;
using HollowBelow.Core.Events;
using HollowBelow.Core.Services;
using HollowBelow.Core.Ticking;
using UnityEngine;

namespace HollowBelow.Audio
{
    /// <summary>
    /// Breathing, vocalisation and state layers of the Listener, Watcher and Hunter, driven by EnemyStateChanged (ADR-029).
    /// Locomotion (steps, keys, baton) is played by gameplay-ai. Barks are dialogue sequences; this director requests them via
    /// CreatureBarkRequested (Story plays the line with subtitles). Real creature cues feed the HorrorDirector's trust budget.
    /// </summary>
    public sealed class CreatureAudioDirector : IInitializable, ITickable, IDisposable
    {
        public const int MaxCreatures = 6;

        private sealed class Creature
        {
            public int InstanceId;
            public bool Active;
            public CreatureArchetype Archetype;
            public CreatureState State;
            public Transform Follow;
            public CreatureVoiceSettings Settings;
            public BreathingPattern Breathing;
            public PoissonScheduler Barks;
            public AudioHandle Loop;
            public string LoopCue = string.Empty;
        }

        private readonly IServiceRegistry _services;
        private readonly IEventBus _events;
        private readonly AudioCueService _cues;
        private readonly HorrorDirectorService _horror;
        private readonly IRandomSource _random = new SystemRandomSource();
        private readonly Creature[] _creatures = new Creature[MaxCreatures];
        private IDisposable _tick;
        private IDisposable _sub;

        public CreatureAudioDirector(IServiceRegistry services, IEventBus events, AudioCueService cues, HorrorDirectorService horror)
        {
            _services = services;
            _events = events;
            _cues = cues;
            _horror = horror;
            for (int i = 0; i < MaxCreatures; i++)
            {
                _creatures[i] = new Creature { Breathing = new BreathingPattern(_random), Barks = new PoissonScheduler(_random, 30f, 4f, 120f) };
            }
        }

        public void Initialize()
        {
            _sub = _events.Subscribe<EnemyStateChanged>(OnEnemyState);
            if (_services.TryResolve(out ITickScheduler scheduler)) _tick = scheduler.Register(this, TickPhase.LateUpdate, 105);
        }

        public void Tick(float deltaTime)
        {
            for (int i = 0; i < MaxCreatures; i++)
            {
                var c = _creatures[i];
                if (!c.Active) continue;
                if (c.Follow == null) { Deactivate(c); continue; }

                if (c.Settings.Breathes)
                {
                    var breath = c.Breathing.Update(deltaTime);
                    string cue = breath == BreathEventType.Inhale ? CreatureVoiceRules.BreathInCue(c.Archetype)
                        : breath == BreathEventType.Exhale ? CreatureVoiceRules.BreathOutCue(c.Archetype)
                        : breath == BreathEventType.Catch ? CreatureVoiceRules.BreathCatchCue(c.Archetype) : null;
                    if (!string.IsNullOrEmpty(cue)) PlayReal(cue, c.Follow);
                }

                if (!string.IsNullOrEmpty(c.Settings.BarkPool) && c.Barks.Tick(deltaTime, 1f))
                {
                    _events.Publish(new CreatureBarkRequested(c.Settings.BarkPool, c.Follow));
                    _horror.RegisterRealCue();
                }
            }
        }

        public void Dispose()
        {
            _tick?.Dispose();
            _sub?.Dispose();
        }

        private void OnEnemyState(EnemyStateChanged evt)
        {
            var archetype = CreatureVoiceRules.ArchetypeFromId(evt.ArchetypeId);
            if (archetype == CreatureArchetype.Unknown) return;
            var c = Find(evt.InstanceId) ?? Allocate(evt.InstanceId);
            if (c == null) return;

            bool wasHolding = c.Active && c.Settings.HoldBreath;
            c.Active = true;
            c.Archetype = archetype;
            c.Follow = evt.Follow;
            c.State = (CreatureState)(int)evt.Current;
            c.Settings = CreatureVoiceRules.For(archetype, c.State);
            c.Breathing.Exertion = c.Settings.Exertion;
            c.Breathing.Irregularity = c.Settings.Irregularity;
            c.Barks.MeanInterval = Mathf.Max(2f, c.Settings.BarkInterval);

            if (c.Settings.HoldBreath) c.Breathing.BeginHold();
            else if (wasHolding && c.Breathing.ReleaseHold() == BreathEventType.HoldRelease)
            {
                // The sharp release after listening is the Listener's most important tell.
                PlayReal(CreatureVoiceRules.HoldReleaseCue(archetype), c.Follow);
            }

            if (!string.IsNullOrEmpty(c.Settings.EnterCue)) PlayReal(c.Settings.EnterCue, c.Follow);

            if (!string.Equals(c.LoopCue, c.Settings.LoopCue, StringComparison.Ordinal))
            {
                if (c.Loop.IsValid) _cues.Stop(c.Loop, 0.8f);
                c.Loop = string.IsNullOrEmpty(c.Settings.LoopCue) || c.Follow == null ? default : _cues.Play(AudioCueRequest.Attached(c.Settings.LoopCue, c.Follow));
                c.LoopCue = c.Settings.LoopCue ?? string.Empty;
            }
            if (c.State == CreatureState.Disabled) Deactivate(c);
        }

        private void PlayReal(string cueId, Transform follow)
        {
            if (string.IsNullOrEmpty(cueId) || follow == null) return;
            if (_cues.Play(AudioCueRequest.Attached(cueId, follow)).IsValid) _horror.RegisterRealCue();
        }

        private Creature Find(int instanceId)
        {
            for (int i = 0; i < MaxCreatures; i++) if (_creatures[i].Active && _creatures[i].InstanceId == instanceId) return _creatures[i];
            return null;
        }

        private Creature Allocate(int instanceId)
        {
            for (int i = 0; i < MaxCreatures; i++)
            {
                if (_creatures[i].Active) continue;
                _creatures[i].InstanceId = instanceId;
                _creatures[i].LoopCue = string.Empty;
                return _creatures[i];
            }
            return null;
        }

        private void Deactivate(Creature c)
        {
            if (c.Loop.IsValid) _cues.Stop(c.Loop, 0.5f);
            c.Loop = default;
            c.LoopCue = string.Empty;
            c.Active = false;
            c.Follow = null;
        }
    }

    /// <summary>A creature wants to vocalise a line from a bark pool (dialogue sequences with @pool). Played by Story with subtitles.</summary>
    public readonly struct CreatureBarkRequested
    {
        public CreatureBarkRequested(string pool, Transform follow)
        {
            Pool = pool ?? string.Empty;
            Follow = follow;
        }

        public string Pool { get; }

        public Transform Follow { get; }
    }
}
