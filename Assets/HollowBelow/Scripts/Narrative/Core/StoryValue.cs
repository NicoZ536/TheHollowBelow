using System;
using System.Globalization;

namespace HollowBelow.Narrative.Core
{
    public enum StoryValueKind
    {
        Integer,
        Boolean,
        Symbol
    }

    /// <summary>A story variable value: integer, boolean or symbol (identifier such as <c>cut_hum</c>).</summary>
    public struct StoryValue : IEquatable<StoryValue>
    {
        public StoryValueKind Kind;
        public int Integer;
        public bool Boolean;
        public string Symbol;

        public static StoryValue FromInt(int value) => new StoryValue { Kind = StoryValueKind.Integer, Integer = value };
        public static StoryValue FromBool(bool value) => new StoryValue { Kind = StoryValueKind.Boolean, Boolean = value };
        public static StoryValue FromSymbol(string value) => new StoryValue { Kind = StoryValueKind.Symbol, Symbol = value ?? string.Empty };

        /// <summary>Parses "12", "-3", "true", "false" or an identifier.</summary>
        public static bool TryParse(string text, out StoryValue value)
        {
            value = default;
            if (string.IsNullOrWhiteSpace(text)) return false;
            text = text.Trim();
            if (int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out int i)) { value = FromInt(i); return true; }
            if (string.Equals(text, "true", StringComparison.OrdinalIgnoreCase)) { value = FromBool(true); return true; }
            if (string.Equals(text, "false", StringComparison.OrdinalIgnoreCase)) { value = FromBool(false); return true; }
            if (HollowScriptParser.IsIdentifier(text)) { value = FromSymbol(text); return true; }
            return false;
        }

        /// <summary>Numeric view used for comparisons: booleans are 0/1, symbols are not numeric.</summary>
        public bool TryGetNumber(out int number)
        {
            switch (Kind)
            {
                case StoryValueKind.Integer: number = Integer; return true;
                case StoryValueKind.Boolean: number = Boolean ? 1 : 0; return true;
                default: number = 0; return false;
            }
        }

        public bool Equals(StoryValue other)
        {
            if (Kind == StoryValueKind.Symbol || other.Kind == StoryValueKind.Symbol)
            {
                return Kind == other.Kind && string.Equals(Symbol, other.Symbol, StringComparison.Ordinal);
            }
            TryGetNumber(out int a);
            other.TryGetNumber(out int b);
            return a == b;
        }

        public override bool Equals(object obj) => obj is StoryValue other && Equals(other);

        public override int GetHashCode()
        {
            if (Kind == StoryValueKind.Symbol) return Symbol?.GetHashCode() ?? 0;
            TryGetNumber(out int n);
            return n;
        }

        public override string ToString()
        {
            switch (Kind)
            {
                case StoryValueKind.Integer: return Integer.ToString(CultureInfo.InvariantCulture);
                case StoryValueKind.Boolean: return Boolean ? "true" : "false";
                default: return Symbol ?? string.Empty;
            }
        }
    }
}
