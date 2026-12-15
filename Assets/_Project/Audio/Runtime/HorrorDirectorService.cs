using System;
using HollowBelow.Audio.Domain;
using HollowBelow.Contracts.Audio;
using HollowBelow.Contracts.Story;
using HollowBelow.Core.Events;
using HollowBelow.Core.Services;
using HollowBelow.Core.Ticking;
using UnityEngine;

namespace HollowBelow.Audio
{
    /// <summary>
    /// Psychological sound design at runtime (docs/systems/audio.md §9): runs the Domain HorrorDirector at 10 Hz and places its
    /// events in the world (behind the player, at the ear, inside walls, other floors, unpowered speakers, ambient drop-outs).
    /// Phantoms never publish NoiseEvent: enemies cannot hear them (ADR-025).
    /// </summary>
    public sealed class HorrorDirectorService : IInitializable, ITickable, IDisposable
    {
        private const int WorldStaticMask = 1 << AudioCueService.WorldStaticLayer;

        private readonly IServiceRegistry _services;
        private readonly IEventBus _events;
        private readonly AudioCueService _cues;
        private readonly AmbienceDirector _ambience;
        private readonly IRandomSource _random = new SystemRandomSource();
        private readonly HorrorDirector _director;
        private readonly Func<string, bool> _hasFlag;
        private IStoryState _story;
        private IDisposable _tick;
        private Vector3 _lastListener;
        private int _suppressCount;

        public HorrorDirectorService(IServiceRegistry services, IEventBus events, AudioCueService cues, AmbienceDirector ambience)
        {
            _services = services;
            _events = events;
            _cues = cues;
            _ambience = ambience;
            _director = new HorrorDirector(HorrorCatalog.CreateDefault(), _random);
            _hasFlag = HasFlag;
        }

        /// <summary>Scripted sequences suppress phantoms (reference counted).</summary>
        public void Suppress(bool suppress) => _suppressCount = Math.Max(0, _suppressCount + (suppress ? 1 : -1));

        /// <summary>Real creature cues keep the trust budget honest.</summary>
        public void RegisterRealCue() => _director.RegisterRealCue();

        public void Initialize()
        {
            _services.TryResolve(out _story);
            if (_services.TryResolve(out ITickScheduler scheduler)) _tick = scheduler.Register(this, TickPhase.LateUpdate, 130, 0.1f);
        }

        public void Tick(float deltaTime)
        {
            if (!_cues.TryGetListener(out Vector3 listener, out Vector3 forward)) return;
            float speed = deltaTime > 0f ? (listener - _lastListener).magnitude / deltaTime : 0f;
            bool moving = speed > 0.5f;
            _lastListener = listener;

            var decision = _director.Update(new HorrorContext
            {
                Phase = _ambience.Phase,
                PhaseIntensity = _ambience.PhaseIntensity,
                Tension = _ambience.Tension,
                // Coupling (ADR-021) is the diegetic cause of phantoms; below CouplingThresholds.PhantomsBegin they stay rare.
                Susceptibility = _ambience.Coupling,
                ChaseActive = _ambience.Threat == ThreatTier.Hunting,
                CreatureAudible = _ambience.HasNearestEnemy && _ambience.NearestEnemyDistance < 25f,
                InSafeRoom = _ambience.InSafeRoom,
                PlayerMoving = moving,
                // ADR-025: from ThreatLevel.Searching on, no new phantoms (real danger stays readable).
                Suppressed = _suppressCount > 0 || _ambience.Threat >= ThreatTier.Searching,
                HasFlag = _hasFlag
            }, deltaTime);
            if (!decision.HasValue) return;
            Place(decision.Value.Spec, listener, forward);
        }

        public void Dispose() => _tick?.Dispose();

        private bool HasFlag(string flagId) => _story != null && _story.GetFlag(flagId);

        private void Place(HorrorEventSpec spec, Vector3 listener, Vector3 forward)
        {
            Vector3 right = Vector3.Cross(Vector3.up, forward).normalized;
            Vector3 position;
            switch (spec.Placement)
            {
                case HorrorPlacement.AmbientDropout:
                    _events.Publish(new AmbientSilenceRequested(_random.Range(3f, 6f)));
                    return;
                case HorrorPlacement.NearEar:
                    position = listener + (_random.Chance(0.5f) ? right : -right) * _random.Range(0.2f, 0.4f) - forward * 0.1f;
                    break;
                case HorrorPlacement.BehindPlayer:
                case HorrorPlacement.PlayerEcho:
                    position = listener - forward * _random.Range(1.5f, 4f) + right * _random.Spread(1f) - Vector3.up * 1.4f;
                    break;
                case HorrorPlacement.InsideWall:
                    Vector3 dir = (_random.Chance(0.5f) ? right : -right);
                    position = Physics.Raycast(listener, dir, out RaycastHit hit, 6f, WorldStaticMask, QueryTriggerInteraction.Ignore)
                        ? hit.point + dir * 0.3f
                        : listener + dir * 4f;
                    break;
                case HorrorPlacement.OtherFloor:
                    position = listener + (_random.Chance(0.5f) ? Vector3.up : Vector3.down) * 6f + forward * _random.Spread(4f);
                    break;
                case HorrorPlacement.OffSpeaker:
                    var speaker = PaSpeakerMarker.FindNearest(listener, 20f, true);
                    if (speaker == null) return;
                    position = speaker.transform.position;
                    break;
                case HorrorPlacement.AdjacentRoom:
                    position = listener + Quaternion.AngleAxis(_random.Range(90f, 270f), Vector3.up) * forward * _random.Range(6f, 10f);
                    break;
                default:
                    position = listener + Quaternion.AngleAxis(_random.Range(0f, 360f), Vector3.up) * forward * _random.Range(12f, 25f);
                    break;
            }
            if (_cues.Play(AudioCueRequest.At(spec.AudioEventId, position), spec.Kind == HorrorEventKind.Phantom).IsValid)
            {
                SoundCaptions.Publish(_events, _cues, spec.CaptionKey, position, true);
            }
        }
    }
}
