using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using HollowBelow.Core.Save;

namespace HollowBelow.Story.Domain
{
    /// <summary>
    /// Persistent narrative state: flags ("flag.*", bool) and counters ("counter.*", int).
    /// Engine-free core of the IStoryState service; saved as section "story" (ARCHITECTURE §7).
    /// Unset counters read as 0, unset flags as false.
    /// </summary>
    public sealed class StoryState : ISaveable
    {
        public const string SectionKey = "story";
        public const int CurrentVersion = 1;

        private static readonly Regex ConditionRegex = new Regex(
            @"^\s*(?<var>[a-z0-9_.]+)\s*(?<cmp>==|!=|>=|<=|>|<)\s*(?<val>[a-z0-9\-]+)\s*$", RegexOptions.CultureInvariant);
        private static readonly Regex EffectRegex = new Regex(
            @"^\s*(?<var>[a-z0-9_.]+)\s*(?<op>\+=|-=|=)\s*(?<val>[a-z0-9\-]+)\s*$", RegexOptions.CultureInvariant);

        private readonly Dictionary<string, bool> _flags = new Dictionary<string, bool>(StringComparer.Ordinal);
        private readonly Dictionary<string, int> _counters = new Dictionary<string, int>(StringComparer.Ordinal);
        private readonly List<string> _keyBuffer = new List<string>();

        /// <summary>Raised after a flag changed its value (not when set to the same value).</summary>
        public event Action<string, bool> FlagChanged;

        /// <summary>Raised after a counter changed its value.</summary>
        public event Action<string, int> CounterChanged;

        public string SaveKey => SectionKey;

        public int SaveVersion => CurrentVersion;

        public IReadOnlyDictionary<string, bool> Flags => _flags;

        public IReadOnlyDictionary<string, int> Counters => _counters;

        public bool GetFlag(string flagId)
        {
            RequireCategory(flagId, "flag");
            return _flags.TryGetValue(flagId, out bool v) && v;
        }

        public void SetFlag(string flagId, bool value)
        {
            RequireCategory(flagId, "flag");
            bool old = _flags.TryGetValue(flagId, out bool v) && v;
            _flags[flagId] = value;
            if (old != value) FlagChanged?.Invoke(flagId, value);
        }

        public int GetCounter(string counterId)
        {
            RequireCategory(counterId, "counter");
            return _counters.TryGetValue(counterId, out int v) ? v : 0;
        }

        public void SetCounter(string counterId, int value)
        {
            RequireCategory(counterId, "counter");
            int old = _counters.TryGetValue(counterId, out int v) ? v : 0;
            _counters[counterId] = value;
            if (old != value) CounterChanged?.Invoke(counterId, value);
        }

        /// <summary>Reads a flag (0/1) or counter as a number.</summary>
        public int GetNumber(string variable)
        {
            if (HollowScriptParser.IsId(variable, "flag")) return GetFlag(variable) ? 1 : 0;
            return GetCounter(variable);
        }

        public void Apply(string variable, SetOperator op, StoryValue value)
        {
            if (HollowScriptParser.IsId(variable, "flag"))
            {
                if (op != SetOperator.Assign) throw new ArgumentException($"Flags can only be assigned: {variable}.");
                SetFlag(variable, value.AsBool);
                return;
            }
            int current = GetCounter(variable);
            switch (op)
            {
                case SetOperator.Add: SetCounter(variable, current + value.Number); break;
                case SetOperator.Subtract: SetCounter(variable, current - value.Number); break;
                default: SetCounter(variable, value.Number); break;
            }
        }

        public bool Compare(string variable, CompareOperator op, StoryValue value)
        {
            int a = GetNumber(variable);
            int b = value.Number;
            switch (op)
            {
                case CompareOperator.Equal: return a == b;
                case CompareOperator.NotEqual: return a != b;
                case CompareOperator.GreaterOrEqual: return a >= b;
                case CompareOperator.LessOrEqual: return a <= b;
                case CompareOperator.Greater: return a > b;
                default: return a < b;
            }
        }

        /// <summary>Evaluates "var cmp value" (e.g. "counter.engram_shards>=12"). Empty condition is true.</summary>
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
            if (!m.Success || !HollowScriptParser.IsVariable(m.Groups["var"].Value) || !StoryValue.TryParse(m.Groups["val"].Value, out value)) return false;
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

