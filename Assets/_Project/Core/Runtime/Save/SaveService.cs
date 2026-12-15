using System;
using System.Collections.Generic;
using System.Globalization;
using HollowBelow.Core.Events;
using HollowBelow.Core.Ids;
using HollowBelow.Core.Logging;

namespace HollowBelow.Core.Save
{
    /// <summary>Header data supplied by the session flow when saving.</summary>
    public readonly struct SaveMetadata
    {
        public SaveMetadata(string label, string zoneId, double playtimeSeconds)
        {
            Label = label ?? string.Empty;
            ZoneId = zoneId ?? string.Empty;
            PlaytimeSeconds = playtimeSeconds;
        }

        public string Label { get; }

        public string ZoneId { get; }

        public double PlaytimeSeconds { get; }
    }

    /// <summary>Header of a stored slot, for load menus.</summary>
    public readonly struct SaveSlotInfo
    {
        public SaveSlotInfo(string slotId, string label, string zoneId, string savedAtUtc, double playtimeSeconds, string gameVersion)
        {
            SlotId = slotId;
            Label = label;
            ZoneId = zoneId;
            SavedAtUtc = savedAtUtc;
            PlaytimeSeconds = playtimeSeconds;
            GameVersion = gameVersion;
        }

        public string SlotId { get; }

        public string Label { get; }

        public string ZoneId { get; }

        public string SavedAtUtc { get; }

        public double PlaytimeSeconds { get; }

        public string GameVersion { get; }
    }

    public sealed class SaveOperationResult
    {
        private static readonly string[] NoFailures = Array.Empty<string>();

        private SaveOperationResult(bool success, string error, IReadOnlyList<string> failedParticipants, SaveFileVariant source)
        {
            Success = success;
            ErrorMessage = error ?? string.Empty;
            FailedParticipants = failedParticipants ?? NoFailures;
            Source = source;
        }

        public bool Success { get; }

        public string ErrorMessage { get; }

        /// <summary>Save keys whose Capture/Restore threw. The operation can still succeed overall.</summary>
        public IReadOnlyList<string> FailedParticipants { get; }

        /// <summary>For loads: which file variant was used (Backup means the primary was missing or corrupt).</summary>
        public SaveFileVariant Source { get; }

        public static SaveOperationResult Ok(IReadOnlyList<string> failed, SaveFileVariant source = SaveFileVariant.Primary) =>
            new SaveOperationResult(true, null, failed, source);

        public static SaveOperationResult Fail(string error, IReadOnlyList<string> failed = null) =>
            new SaveOperationResult(false, error, failed, SaveFileVariant.Primary);
    }

    /// <summary>Published after every save attempt.</summary>
    public readonly struct SaveCompleted
    {
        public SaveCompleted(string slotId, bool success)
        {
            SlotId = slotId;
            Success = success;
        }

        public string SlotId { get; }

        public bool Success { get; }
    }

    /// <summary>Published after every load attempt (after participants were restored).</summary>
    public readonly struct LoadCompleted
    {
        public LoadCompleted(string slotId, bool success, string zoneId)
        {
            SlotId = slotId;
            Success = success;
            ZoneId = zoneId;
        }

        public string SlotId { get; }

        public bool Success { get; }

        public string ZoneId { get; }
    }

    /// <summary>
    /// Owns the persistent world state. Participants (<see cref="ISaveable"/>) register while alive.
    /// Semantics (ARCHITECTURE.md §7):
    /// - Register: if the current world state has a section for the key, the participant is restored immediately
    ///   (objects in streamed-in zones receive their state on load).
    /// - Unregister: the participant is captured into the world state first (state survives zone unloads).
    /// - Save: captures all registered participants and writes world state + header atomically.
    /// - Load: replaces world state and restores all registered participants; participants without data receive
    ///   <see cref="SaveSection.Empty"/> (Version 0) and must reset to defaults.
    /// </summary>
    public interface ISaveService
    {
        void Register(ISaveable participant);

