using System;
using System.Collections.Generic;
using HollowBelow.Core.Ids;

namespace HollowBelow.Core.Save
{
    /// <summary>Write access to one save section. Keys follow <see cref="StableIds"/> rules (e.g. "pos.x", "door_state").</summary>
    public interface ISaveWriter
    {
        void WriteInt(string key, int value);

        /// <summary>Throws for NaN/Infinity: invalid state must not be persisted.</summary>
        void WriteFloat(string key, float value);

        void WriteBool(string key, bool value);

        void WriteString(string key, string value);

        void WriteStringList(string key, IReadOnlyList<string> values);
    }

    /// <summary>Read access to one save section. <see cref="Version"/> is the participant version stored with the data (0 = no data).</summary>
    public interface ISaveReader
    {
        int Version { get; }

        IEnumerable<string> Keys { get; }

        bool HasKey(string key);

        bool TryGetInt(string key, out int value);

        /// <summary>Also succeeds for stored ints (widening).</summary>
        bool TryGetFloat(string key, out float value);

        bool TryGetBool(string key, out bool value);

        bool TryGetString(string key, out string value);

        bool TryGetStringList(string key, out IReadOnlyList<string> values);
    }

    /// <summary>
    /// Implemented by every object with persistent state. Register with <c>ISaveService</c> while alive
    /// (typically OnEnable/OnDisable). Capture must be side-effect free; Restore must tolerate missing keys
    /// and older <see cref="ISaveReader.Version"/> values (migrate in code).
    /// </summary>
    public interface ISaveable
    {
        /// <summary>Unique, stable section key, e.g. "player", "inventory", "door.z2_ward_a".</summary>
        string SaveKey { get; }

        /// <summary>Increment when the section layout changes; Restore receives the stored version.</summary>
        int SaveVersion { get; }

        void Capture(ISaveWriter writer);

        void Restore(ISaveReader reader);
    }

    public enum SaveValueKind : byte
    {
        Int,
        Float,
        Bool,
        String,
        StringList
    }

    /// <summary>Tagged value stored in a <see cref="SaveSection"/>.</summary>
    public readonly struct SaveValue
    {
        private SaveValue(SaveValueKind kind, int intValue, float floatValue, bool boolValue, string stringValue, string[] listValue)
        {
            Kind = kind;
            IntValue = intValue;
            FloatValue = floatValue;
            BoolValue = boolValue;
            StringValue = stringValue;
            ListValue = listValue;
        }

        public SaveValueKind Kind { get; }

        public int IntValue { get; }

        public float FloatValue { get; }

        public bool BoolValue { get; }

        public string StringValue { get; }

        public IReadOnlyList<string> ListValue { get; }

        public static SaveValue FromInt(int value) => new SaveValue(SaveValueKind.Int, value, 0f, false, null, null);

        public static SaveValue FromFloat(float value) => new SaveValue(SaveValueKind.Float, 0, value, false, null, null);

        public static SaveValue FromBool(bool value) => new SaveValue(SaveValueKind.Bool, 0, 0f, value, null, null);

        public static SaveValue FromString(string value) => new SaveValue(SaveValueKind.String, 0, 0f, false, value ?? string.Empty, null);

        public static SaveValue FromStringList(IReadOnlyList<string> values)
        {
            var copy = new string[values?.Count ?? 0];
            for (int i = 0; i < copy.Length; i++)
            {
                copy[i] = values[i] ?? string.Empty;
            }

            return new SaveValue(SaveValueKind.StringList, 0, 0f, false, null, copy);
        }

        public bool ValueEquals(in SaveValue other)
        {
            if (Kind != other.Kind)
            {
                return false;
            }

            switch (Kind)
            {
                case SaveValueKind.Int: return IntValue == other.IntValue;
                case SaveValueKind.Float: return FloatValue.Equals(other.FloatValue);
                case SaveValueKind.Bool: return BoolValue == other.BoolValue;
                case SaveValueKind.String: return string.Equals(StringValue, other.StringValue, StringComparison.Ordinal);
                default:
                    if (ListValue.Count != other.ListValue.Count)
                    {
                        return false;
                    }

                    for (int i = 0; i < ListValue.Count; i++)
                    {
                        if (!string.Equals(ListValue[i], other.ListValue[i], StringComparison.Ordinal))
                        {
                            return false;
                        }
                    }

                    return true;
            }
        }
    }

    /// <summary>Key/value data of one <see cref="ISaveable"/> plus its layout version.</summary>
    public sealed class SaveSection : ISaveWriter, ISaveReader
    {
        private readonly Dictionary<string, SaveValue> _values = new Dictionary<string, SaveValue>(StringComparer.Ordinal);

        public SaveSection(int version)
        {
            if (version < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(version));
            }

            Version = version;
        }

        /// <summary>A read-only empty section (version 0) handed to participants that have no stored data.</summary>
        public static ISaveReader Empty { get; } = new SaveSection(0);

        public int Version { get; }

        public int Count => _values.Count;

        public IEnumerable<string> Keys => _values.Keys;

