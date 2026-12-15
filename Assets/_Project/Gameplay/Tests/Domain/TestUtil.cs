using System;
using System.Collections.Generic;
using HollowBelow.Core.Events;
using HollowBelow.Core.Save;

namespace HollowBelow.Gameplay.Tests
{
    /// <summary>Records published events of one type.</summary>
    public sealed class EventRecorder<T> : IDisposable where T : struct
    {
        private readonly IDisposable _subscription;

        public EventRecorder(IEventBus bus)
        {
            _subscription = bus.Subscribe<T>(e => Events.Add(e));
        }

        public List<T> Events { get; } = new List<T>();

        public T Last => Events[Events.Count - 1];

        public void Dispose() => _subscription.Dispose();
    }

    public static class SaveRoundTrip
    {
        /// <summary>Captures a participant and restores the data into another (through the real JSON codec).</summary>
        public static void Copy(ISaveable source, ISaveable target)
        {
            var section = new SaveSection(source.SaveVersion);
            source.Capture(section);
            var game = new SaveGame();
            game.SetSection(source.SaveKey, section);
            string json = SaveJsonCodec.Serialize(game);
            SaveGame loaded = SaveJsonCodec.Deserialize(json);
            loaded.TryGetSection(source.SaveKey, out SaveSection restored);
            target.Restore(restored);
        }
    }
}
