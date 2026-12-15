using System;
using HollowBelow.Contracts.World;
using HollowBelow.Core.Events;
using HollowBelow.Core.Logging;
using HollowBelow.Core.Save;
using HollowBelow.Core.Services;
using HollowBelow.World.Domain;
using UnityEngine;

namespace HollowBelow.World.Hum
{
    /// <summary>
    /// <see cref="IHumField"/> (ADR-021, W-08): presence volumes from the facility layout (zone default / room override,
    /// Quiet Rooms shielded) plus scene-placed <see cref="HumVolumeComponent"/>s. Queries are allocation-free.
    /// Global intensity is saved in section "world.hum" and announced with <see cref="HumIntensityChanged"/>.
    /// </summary>
    public sealed class HumFieldService : IHumField, ISaveable, IInitializable, IDisposable
    {
        public const string SaveSectionKey = "world.hum";
        private const string IntensityKey = "global_intensity";

        private readonly HumField _field;
        private readonly IEventBus _eventBus;
        private readonly IServiceRegistry _registry;
        private ISaveService _saveService;

        public HumFieldService(FacilityLayout layout, IEventBus eventBus, IServiceRegistry registry)
        {
            _field = HumField.FromLayout(layout ?? throw new ArgumentNullException(nameof(layout)));
            _eventBus = eventBus ?? throw new ArgumentNullException(nameof(eventBus));
            _registry = registry;
        }

        public string SaveKey => SaveSectionKey;

        public int SaveVersion => 1;

        public float GlobalIntensity01 => _field.GlobalIntensity01;

        /// <summary>Domain field (tools, debug overlay).</summary>
        public HumField Field => _field;

        public void Initialize()
        {
            if (_registry != null && _registry.TryResolve(out _saveService))
            {
                _saveService.Register(this);
            }
        }

        public void Dispose()
        {
            _saveService?.Unregister(this);
            _saveService = null;
        }

        public float GetPresence(Vector3 position) => _field.GetPresence(position.x, position.y, position.z);

        public bool IsQuietRoom(Vector3 position) => _field.IsQuietRoom(position.x, position.y, position.z);

        public void SetGlobalIntensity(float intensity01)
        {
            if (_field.SetGlobalIntensity(intensity01))
            {
                Log.Info(WorldLog.Channel, "Hum global intensity " + _field.GlobalIntensity01.ToString("0.00"));
                _eventBus.Publish(new HumIntensityChanged(_field.GlobalIntensity01));
            }
        }

        public void AddVolume(in HumVolume volume) => _field.Add(volume);

        public bool RemoveVolume(string volumeId) => _field.Remove(volumeId);

        public void Capture(ISaveWriter writer) => writer.WriteFloat(IntensityKey, _field.GlobalIntensity01);

        public void Restore(ISaveReader reader)
        {
            float intensity = 1f;
            if (reader != null && reader.TryGetFloat(IntensityKey, out float stored))
            {
                intensity = stored;
            }

            // Always announce after a load/new game so listeners (coupling, audio layer) resynchronise.
            _field.SetGlobalIntensity(intensity);
            _eventBus.Publish(new HumIntensityChanged(_field.GlobalIntensity01));
        }
    }
}