        /// <summary>Applies an effect such as "counter.engram_shards+=1" or "flag.read_miriam_diary=true".</summary>
        public void ApplyEffect(string effect)
        {
            if (!TryParseEffect(effect, out string variable, out var op, out var value))
                throw new FormatException($"Invalid effect '{effect}'.");
            Apply(variable, op, value);
        }

        public static bool TryParseEffect(string effect, out string variable, out SetOperator op, out StoryValue value)
        {
            variable = null; op = SetOperator.Assign; value = default;
            var m = EffectRegex.Match(effect ?? string.Empty);
            if (!m.Success || !StoryValue.TryParse(m.Groups["val"].Value, out value)) return false;
            variable = m.Groups["var"].Value;
            op = m.Groups["op"].Value == "+=" ? SetOperator.Add : m.Groups["op"].Value == "-=" ? SetOperator.Subtract : SetOperator.Assign;
            if (HollowScriptParser.IsId(variable, "flag")) return op == SetOperator.Assign && value.IsBool;
            if (HollowScriptParser.IsId(variable, "counter")) return !value.IsBool;
            return false;
        }

        /// <summary>Clears everything (new game).</summary>
        public void Reset()
        {
            _flags.Clear();
            _counters.Clear();
        }

        public void Capture(ISaveWriter writer)
        {
            foreach (var pair in _flags) writer.WriteBool(pair.Key, pair.Value);
            foreach (var pair in _counters) writer.WriteInt(pair.Key, pair.Value);
        }

        /// <summary>Restores flags and counters. Version 0 (no data) resets to defaults.</summary>
        public void Restore(ISaveReader reader)
        {
            _flags.Clear();
            _counters.Clear();
            if (reader == null || reader.Version == 0) return;
            _keyBuffer.Clear();
            _keyBuffer.AddRange(reader.Keys);
            foreach (string key in _keyBuffer)
            {
                if (HollowScriptParser.IsId(key, "flag") && reader.TryGetBool(key, out bool flag)) _flags[key] = flag;
                else if (HollowScriptParser.IsId(key, "counter") && reader.TryGetInt(key, out int counter)) _counters[key] = counter;
            }
        }

        private static void RequireCategory(string id, string category)
        {
            if (!HollowScriptParser.IsId(id, category))
                throw new ArgumentException($"'{id}' is not a valid {category}.* id.", nameof(id));
        }
    }

    /// <summary>The four endings (docs/narrative/STORY_BIBLE.md §7).</summary>
    public enum Ending
    {
        /// <summary>Ada cuts the hum without enough evidence: nobody believes her.</summary>
        Silence,
        /// <summary>Ada cuts the hum and brings Osei's evidence to the surface.</summary>
        Record,
        /// <summary>Ada takes Saal's place at the centre of the Choir.</summary>
        Choir,
        /// <summary>True ending: Ada plays the reconstructed call into the Choir.</summary>
        RoomTone
    }

    /// <summary>Ending resolution exactly as STORY_BIBLE §7.2. The finale script implements the same logic; a test keeps both in sync.</summary>
    public static class EndingResolver
    {
        public const string EvidenceArbiter = "counter.evidence_arbiter";
        public const string OrlikTapes = "counter.orlik_tapes";
        public const string OrlikReconstructed = "flag.orlik_reconstructed";
        public const string TeoTrust = "counter.teo_trust";
        public const string ChoseCutHum = "flag.final_cut_hum";
        public const string ChoseTakeCenter = "flag.final_take_center";
        public const string ChoseTellThem = "flag.final_tell_them";
        public const int EvidenceThreshold = 4;
        public const int TeoTrustThreshold = 2;
        public const int OrlikTapeCount = 7;

        public static bool IsTellThemAvailable(StoryState state) =>
            state.GetFlag(OrlikReconstructed) && state.GetCounter(TeoTrust) >= TeoTrustThreshold;

        public static Ending Resolve(StoryState state)
        {
            if (state.GetFlag(ChoseTakeCenter)) return Ending.Choir;
            if (state.GetFlag(ChoseTellThem) && IsTellThemAvailable(state)) return Ending.RoomTone;
            return state.GetCounter(EvidenceArbiter) >= EvidenceThreshold ? Ending.Record : Ending.Silence;
        }
    }
}
