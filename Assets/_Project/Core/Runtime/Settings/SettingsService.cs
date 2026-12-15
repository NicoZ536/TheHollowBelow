using System;
using System.Collections.Generic;
using HollowBelow.Core.Events;
using HollowBelow.Core.Ids;
using HollowBelow.Core.Logging;
using HollowBelow.Core.Save;

namespace HollowBelow.Core.Settings
{
    /// <summary>Published when a setting value actually changes.</summary>
    public readonly struct SettingChanged
    {
        public SettingChanged(string key)
        {
            Key = key;
        }

        public string Key { get; }
    }

    /// <summary>
    /// Persistent user settings (graphics, audio, controls, accessibility, language), independent of save games.
    /// Keys and defaults are declared in <c>HollowBelow.Contracts.Settings.SettingKeys</c>.
    /// Readers pass the default; writers publish <see cref="SettingChanged"/>. Call <see cref="SaveToDisk"/> when a menu closes.
    /// </summary>
    public interface ISettingsService
    {
        bool GetBool(string key, bool fallback);

        int GetInt(string key, int fallback);

        float GetFloat(string key, float fallback);

        string GetString(string key, string fallback);

        void SetBool(string key, bool value);

        void SetInt(string key, int value);

        void SetFloat(string key, float value);

        void SetString(string key, string value);

        bool HasValue(string key);

        /// <summary>Removes a stored value so readers fall back to their defaults again.</summary>
        void ResetToDefault(string key);

        bool SaveToDisk();

        bool LoadFromDisk();
    }

    public sealed class SettingsService : ISettingsService
    {
        public const string SlotId = "settings";
        private const string SectionKey = "settings";
        private const int SectionVersion = 1;

        private readonly ISaveStorage _storage;
        private readonly IEventBus _eventBus;
        private SaveSection _values = new SaveSection(SectionVersion);

        public SettingsService(ISaveStorage storage, IEventBus eventBus)
        {
            _storage = storage ?? throw new ArgumentNullException(nameof(storage));
            _eventBus = eventBus;
        }

        public bool GetBool(string key, bool fallback) => _values.TryGetBool(key, out bool v) ? v : fallback;

        public int GetInt(string key, int fallback) => _values.TryGetInt(key, out int v) ? v : fallback;

        public float GetFloat(string key, float fallback) => _values.TryGetFloat(key, out float v) ? v : fallback;

        public string GetString(string key, string fallback) => _values.TryGetString(key, out string v) ? v : fallback;

        public void SetBool(string key, bool value) => SetValue(key, SaveValue.FromBool(value));

        public void SetInt(string key, int value) => SetValue(key, SaveValue.FromInt(value));

        public void SetFloat(string key, float value)
        {
            if (float.IsNaN(value) || float.IsInfinity(value))
            {
                throw new ArgumentException("Setting '" + key + "' must be finite.", nameof(value));
            }

            SetValue(key, SaveValue.FromFloat(value));
        }

        public void SetString(string key, string value) => SetValue(key, SaveValue.FromString(value));

        public bool HasValue(string key) => _values.HasKey(key);

        public void ResetToDefault(string key)
        {
            if (_values.Remove(key))
            {
                _eventBus?.Publish(new SettingChanged(key));
            }
        }

        public bool SaveToDisk()
        {
            try
            {
                var file = new SaveGame();
                file.SetSection(SectionKey, _values);
                _storage.Write(SlotId, SaveJsonCodec.Serialize(file));
                return true;
            }
            catch (Exception exception)
            {
                Log.Exception(LogChannels.Settings, exception, "Saving settings failed.");
                return false;
            }
        }

        public bool LoadFromDisk()
        {
            foreach (SaveFileVariant variant in new[] { SaveFileVariant.Primary, SaveFileVariant.Pending, SaveFileVariant.Backup })
            {
                try
                {
                    if (!_storage.TryRead(SlotId, variant, out string content))
                    {
                        continue;
                    }

                    SaveGame file = SaveJsonCodec.Deserialize(content);
                    var previous = _values;
                    _values = file.TryGetSection(SectionKey, out SaveSection section) ? section : new SaveSection(SectionVersion);
                    PublishDifferences(previous, _values);
                    return true;
                }
                catch (Exception exception)
                {
                    Log.Warning(LogChannels.Settings, "Settings " + variant + " unreadable: " + exception.Message);
                }
            }

            return false;
        }

        private void SetValue(string key, in SaveValue value)
        {
            StableIds.Require(key, nameof(key));
            if (_values.TryGetValue(key, out SaveValue current) && current.ValueEquals(value))
            {
                return;
            }

            _values.Set(key, value);
            _eventBus?.Publish(new SettingChanged(key));
        }

        private void PublishDifferences(SaveSection before, SaveSection after)
        {
            if (_eventBus == null)
            {
                return;
            }

            var changed = new SortedSet<string>(StringComparer.Ordinal);
            foreach (string key in after.Keys)
            {
                after.TryGetValue(key, out SaveValue a);
                if (!before.TryGetValue(key, out SaveValue b) || !a.ValueEquals(b))
                {
                    changed.Add(key);
                }
            }

            foreach (string key in before.Keys)
            {
                if (!after.HasKey(key))
                {
                    changed.Add(key);
                }
            }

            foreach (string key in changed)
            {
                _eventBus.Publish(new SettingChanged(key));
            }
        }
    }
}
