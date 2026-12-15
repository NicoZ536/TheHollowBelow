using System;
using System.Collections.Generic;
using HollowBelow.Contracts.Player;
using HollowBelow.Contracts.Settings;
using HollowBelow.Core.Events;
using HollowBelow.Core.Services;
using HollowBelow.Core.Settings;
using HollowBelow.Core.Ticking;
using HollowBelow.World.Domain;
using UnityEngine;

namespace HollowBelow.World.Lighting
{
    /// <summary>
    /// Updates all <see cref="FaultyLight"/>s in one tick. Lights farther than <see cref="CullDistance"/> from the player are
    /// not updated (they keep their last intensity). Honours the accessibility setting a11y.reduce_flashing.
    /// </summary>
    public sealed class FlickerDriver : ITickable, IInitializable, IDisposable
    {
        public const float CullDistance = 30f;

        private readonly List<FaultyLight> _lights = new List<FaultyLight>(64);
        private readonly IServiceRegistry _registry;
        private readonly IEventBus _eventBus;
        private IPlayerLocator _player;
        private ISettingsService _settings;
        private IDisposable _tick;
        private IDisposable _settingSubscription;
        private bool _reduceFlashing;

        public FlickerDriver(IServiceRegistry registry, IEventBus eventBus)
        {
            _registry = registry;
            _eventBus = eventBus;
        }

        public int Count => _lights.Count;

        public bool ReduceFlashing => _reduceFlashing;

        public void Initialize()
        {
            if (_registry == null)
            {
                return;
            }

            _registry.TryResolve(out _player);
            if (_registry.TryResolve(out _settings))
            {
                _reduceFlashing = _settings.GetBool(SettingKeys.ReduceFlashing, false);
                _settingSubscription = _eventBus?.Subscribe<SettingChanged>(OnSettingChanged);
            }

            if (_registry.TryResolve(out ITickScheduler scheduler))
            {
                _tick = scheduler.Register(this, TickPhase.LateUpdate);
            }
        }

        public void Dispose()
        {
            _tick?.Dispose();
            _settingSubscription?.Dispose();
            _tick = null;
            _settingSubscription = null;
        }

        public void Register(FaultyLight light)
        {
            if (light != null && !_lights.Contains(light))
            {
                _lights.Add(light);
            }
        }

        public void Unregister(FaultyLight light) => _lights.Remove(light);

        public void Tick(float deltaTime)
        {
            PlayerPose pose = default;
            bool hasPlayer = _player != null && _player.TryGetPose(out pose);
            Vector3 eye = hasPlayer ? pose.EyePosition : Vector3.zero;
            float maxSqr = CullDistance * CullDistance;
            for (int i = _lights.Count - 1; i >= 0; i--)
            {
                FaultyLight light = _lights[i];
                if (light == null)
                {
                    _lights.RemoveAt(i);
                    continue;
                }

                if (hasPlayer && (light.transform.position - eye).sqrMagnitude > maxSqr)
                {
                    continue;
                }

                light.Step(deltaTime, _reduceFlashing);
            }
        }

        private void OnSettingChanged(SettingChanged evt)
        {
            if (evt.Key == SettingKeys.ReduceFlashing && _settings != null)
            {
                _reduceFlashing = _settings.GetBool(SettingKeys.ReduceFlashing, false);
            }
        }
    }
}
