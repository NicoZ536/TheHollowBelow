using System;

namespace HollowBelow.Core.Ids
{
    /// <summary>
    /// Stable string identifiers used across sessions (items, story flags, zones, audio cues, save keys, settings).
    /// Format: lowercase segments of [a-z0-9_] separated by '.', e.g. "item.keycard_medical", "zone.z2_medical".
    /// Max length 96. IDs are part of save data: never rename a shipped ID, add a migration instead.
    /// </summary>
    public static class StableIds
    {
        public const int MaxLength = 96;

        public static bool IsValid(string id)
        {
            if (string.IsNullOrEmpty(id) || id.Length > MaxLength)
            {
                return false;
            }

            bool segmentHasChars = false;
            for (int i = 0; i < id.Length; i++)
            {
                char c = id[i];
                if (c == '.')
                {
                    if (!segmentHasChars)
                    {
                        return false; // leading dot or empty segment
                    }

                    segmentHasChars = false;
                    continue;
                }

                bool allowed = (c >= 'a' && c <= 'z') || (c >= '0' && c <= '9') || c == '_';
                if (!allowed)
                {
                    return false;
                }

                segmentHasChars = true;
            }

            return segmentHasChars; // no trailing dot
        }

        /// <summary>Throws <see cref="ArgumentException"/> if <paramref name="id"/> is invalid.</summary>
        public static string Require(string id, string paramName)
        {
            if (!IsValid(id))
            {
                throw new ArgumentException("Invalid stable id '" + id + "'. Expected lowercase segments [a-z0-9_] separated by '.'.", paramName);
            }

            return id;
        }

        /// <summary>Returns the first segment ("item" for "item.keycard_medical") or an empty string.</summary>
        public static string GetCategory(string id)
        {
            if (string.IsNullOrEmpty(id))
            {
                return string.Empty;
            }

            int dot = id.IndexOf('.');
            return dot < 0 ? id : id.Substring(0, dot);
        }
    }
}