        public IReadOnlyDictionary<string, SaveValue> Values => _values;

        public void WriteInt(string key, int value) => Set(key, SaveValue.FromInt(value));

        public void WriteFloat(string key, float value)
        {
            if (float.IsNaN(value) || float.IsInfinity(value))
            {
                throw new ArgumentException("Refusing to save non-finite float for key '" + key + "'.", nameof(value));
            }

            Set(key, SaveValue.FromFloat(value));
        }

        public void WriteBool(string key, bool value) => Set(key, SaveValue.FromBool(value));

        public void WriteString(string key, string value) => Set(key, SaveValue.FromString(value));

        public void WriteStringList(string key, IReadOnlyList<string> values) => Set(key, SaveValue.FromStringList(values));

        public void Set(string key, in SaveValue value)
        {
            if (ReferenceEquals(this, Empty))
            {
                throw new InvalidOperationException("The shared empty section is read-only.");
            }

            StableIds.Require(key, nameof(key));
            _values[key] = value;
        }

        public bool Remove(string key) => _values.Remove(key);

        public bool HasKey(string key) => key != null && _values.ContainsKey(key);

        public bool TryGetValue(string key, out SaveValue value)
        {
            if (key == null)
            {
                value = default;
                return false;
            }

            return _values.TryGetValue(key, out value);
        }

        public bool TryGetInt(string key, out int value)
        {
            if (TryGetValue(key, out SaveValue raw) && raw.Kind == SaveValueKind.Int)
            {
                value = raw.IntValue;
                return true;
            }

            value = 0;
            return false;
        }

        public bool TryGetFloat(string key, out float value)
        {
            if (TryGetValue(key, out SaveValue raw))
            {
                if (raw.Kind == SaveValueKind.Float)
                {
                    value = raw.FloatValue;
                    return true;
                }

                if (raw.Kind == SaveValueKind.Int)
                {
                    value = raw.IntValue;
                    return true;
                }
            }

            value = 0f;
            return false;
        }

        public bool TryGetBool(string key, out bool value)
        {
            if (TryGetValue(key, out SaveValue raw) && raw.Kind == SaveValueKind.Bool)
            {
                value = raw.BoolValue;
                return true;
            }

            value = false;
            return false;
        }

        public bool TryGetString(string key, out string value)
        {
            if (TryGetValue(key, out SaveValue raw) && raw.Kind == SaveValueKind.String)
            {
                value = raw.StringValue;
                return true;
            }

            value = null;
            return false;
        }

        public bool TryGetStringList(string key, out IReadOnlyList<string> values)
        {
            if (TryGetValue(key, out SaveValue raw) && raw.Kind == SaveValueKind.StringList)
            {
                values = raw.ListValue;
                return true;
            }

            values = null;
            return false;
        }
    }

    /// <summary>Convenience accessors with fallbacks.</summary>
    public static class SaveReaderExtensions
    {
        public static int GetInt(this ISaveReader reader, string key, int fallback) => reader.TryGetInt(key, out int v) ? v : fallback;

        public static float GetFloat(this ISaveReader reader, string key, float fallback) => reader.TryGetFloat(key, out float v) ? v : fallback;

        public static bool GetBool(this ISaveReader reader, string key, bool fallback) => reader.TryGetBool(key, out bool v) ? v : fallback;

        public static string GetString(this ISaveReader reader, string key, string fallback) => reader.TryGetString(key, out string v) ? v : fallback;
    }

    /// <summary>Complete persistent world state plus header metadata.</summary>
    public sealed class SaveGame
    {
        /// <summary>Version of the file layout produced by <see cref="SaveJsonCodec"/>.</summary>
        public const int CurrentFormatVersion = 1;

        private readonly Dictionary<string, SaveSection> _sections = new Dictionary<string, SaveSection>(StringComparer.Ordinal);

        public int FormatVersion { get; set; } = CurrentFormatVersion;

        public string GameVersion { get; set; } = string.Empty;

        /// <summary>ISO-8601 UTC timestamp ("o" format).</summary>
        public string SavedAtUtc { get; set; } = string.Empty;

        public double PlaytimeSeconds { get; set; }

        /// <summary>Human readable label shown in the load menu (localization key or free text).</summary>
        public string Label { get; set; } = string.Empty;

        /// <summary>Zone the player was in when saving; used by the session flow to stream the right level first.</summary>
        public string ZoneId { get; set; } = string.Empty;

        public IEnumerable<string> SectionKeys => _sections.Keys;

        public int SectionCount => _sections.Count;

        public bool TryGetSection(string key, out SaveSection section)
        {
            if (key == null)
            {
                section = null;
                return false;
            }

            return _sections.TryGetValue(key, out section);
        }

        /// <summary>Adds or replaces a section.</summary>
        public void SetSection(string key, SaveSection section)
        {
            StableIds.Require(key, nameof(key));
            _sections[key] = section ?? throw new ArgumentNullException(nameof(section));
        }

        public bool RemoveSection(string key) => key != null && _sections.Remove(key);
    }
}
