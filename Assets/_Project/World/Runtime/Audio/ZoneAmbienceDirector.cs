using System;
using HollowBelow.Contracts.Audio;
using HollowBelow.Contracts.World;
using HollowBelow.Core.Events;
using HollowBelow.Core.Services;
using HollowBelow.World.Domain;

namespace HollowBelow.World.Audio
{
    /// <summary>
    /// Plays the zone ambience bed ("amb.*" from FacilityLayout.json) when a zone becomes active and cross-fades on zone change.
    /// Only uses the audio contract (<see cref="IAudioCueService"/>): mixing, looping and voice limits stay with story-audio.
    /// Inactive (logs nothing, plays nothing) when no audio service is registered.
    /// Agreement (docs/systems/world.md §6.4): story-audio may replace this director with its own system; then remove
    /// the registration from <see cref="Bootstrap.WorldInstaller"/>.
    /// </summary>
    public sealed class ZoneAmbienceDirector : IInitializable, IDisposable
    {
        public const float CrossFadeSeconds = 2.5f;

        private readonly FacilityLayout _layout;
        private readonly IEventBus _eventBus;
        private readonly IServiceRegistry _registry;
        private IAudioCueService _audio;
        private IDisposable _subscription;
        private AudioHandle _current;
        private string _currentCue = string.Empty;

        public ZoneAmbienceDirector(FacilityLayout layout, IEventBus eventBus, IServiceRegistry registry)
        {
            _layout = layout ?? throw new ArgumentNullException(nameof(layout));
            _eventBus = eventBus ?? throw new ArgumentNullException(nameof(eventBus));
            _registry = registry;
        }

        public string CurrentCueId => _currentCue;

        public void Initialize()
        {
            if (_registry != null && _registry.TryResolve(out _audio))
            {
                _subscription = _eventBus.Subscribe<ZoneStateChanged>(OnZoneStateChanged);
            }
        }

        public void Dispose()
        {
            _subscription?.Dispose();
            _subscription = null;
            if (_audio != null && _current.IsValid)
            {
                _audio.Stop(_current, 0f);
            }
        }

        private void OnZoneStateChanged(ZoneStateChanged evt)
        {
            if (evt.State != ZoneState.Active || !_layout.TryGetZone(evt.ZoneId, out ZoneDefinition zone))
            {
                return;
            }

            string cue = zone.AmbienceCueId;
            if (string.Equals(cue, _currentCue, StringComparison.Ordinal))
            {
                return; // Tunnel sections share beds: no restart.
            }

            if (_current.IsValid)
            {
                _audio.Stop(_current, CrossFadeSeconds);
                _current = default;
            }

            _currentCue = cue;
            if (cue.Length > 0 && _audio.HasCue(cue))
            {
                _current = _audio.Play(AudioCueRequest.UI(cue));
            }
        }
    }
}