        void Unregister(ISaveable participant);

        bool IsRegistered(string saveKey);

        SaveOperationResult Save(string slotId, in SaveMetadata metadata);

        SaveOperationResult Load(string slotId);

        /// <summary>Starts a fresh world state (new game). Registered participants receive the empty section.</summary>
        void ResetWorldState();

        /// <summary>Zone id from the last loaded save, empty for a new game.</summary>
        string LoadedZoneId { get; }

        bool TryGetSlotInfo(string slotId, out SaveSlotInfo info);

        IReadOnlyList<string> GetSlotIds();

        bool DeleteSlot(string slotId);
    }

    public sealed class SaveService : ISaveService
    {
        private readonly ISaveStorage _storage;
        private readonly IEventBus _eventBus;
        private readonly string _gameVersion;
        private readonly Func<DateTime> _utcNow;
        private readonly Dictionary<string, ISaveable> _participants = new Dictionary<string, ISaveable>(StringComparer.Ordinal);
        private readonly List<string> _failedBuffer = new List<string>();
        private SaveGame _world = new SaveGame();

        public SaveService(ISaveStorage storage, IEventBus eventBus, string gameVersion, Func<DateTime> utcNow = null)
        {
            _storage = storage ?? throw new ArgumentNullException(nameof(storage));
            _eventBus = eventBus;
            _gameVersion = gameVersion ?? string.Empty;
            _utcNow = utcNow ?? (() => DateTime.UtcNow);
        }

        public string LoadedZoneId => _world.ZoneId;

        public void Register(ISaveable participant)
        {
            if (participant == null)
            {
                throw new ArgumentNullException(nameof(participant));
            }

            string key = StableIds.Require(participant.SaveKey, "participant.SaveKey");
            if (_participants.TryGetValue(key, out ISaveable existing))
            {
                if (ReferenceEquals(existing, participant))
                {
                    return;
                }

                throw new InvalidOperationException("Save key '" + key + "' is already registered by another participant.");
            }

            _participants.Add(key, participant);
            if (_world.TryGetSection(key, out SaveSection section))
            {
                SafeRestore(participant, section, null);
            }
        }

        public void Unregister(ISaveable participant)
        {
            if (participant == null || participant.SaveKey == null)
            {
                return;
            }

            if (_participants.TryGetValue(participant.SaveKey, out ISaveable existing) && ReferenceEquals(existing, participant))
            {
                SafeCapture(participant, null);
                _participants.Remove(participant.SaveKey);
            }
        }

        public bool IsRegistered(string saveKey) => saveKey != null && _participants.ContainsKey(saveKey);

        public SaveOperationResult Save(string slotId, in SaveMetadata metadata)
        {
            if (!StableIds.IsValid(slotId))
            {
                return SaveOperationResult.Fail("Invalid slot id '" + slotId + "'.");
            }

            _failedBuffer.Clear();
            foreach (ISaveable participant in _participants.Values)
            {
                SafeCapture(participant, _failedBuffer);
            }

            _world.FormatVersion = SaveGame.CurrentFormatVersion;
            _world.GameVersion = _gameVersion;
            _world.SavedAtUtc = _utcNow().ToString("o", CultureInfo.InvariantCulture);
            _world.PlaytimeSeconds = metadata.PlaytimeSeconds;
            _world.Label = metadata.Label;
            _world.ZoneId = metadata.ZoneId;

            SaveOperationResult result;
            try
            {
                _storage.Write(slotId, SaveJsonCodec.Serialize(_world));
                result = SaveOperationResult.Ok(_failedBuffer.ToArray());
            }
            catch (Exception exception)
            {
                Log.Exception(LogChannels.Save, exception, "Writing slot '" + slotId + "' failed.");
                result = SaveOperationResult.Fail(exception.Message, _failedBuffer.ToArray());
            }

            _eventBus?.Publish(new SaveCompleted(slotId, result.Success));
            return result;
        }

