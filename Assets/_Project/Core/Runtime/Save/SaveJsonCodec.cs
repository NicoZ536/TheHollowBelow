using System;
using System.Collections.Generic;
using System.Text;
using HollowBelow.Core.Ids;
using HollowBelow.Core.Serialization;

namespace HollowBelow.Core.Save
{
    /// <summary>Thrown when save content cannot be interpreted (corrupt, wrong schema or from a newer game version).</summary>
    public sealed class SaveFormatException : Exception
    {
        public SaveFormatException(string message, Exception inner = null)
            : base(message, inner)
        {
        }
    }

    /// <summary>
    /// Serializes <see cref="SaveGame"/> to a versioned, human-readable JSON document (schema: ARCHITECTURE.md §7.2).
    /// Values carry explicit type tags ("i","f","b","s","l") so reading is unambiguous.
    /// </summary>
    public static class SaveJsonCodec
    {
        public static string Serialize(SaveGame game)
        {
            if (game == null)
            {
                throw new ArgumentNullException(nameof(game));
            }

            var b = new StringBuilder(1024);
            b.Append('{');
            b.Append("\"format\":"); MiniJson.WriteNumber(b, game.FormatVersion);
            b.Append(",\"gameVersion\":"); MiniJson.WriteString(b, game.GameVersion ?? string.Empty);
            b.Append(",\"savedAtUtc\":"); MiniJson.WriteString(b, game.SavedAtUtc ?? string.Empty);
            b.Append(",\"playtimeSeconds\":"); MiniJson.WriteNumber(b, game.PlaytimeSeconds);
            b.Append(",\"label\":"); MiniJson.WriteString(b, game.Label ?? string.Empty);
            b.Append(",\"zoneId\":"); MiniJson.WriteString(b, game.ZoneId ?? string.Empty);
            b.Append(",\"sections\":{");

            // Sorted keys -> stable diffs and deterministic output for tests.
            var sectionKeys = new List<string>(game.SectionKeys);
            sectionKeys.Sort(StringComparer.Ordinal);
            for (int s = 0; s < sectionKeys.Count; s++)
            {
                game.TryGetSection(sectionKeys[s], out SaveSection section);
                if (s > 0)
                {
                    b.Append(',');
                }

                MiniJson.WriteString(b, sectionKeys[s]);
                b.Append(":{\"version\":");
                MiniJson.WriteNumber(b, section.Version);
                b.Append(",\"values\":{");

                var valueKeys = new List<string>(section.Keys);
                valueKeys.Sort(StringComparer.Ordinal);
                for (int v = 0; v < valueKeys.Count; v++)
                {
                    if (v > 0)
                    {
                        b.Append(',');
                    }

                    section.TryGetValue(valueKeys[v], out SaveValue value);
                    MiniJson.WriteString(b, valueKeys[v]);
                    b.Append(':');
                    WriteValue(b, value);
                }

                b.Append("}}");
            }

            b.Append("}}");
            return b.ToString();
        }

        public static SaveGame Deserialize(string json)
        {
            object root;
            try
            {
                root = MiniJson.Parse(json);
            }
            catch (JsonParseException exception)
            {
                throw new SaveFormatException("Save data is not valid JSON.", exception);
            }

            if (!(root is Dictionary<string, object> obj))
            {
                throw new SaveFormatException("Save root must be an object.");
            }

            int format = RequireInt(obj, "format");
            if (format < 1)
            {
                throw new SaveFormatException("Invalid save format version " + format + ".");
            }

            if (format > SaveGame.CurrentFormatVersion)
            {
                throw new SaveFormatException("Save was created by a newer game version (format " + format + ").");
            }

            var game = new SaveGame
            {
                FormatVersion = format,
                GameVersion = OptionalString(obj, "gameVersion"),
                SavedAtUtc = OptionalString(obj, "savedAtUtc"),
                PlaytimeSeconds = obj.TryGetValue("playtimeSeconds", out object playtime) && playtime is double d ? d : 0d,
                Label = OptionalString(obj, "label"),
                ZoneId = OptionalString(obj, "zoneId")
            };

            if (!obj.TryGetValue("sections", out object rawSections) || !(rawSections is Dictionary<string, object> sections))
            {
                throw new SaveFormatException("Save is missing the 'sections' object.");
            }

            foreach (KeyValuePair<string, object> pair in sections)
            {
                if (!StableIds.IsValid(pair.Key))
                {
                    throw new SaveFormatException("Invalid section key '" + pair.Key + "'.");
                }

                if (!(pair.Value is Dictionary<string, object> sectionObj))
                {
                    throw new SaveFormatException("Section '" + pair.Key + "' must be an object.");
                }

                var section = new SaveSection(RequireInt(sectionObj, "version"));
                if (!sectionObj.TryGetValue("values", out object rawValues) || !(rawValues is Dictionary<string, object> values))
                {
                    throw new SaveFormatException("Section '" + pair.Key + "' is missing 'values'.");
                }

                foreach (KeyValuePair<string, object> valuePair in values)
                {
                    if (!StableIds.IsValid(valuePair.Key))
                    {
                        throw new SaveFormatException("Invalid value key '" + valuePair.Key + "' in section '" + pair.Key + "'.");
                    }

                    section.Set(valuePair.Key, ReadValue(pair.Key, valuePair.Key, valuePair.Value));
                }

                game.SetSection(pair.Key, section);
            }

            return game;
        }

