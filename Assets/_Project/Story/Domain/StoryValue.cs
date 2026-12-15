using System;
using System.Globalization;

namespace HollowBelow.Story.Domain
{
    /// <summary>
    /// Value of a story variable. Story state knows two kinds (IStoryState): flags (bool, "flag.*") and counters (int, "counter.*").
    /// </summary>
    public readonly struct StoryValue : IEquatable<StoryValue>
    {
        private StoryValue(bool isBool, int number)
        {
            IsBool = isBool;
            Number = number;
        }

        public bool IsBool { get; }

        /// <summary>Integer value; booleans are 0/1.</summary>
        public int Number { get; }

        public bool AsBool => Number != 0;

        public static StoryValue FromInt(int value) => new StoryValue(false, value);

        public static StoryValue FromBool(bool value) => new StoryValue(true, value ? 1 : 0);

        /// <summary>Parses "12", "-3", "true" or "false".</summary>
        public static bool TryParse(string text, out StoryValue value)
        {
            value = default;
            if (string.IsNullOrWhiteSpace(text)) return false;
            text = text.Trim();
            if (int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out int i)) { value = FromInt(i); return true; }
            if (string.Equals(text, "true", StringComparison.Ordinal)) { value = FromBool(true); return true; }
            if (string.Equals(text, "false", StringComparison.Ordinal)) { value = FromBool(false); return true; }
            return false;
        }

        public bool Equals(StoryValue other) => Number == other.Number;

        public override bool Equals(object obj) => obj is StoryValue other && Equals(other);

        public override int GetHashCode() => Number;

        public override string ToString() => IsBool ? (AsBool ? "true" : "false") : Number.ToString(CultureInfo.InvariantCulture);
    }
}
