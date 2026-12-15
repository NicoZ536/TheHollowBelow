using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace HollowBelow.Narrative.Core
{
    /// <summary>
    /// Story variables and flags (STORY_BIBLE 7.1). Single source of truth for narrative branching.
    /// Unset integers read as 0, unset booleans as false.
    /// </summary>
    public sealed class NarrativeState
    {
        // Canonical variable names. Scripts and documents must use these spellings.
        public const string EvidenceArbiter = "evidence_arbiter";
        public const string OrlikTapes = "orlik_tapes";
        public const string OrlikReconstructed = "orlik_reconstructed";
        public const string TeoTrust = "teo_trust";
        public const string HannaLetterOpened = "hanna_letter_opened";
        public const string LotteMet = "lotte_met";
        public const string FinalChoice = "final_choice";
        public const string VoxSourceRevealed = "vox_source_revealed";

        private static readonly Regex ConditionRegex = new Regex(
            @"^\s*(?<var>[a-z0-9_]+)\s*(?<cmp>==|!=|>=|<=|>|<)\s*(?<val>[A-Za-z0-9_\-]+)\s*$", RegexOptions.CultureInvariant);

        private readonly Dictionary<string, StoryValue> _values = new Dictionary<string, StoryValue>();

        public event Action<string, StoryValue> Changed;

        public IReadOnlyDictionary<string, StoryValue> Values => _values;

        public StoryValue Get(string variable) => _values.TryGetValue(variable, out var v) ? v : StoryValue.FromInt(0);

        public int GetInt(string variable) => Get(variable).TryGetNumber(out int n) ? n : 0;

        public bool GetBool(string variable) => GetInt(variable) != 0;

        public string GetSymbol(string variable) => _values.TryGetValue(variable, out var v) && v.Kind == StoryValueKind.Symbol ? v.Symbol : string.Empty;

        public bool IsSet(string variable) => _values.ContainsKey(variable);

        public void Set(string variable, StoryValue value)
        {
            if (!HollowScriptParser.IsIdentifier(variable)) throw new ArgumentException($"Invalid variable name '{variable}'.", nameof(variable));
            _values[variable] = value;
            Changed?.Invoke(variable, value);
        }

        public void Apply(string variable, SetOperator op, StoryValue value)
        {
            switch (op)
            {
                case SetOperator.Add:
                    Set(variable, StoryValue.FromInt(GetInt(variable) + (value.TryGetNumber(out int a) ? a : 0)));
                    break;
                case SetOperator.Subtract:
                    Set(variable, StoryValue.FromInt(GetInt(variable) - (value.TryGetNumber(out int s) ? s : 0)));
                    break;
                default:
                    Set(variable, value);
                    break;
            }
        }

        public bool Compare(string variable, CompareOperator op, StoryValue value)
        {
            var current = Get(variable);
            if (op == CompareOperator.Equal) return current.Equals(value);
            if (op == CompareOperator.NotEqual) return !current.Equals(value);
            if (!current.TryGetNumber(out int a) || !value.TryGetNumber(out int b)) return false;
            switch (op)
            {
                case CompareOperator.GreaterOrEqual: return a >= b;
                case CompareOperator.LessOrEqual: return a <= b;
                case CompareOperator.Greater: return a > b;
                default: return a < b;
            }
        }

        /// <summary>Evaluates "var cmp value" (e.g. "orlik_tapes>=7"). Empty condition is true.</summary>
        public bool Evaluate(string condition)
        {
            if (string.IsNullOrWhiteSpace(condition)) return true;
            if (!TryParseCondition(condition, out string variable, out var op, out var value))
                throw new FormatException($"Invalid condition '{condition}'.");
            return Compare(variable, op, value);
        }

        public static bool TryParseCondition(string condition, out string variable, out CompareOperator op, out StoryValue value)
        {
            variable = null; op = CompareOperator.Equal; value = default;
            var m = ConditionRegex.Match(condition ?? string.Empty);
            if (!m.Success || !StoryValue.TryParse(m.Groups["val"].Value, out value)) return false;
            variable = m.Groups["var"].Value;
            switch (m.Groups["cmp"].Value)
            {
                case "==": op = CompareOperator.Equal; break;
                case "!=": op = CompareOperator.NotEqual; break;
                case ">=": op = CompareOperator.GreaterOrEqual; break;
                case "<=": op = CompareOperator.LessOrEqual; break;
                case ">": op = CompareOperator.Greater; break;
                default: op = CompareOperator.Less; break;
            }
            return true;
        }

        /// <summary>Applies a document effect such as "evidence_arbiter+=1" or "hanna_letter_opened=true".</summary>
        public void ApplyEffect(string effect)
        {
            if (!TryParseEffect(effect, out string variable, out var op, out var value))
                throw new FormatException($"Invalid effect '{effect}'.");
            Apply(variable, op, value);
        }

        public static bool TryParseEffect(string effect, out string variable, out SetOperator op, out StoryValue value)
        {
            variable = null; op = SetOperator.Assign; value = default;
            var m = Regex.Match(effect ?? string.Empty, @"^\s*(?<var>[a-z0-9_]+)\s*(?<op>\+=|-=|=)\s*(?<val>[A-Za-z0-9_\-]+)\s*$");
            if (!m.Success || !StoryValue.TryParse(m.Groups["val"].Value, out value)) return false;
            variable = m.Groups["var"].Value;
            op = m.Groups["op"].Value == "+=" ? SetOperator.Add : m.Groups["op"].Value == "-=" ? SetOperator.Subtract : SetOperator.Assign;
            if (op != SetOperator.Assign && value.Kind != StoryValueKind.Integer) return false;
            return true;
        }

        /// <summary>Serialises to "name=value" pairs for save games.</summary>
        public Dictionary<string, string> Export()
        {
            var result = new Dictionary<string, string>();
            foreach (var pair in _values) result[pair.Key] = pair.Value.ToString();
            return result;
        }

        public void Import(IDictionary<string, string> data)
        {
            _values.Clear();
            if (data == null) return;
            foreach (var pair in data)
            {
                if (HollowScriptParser.IsIdentifier(pair.Key) && StoryValue.TryParse(pair.Value, out var value)) _values[pair.Key] = value;
            }
        }
    }

    public enum Ending
    {
        Silence,
        Record,
        Choir,
        RoomTone
    }

    /// <summary>Ending resolution exactly as STORY_BIBLE 7.2. Scripts implement the same logic; a test keeps both in sync.</summary>
    public static class EndingResolver
    {
        public const int EvidenceThreshold = 4;
        public const int TeoTrustThreshold = 2;
        public const int OrlikTapeCount = 7;

        public static bool IsTellThemAvailable(NarrativeState state) =>
            state.GetBool(NarrativeState.OrlikReconstructed) && state.GetInt(NarrativeState.TeoTrust) >= TeoTrustThreshold;

        public static Ending Resolve(NarrativeState state)
        {
            string choice = state.GetSymbol(NarrativeState.FinalChoice);
            if (choice == "take_center") return Ending.Choir;
            if (choice == "tell_them" && IsTellThemAvailable(state)) return Ending.RoomTone;
            return state.GetInt(NarrativeState.EvidenceArbiter) >= EvidenceThreshold ? Ending.Record : Ending.Silence;
        }
    }
}