        private static void WriteValue(StringBuilder b, in SaveValue value)
        {
            switch (value.Kind)
            {
                case SaveValueKind.Int:
                    b.Append("{\"t\":\"i\",\"v\":"); MiniJson.WriteNumber(b, value.IntValue); b.Append('}');
                    break;
                case SaveValueKind.Float:
                    b.Append("{\"t\":\"f\",\"v\":"); MiniJson.WriteNumber(b, value.FloatValue); b.Append('}');
                    break;
                case SaveValueKind.Bool:
                    b.Append("{\"t\":\"b\",\"v\":").Append(value.BoolValue ? "true" : "false").Append('}');
                    break;
                case SaveValueKind.String:
                    b.Append("{\"t\":\"s\",\"v\":"); MiniJson.WriteString(b, value.StringValue); b.Append('}');
                    break;
                case SaveValueKind.StringList:
                    b.Append("{\"t\":\"l\",\"v\":[");
                    for (int i = 0; i < value.ListValue.Count; i++)
                    {
                        if (i > 0)
                        {
                            b.Append(',');
                        }

                        MiniJson.WriteString(b, value.ListValue[i]);
                    }

                    b.Append("]}");
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(value), value.Kind, "Unknown save value kind.");
            }
        }

        private static SaveValue ReadValue(string section, string key, object raw)
        {
            if (!(raw is Dictionary<string, object> obj) ||
                !obj.TryGetValue("t", out object rawType) || !(rawType is string type) ||
                !obj.TryGetValue("v", out object v))
            {
                throw new SaveFormatException("Value '" + section + "/" + key + "' must be {\"t\":..,\"v\":..}.");
            }

            switch (type)
            {
                case "i":
                    if (v is double di && di == Math.Floor(di) && di >= int.MinValue && di <= int.MaxValue)
                    {
                        return SaveValue.FromInt((int)di);
                    }

                    break;
                case "f":
                    if (v is double df && !double.IsNaN(df) && !double.IsInfinity(df))
                    {
                        return SaveValue.FromFloat((float)df);
                    }

                    break;
                case "b":
                    if (v is bool bv)
                    {
                        return SaveValue.FromBool(bv);
                    }

                    break;
                case "s":
                    if (v is string sv)
                    {
                        return SaveValue.FromString(sv);
                    }

                    break;
                case "l":
                    if (v is List<object> list)
                    {
                        var strings = new string[list.Count];
                        for (int i = 0; i < list.Count; i++)
                        {
                            if (!(list[i] is string item))
                            {
                                throw new SaveFormatException("List '" + section + "/" + key + "' may only contain strings.");
                            }

                            strings[i] = item;
                        }

                        return SaveValue.FromStringList(strings);
                    }

                    break;
            }

            throw new SaveFormatException("Value '" + section + "/" + key + "' has invalid type tag or payload ('" + type + "').");
        }

        private static int RequireInt(Dictionary<string, object> obj, string key)
        {
            if (obj.TryGetValue(key, out object raw) && raw is double d && d == Math.Floor(d) && d >= int.MinValue && d <= int.MaxValue)
            {
                return (int)d;
            }

            throw new SaveFormatException("Missing or invalid integer '" + key + "'.");
        }

        private static string OptionalString(Dictionary<string, object> obj, string key)
        {
            return obj.TryGetValue(key, out object raw) && raw is string s ? s : string.Empty;
        }
    }
}