        public SaveOperationResult Load(string slotId)
        {
            if (!StableIds.IsValid(slotId))
            {
                return SaveOperationResult.Fail("Invalid slot id '" + slotId + "'.");
            }

            if (!TryReadBestVariant(slotId, out SaveGame loaded, out SaveFileVariant source, out string error))
            {
                _eventBus?.Publish(new LoadCompleted(slotId, false, string.Empty));
                return SaveOperationResult.Fail(error);
            }

            if (source != SaveFileVariant.Primary)
            {
                Log.Warning(LogChannels.Save, "Slot '" + slotId + "' loaded from " + source + " variant.");
            }

            _world = loaded;
            _failedBuffer.Clear();
            RestoreAllRegistered(_failedBuffer);
            var result = SaveOperationResult.Ok(_failedBuffer.ToArray(), source);
            _eventBus?.Publish(new LoadCompleted(slotId, true, _world.ZoneId));
            return result;
        }

        public void ResetWorldState()
        {
            _world = new SaveGame();
            _failedBuffer.Clear();
            RestoreAllRegistered(_failedBuffer);
        }

        public bool TryGetSlotInfo(string slotId, out SaveSlotInfo info)
        {
            if (StableIds.IsValid(slotId) && TryReadBestVariant(slotId, out SaveGame game, out _, out _))
            {
                info = new SaveSlotInfo(slotId, game.Label, game.ZoneId, game.SavedAtUtc, game.PlaytimeSeconds, game.GameVersion);
                return true;
            }

            info = default;
            return false;
        }

        public IReadOnlyList<string> GetSlotIds() => _storage.ListSlots();

        public bool DeleteSlot(string slotId) => StableIds.IsValid(slotId) && _storage.Delete(slotId);

        private bool TryReadBestVariant(string slotId, out SaveGame game, out SaveFileVariant source, out string error)
        {
            error = "Slot '" + slotId + "' not found.";
            SaveFileVariant[] order = { SaveFileVariant.Primary, SaveFileVariant.Pending, SaveFileVariant.Backup };
            foreach (SaveFileVariant variant in order)
            {
                string content;
                try
                {
                    if (!_storage.TryRead(slotId, variant, out content))
                    {
                        continue;
                    }
                }
                catch (Exception exception)
                {
                    error = "Reading slot '" + slotId + "' (" + variant + ") failed: " + exception.Message;
                    Log.Exception(LogChannels.Save, exception, error);
                    continue;
                }

                try
                {
                    game = SaveJsonCodec.Deserialize(content);
                    source = variant;
                    return true;
                }
                catch (SaveFormatException exception)
                {
                    error = "Slot '" + slotId + "' (" + variant + ") is unreadable: " + exception.Message;
                    Log.Warning(LogChannels.Save, error);
                }
            }

            game = null;
            source = SaveFileVariant.Primary;
            return false;
        }

        private void RestoreAllRegistered(List<string> failed)
        {
            foreach (KeyValuePair<string, ISaveable> pair in _participants)
            {
                ISaveReader reader = _world.TryGetSection(pair.Key, out SaveSection section) ? section : SaveSection.Empty;
                SafeRestore(pair.Value, reader, failed);
            }
        }

        private void SafeCapture(ISaveable participant, List<string> failed)
        {
            var section = new SaveSection(Math.Max(1, participant.SaveVersion));
            try
            {
                participant.Capture(section);
                _world.SetSection(participant.SaveKey, section);
            }
            catch (Exception exception)
            {
                failed?.Add(participant.SaveKey);
                Log.Exception(LogChannels.Save, exception, "Capture failed for '" + participant.SaveKey + "'; previous data kept.");
            }
        }

        private static void SafeRestore(ISaveable participant, ISaveReader reader, List<string> failed)
        {
            try
            {
                participant.Restore(reader);
            }
            catch (Exception exception)
            {
                failed?.Add(participant.SaveKey);
                Log.Exception(LogChannels.Save, exception, "Restore failed for '" + participant.SaveKey + "'.");
            }
        }
    }
}
