using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;
using HollowBelow.Core.Ids;

namespace HollowBelow.Story.Domain
{
    /// <summary>
    /// Parser for the bilingual .hollow dialogue format (docs/narrative/SCRIPT_FORMAT.md).
    /// Never throws on content errors: every problem becomes a diagnostic with file and line.
    /// Parsing happens at load time only (never per frame).
    /// </summary>
    public static class HollowScriptParser
    {
        private static readonly Regex KeyRegex = new Regex("^[a-z0-9_]+$", RegexOptions.CultureInvariant);
        private static readonly Regex SpeakerRegex = new Regex("^[A-Z][A-Z0-9_]*$", RegexOptions.CultureInvariant);
        private static readonly Regex LineRegex = new Regex(
            @"^(?<speaker>[A-Z][A-Z0-9_]*)\s+(?<id>[a-z0-9_.]+)\s*(\((?<dir>[^)]*)\))?\s*:\s*(?<text>.+)$",
            RegexOptions.CultureInvariant);
        private static readonly Regex OptionRegex = new Regex(
            "^\\*\\s+(?<id>[a-z0-9_.]+)\\s+\"(?<en>[^\"]+)\"(\\s+\"(?<de>[^\"]+)\")?\\s*->\\s*(?<target>[a-z0-9_.]+)$",
            RegexOptions.CultureInvariant);
        private static readonly Regex SetRegex = new Regex(
            @"^SET\s+(?<var>[a-z0-9_.]+)\s*(?<op>\+=|-=|=)\s*(?<val>\S+)$", RegexOptions.CultureInvariant);
        private static readonly Regex IfRegex = new Regex(
            @"^IF\s+(?<var>[a-z0-9_.]+)\s*(?<cmp>==|!=|>=|<=|>|<)\s*(?<val>\S+)\s+GOTO\s+(?<target>[a-z0-9_.]+)$", RegexOptions.CultureInvariant);

        public static readonly string[] Channels = { "world", "inner", "radio", "pa", "log", "memory", "creature", "echo" };
        public static readonly string[] Priorities = { "low", "normal", "high", "critical" };
        public static readonly string[] MusicStates = { "silence", "exploration", "unease", "suspense", "investigation", "threat", "chase", "climax", "aftermath", "release" };
        public static readonly string[] DistortionKinds = { "tunnel_vision", "resonance_shift", "concussion", "flashback", "reality_glitch" };

        /// <summary>Metadata keys: snake_case.</summary>
        public static bool IsKey(string text) => !string.IsNullOrEmpty(text) && KeyRegex.IsMatch(text);

        /// <summary>Stable ID of the given category (ARCHITECTURE §5.4), e.g. IsId("seq.z0_intro", "seq").</summary>
        public static bool IsId(string text, string category) =>
            StableIds.IsValid(text) && text.Length > category.Length + 1 &&
            string.Equals(StableIds.GetCategory(text), category, StringComparison.Ordinal);

        /// <summary>Story variables are flags ("flag.*", bool) or counters ("counter.*", int).</summary>
        public static bool IsVariable(string text) => IsId(text, "flag") || IsId(text, "counter");

        /// <summary>Audio cue ids: categories sfx, vo, amb, mus.</summary>
        public static bool IsCueId(string text)
        {
            if (!StableIds.IsValid(text)) return false;
            string c = StableIds.GetCategory(text);
            return (c == "sfx" || c == "vo" || c == "amb" || c == "mus") && text.Length > c.Length + 1;
        }

        public static HollowScript Parse(string text, string sourceName)
        {
            var script = new HollowScript { SourceName = sourceName ?? "<memory>" };
            if (text == null) return script;

            var lines = text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
            DialogueSequence current = null;
            ScriptCommand openChoice = null;
            ScriptCommand lastLine = null;      // target for a following "de:" translation
            ChoiceOption lastOption = null;

            for (int index = 0; index < lines.Length; index++)
            {
                int lineNo = index + 1;
                string line = lines[index].Trim();
                if (line.Length == 0 || line.StartsWith("#", StringComparison.Ordinal)) continue;

                if (line.StartsWith("de:", StringComparison.Ordinal))
                {
                    string translation = line.Substring(3).Trim();
                    if (translation.Length == 0) Error(script, lineNo, "Empty German translation.");
                    else if (lastLine != null && lastLine.TextDe == null) lastLine.TextDe = translation;
                    else if (lastOption != null && lastOption.TextDe == null) lastOption.TextDe = Unquote(translation);
                    else Error(script, lineNo, "'de:' must directly follow a dialogue line or choice option that has no translation yet.");
                    lastLine = null;
                    lastOption = null;
                    continue;
                }
                lastLine = null;
                lastOption = null;

                if (line.StartsWith("===", StringComparison.Ordinal))
                {
                    if (openChoice != null) Error(script, lineNo, "CHOICE block not closed with END before new sequence.");
                    openChoice = null;
                    string id = line.Substring(3).Trim();
                    if (!IsId(id, "seq")) { Error(script, lineNo, $"Invalid sequence id '{id}' (expected seq.<name>)."); current = null; continue; }
                    current = new DialogueSequence { Id = id, SourceName = script.SourceName, SourceLine = lineNo };
                    script.Sequences.Add(current);
                    continue;
                }

                if (line.StartsWith("@", StringComparison.Ordinal))
                {
                    ParseMetadata(script, current, line, lineNo);
                    continue;
                }

                if (current == null)
                {
                    Error(script, lineNo, "Content outside of a sequence (missing '=== seq.<name>').");
                    continue;
                }

                if (openChoice != null)
                {
                    if (line == "END")
                    {
                        if (openChoice.Options.Count == 0) Error(script, lineNo, "CHOICE without options.");
                        ValidateChoiceDefault(script, openChoice);
                        openChoice = null;
                        continue;
                    }
                    var om = OptionRegex.Match(line);
                    if (!om.Success || !IsId(om.Groups["id"].Value, "choice") || !IsId(om.Groups["target"].Value, "seq"))
                    {
                        Error(script, lineNo, "Expected '* choice.<id> \"EN\" [\"DE\"] -> seq.<id>' or END inside CHOICE.");
                        continue;
                    }
                    var option = new ChoiceOption
                    {
                        Id = om.Groups["id"].Value,
                        TextEn = om.Groups["en"].Value,
                        TextDe = om.Groups["de"].Success ? om.Groups["de"].Value : null,
                        TargetSequence = om.Groups["target"].Value,
                        SourceLine = lineNo
                    };
                    openChoice.Options.Add(option);
                    lastOption = option;
                    continue;
                }

                var command = ParseCommand(script, line, lineNo, out bool opensChoice);
                if (command == null) continue;
                current.Commands.Add(command);
                if (opensChoice) openChoice = command;
                if (command.Type == ScriptCommandType.Line) lastLine = command;
            }

            if (openChoice != null) Error(script, openChoice.SourceLine, "CHOICE block not closed with END at end of file.");
            foreach (var seq in script.Sequences) ValidateSequenceMetadata(script, seq);
            return script;
        }

        private static string Unquote(string text)
        {
            if (text.Length >= 2 && text[0] == '"' && text[text.Length - 1] == '"') return text.Substring(1, text.Length - 2);
            return text;
        }

        private static void ParseMetadata(HollowScript script, DialogueSequence current, string line, int lineNo)
        {
            int space = line.IndexOf(' ');
            string key = (space < 0 ? line.Substring(1) : line.Substring(1, space - 1)).Trim();
            string value = space < 0 ? string.Empty : line.Substring(space + 1).Trim();
            if (!IsKey(key)) { Error(script, lineNo, $"Invalid metadata key '{key}'."); return; }
            var target = current == null ? script.FileMetadata : current.Metadata;
            if (target.ContainsKey(key)) Warning(script, lineNo, $"Duplicate metadata '@{key}', last value wins.");
            target[key] = value;
        }

        private static ScriptCommand ParseCommand(HollowScript script, string line, int lineNo, out bool opensChoice)
        {
            opensChoice = false;
            string keyword = FirstWord(line);
            string rest = line.Length > keyword.Length ? line.Substring(keyword.Length).Trim() : string.Empty;

            switch (keyword)
            {
                case "WAIT":
                    if (!TryFloat(rest, 0f, 120f, out float seconds)) { Error(script, lineNo, $"WAIT needs seconds between 0 and 120, got '{rest}'."); return null; }
                    return new ScriptCommand { Type = ScriptCommandType.Wait, Number = seconds, SourceLine = lineNo };

                case "SFX":
                    if (!IsCueId(rest)) { Error(script, lineNo, $"SFX needs an audio cue id (sfx./vo./amb./mus.), got '{rest}'."); return null; }
                    return new ScriptCommand { Type = ScriptCommandType.Sfx, Argument = rest, SourceLine = lineNo };

                case "EVENT":
                    if (!StableIds.IsValid(rest) || rest.IndexOf('.') < 0) { Error(script, lineNo, $"EVENT needs a Stable ID such as event.z1_gate_open, got '{rest}'."); return null; }
                    return new ScriptCommand { Type = ScriptCommandType.Event, Argument = rest, SourceLine = lineNo };

                case "BEAT":
                    if (!IsId(rest, "beat")) { Error(script, lineNo, $"BEAT needs a beat.<id>, got '{rest}'."); return null; }
                    return new ScriptCommand { Type = ScriptCommandType.Beat, Argument = rest, SourceLine = lineNo };

                case "AUTOSAVE":
                    if (!StableIds.IsValid(rest)) { Error(script, lineNo, $"AUTOSAVE needs a reason Stable ID, got '{rest}'."); return null; }
                    return new ScriptCommand { Type = ScriptCommandType.Autosave, Argument = rest, SourceLine = lineNo };

                case "STRESS":
                    if (!TryFloat(rest, -1f, 1f, out float stress)) { Error(script, lineNo, $"STRESS needs an amount between -1 and 1, got '{rest}'."); return null; }
                    return new ScriptCommand { Type = ScriptCommandType.Stress, Number = stress, SourceLine = lineNo };

                case "DISTORT":
                {
                    var parts = rest.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                    if (parts.Length != 3 || Array.IndexOf(DistortionKinds, parts[0]) < 0
                        || !TryFloat(parts[1], 0f, 1f, out float intensity) || !TryFloat(parts[2], 0f, 60f, out float duration))
                    {
                        Error(script, lineNo, "DISTORT syntax: DISTORT <kind> <intensity 0..1> <seconds 0..60>.");
                        return null;
                    }
                    return new ScriptCommand { Type = ScriptCommandType.Distort, Argument = parts[0], Number = intensity, Duration = duration, SourceLine = lineNo };
                }

                case "MUSIC":
                    if (Array.IndexOf(MusicStates, rest) < 0) { Error(script, lineNo, $"Unknown music state '{rest}'."); return null; }
                    return new ScriptCommand { Type = ScriptCommandType.Music, Argument = rest, SourceLine = lineNo };

                case "GOTO":
                    if (!IsId(rest, "seq")) { Error(script, lineNo, $"GOTO needs a seq.<id>, got '{rest}'."); return null; }
                    return new ScriptCommand { Type = ScriptCommandType.Goto, TargetSequence = rest, SourceLine = lineNo };

                case "SET":
                {
                    var m = SetRegex.Match(line);
                    if (!m.Success || !StoryValue.TryParse(m.Groups["val"].Value, out var value))
                    {
                        Error(script, lineNo, "SET syntax: SET flag.x = true|false | SET counter.x = n | += n | -= n.");
                        return null;
                    }
                    string variable = m.Groups["var"].Value;
                    var op = m.Groups["op"].Value == "+=" ? SetOperator.Add : m.Groups["op"].Value == "-=" ? SetOperator.Subtract : SetOperator.Assign;
                    if (!ValidateVariable(script, lineNo, variable, op, value)) return null;
                    return new ScriptCommand { Type = ScriptCommandType.Set, Variable = variable, SetOp = op, Value = value, SourceLine = lineNo };
                }

                case "IF":
                {
                    var m = IfRegex.Match(line);
                    if (!m.Success || !StoryValue.TryParse(m.Groups["val"].Value, out var value) || !IsVariable(m.Groups["var"].Value) || !IsId(m.Groups["target"].Value, "seq"))
                    {
                        Error(script, lineNo, "IF syntax: IF flag.x|counter.x <cmp> value GOTO seq.<id>.");
                        return null;
                    }
                    return new ScriptCommand
                    {
                        Type = ScriptCommandType.IfGoto,
                        Variable = m.Groups["var"].Value,
                        CompareOp = ParseCompare(m.Groups["cmp"].Value),
                        Value = value,
                        TargetSequence = m.Groups["target"].Value,
                        SourceLine = lineNo
                    };
                }

                case "CHOICE":
                {
                    var command = new ScriptCommand { Type = ScriptCommandType.Choice, Options = new List<ChoiceOption>(), SourceLine = lineNo };
                    foreach (var token in rest.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries))
                    {
                        int eq = token.IndexOf('=');
                        string key = eq < 0 ? token : token.Substring(0, eq);
                        string val = eq < 0 ? string.Empty : token.Substring(eq + 1);
                        if (key == "timeout" && TryFloat(val, 0.5f, 120f, out float t)) command.ChoiceTimeout = t;
                        else if (key == "default" && IsId(val, "choice")) command.ChoiceDefault = val;
                        else Error(script, lineNo, $"Unknown CHOICE argument '{token}'.");
                    }
                    if (command.ChoiceTimeout > 0f && string.IsNullOrEmpty(command.ChoiceDefault))
                        Error(script, lineNo, "CHOICE with timeout needs default=<choice.id>.");
                    opensChoice = true;
                    return command;
                }

                case "END":
                    Error(script, lineNo, "END without CHOICE.");
                    return null;
            }

            var lm = LineRegex.Match(line);
            if (lm.Success)
            {
                string id = lm.Groups["id"].Value;
                if (!IsId(id, "sub")) { Error(script, lineNo, $"Line id '{id}' must be sub.<name>."); return null; }
                return new ScriptCommand
                {
                    Type = ScriptCommandType.Line,
                    Speaker = lm.Groups["speaker"].Value,
                    LineId = id,
                    Direction = lm.Groups["dir"].Success ? lm.Groups["dir"].Value.Trim() : string.Empty,
                    TextEn = lm.Groups["text"].Value.Trim(),
                    SourceLine = lineNo
                };
            }

            if (SpeakerRegex.IsMatch(keyword))
                Error(script, lineNo, "Malformed dialogue line. Expected 'SPEAKER sub.<id> (direction): text'.");
            else
                Error(script, lineNo, $"Unrecognised statement '{keyword}'.");
            return null;
        }

        private static bool ValidateVariable(HollowScript script, int lineNo, string variable, SetOperator op, StoryValue value)
        {
            if (IsId(variable, "flag"))
            {
                if (op != SetOperator.Assign || !value.IsBool) { Error(script, lineNo, $"Flag '{variable}' can only be set to true or false."); return false; }
                return true;
            }
            if (IsId(variable, "counter"))
            {
                if (value.IsBool) { Error(script, lineNo, $"Counter '{variable}' needs an integer."); return false; }
                return true;
            }
            Error(script, lineNo, $"'{variable}' is not a story variable (flag.* or counter.*).");
            return false;
        }

        private static bool TryFloat(string text, float min, float max, out float value)
        {
            return float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out value) && value >= min && value <= max;
        }

        private static void ValidateChoiceDefault(HollowScript script, ScriptCommand choice)
        {
            if (string.IsNullOrEmpty(choice.ChoiceDefault)) return;
            foreach (var o in choice.Options) if (o.Id == choice.ChoiceDefault) return;
            Error(script, choice.SourceLine, $"CHOICE default '{choice.ChoiceDefault}' is not one of its options.");
        }

        private static void ValidateSequenceMetadata(HollowScript script, DialogueSequence seq)
        {
            if (string.IsNullOrWhiteSpace(seq.Context)) Error(script, seq.SourceLine, $"Sequence '{seq.Id}' is missing @context.");
            string channel = seq.Channel;
            if (string.IsNullOrWhiteSpace(channel)) Error(script, seq.SourceLine, $"Sequence '{seq.Id}' is missing @channel.");
            else if (Array.IndexOf(Channels, channel) < 0) Error(script, seq.SourceLine, $"Sequence '{seq.Id}' has unknown channel '{channel}'.");
            string priority = seq.Get("priority");
            if (priority != null && Array.IndexOf(Priorities, priority) < 0) Error(script, seq.SourceLine, $"Sequence '{seq.Id}' has unknown priority '{priority}'.");
            foreach (var boolKey in new[] { "interruptible", "lock_input" })
            {
                string v = seq.Get(boolKey);
                if (v != null && v != "true" && v != "false") Error(script, seq.SourceLine, $"Sequence '{seq.Id}': @{boolKey} must be true or false.");
            }
            string trigger = seq.Trigger;
            if (trigger != null && !StableIds.IsValid(trigger)) Error(script, seq.SourceLine, $"Sequence '{seq.Id}': @trigger must be a Stable ID.");
            string interact = seq.Get("on_interact");
            if (interact != null && !StableIds.IsValid(interact)) Error(script, seq.SourceLine, $"Sequence '{seq.Id}': @on_interact must be a Stable ID.");
            string puzzle = seq.Get("on_puzzle");
            if (puzzle != null && !IsId(puzzle, "puzzle")) Error(script, seq.SourceLine, $"Sequence '{seq.Id}': @on_puzzle must be a puzzle.* id.");
            string flag = seq.Get("on_flag");
            if (flag != null && !IsId(flag, "flag")) Error(script, seq.SourceLine, $"Sequence '{seq.Id}': @on_flag must be a flag.* id.");
            string requires = seq.Get("requires");
            if (requires != null && !StoryState.TryParseCondition(requires, out _, out _, out _))
                Error(script, seq.SourceLine, $"Sequence '{seq.Id}': @requires '{requires}' is not a condition (e.g. counter.orlik_tapes>=3).");
        }

        private static CompareOperator ParseCompare(string op)
        {
            switch (op)
            {
                case "==": return CompareOperator.Equal;
                case "!=": return CompareOperator.NotEqual;
                case ">=": return CompareOperator.GreaterOrEqual;
                case "<=": return CompareOperator.LessOrEqual;
                case ">": return CompareOperator.Greater;
                default: return CompareOperator.Less;
            }
        }

        private static string FirstWord(string line)
        {
            int i = 0;
            while (i < line.Length && !char.IsWhiteSpace(line[i])) i++;
            return line.Substring(0, i);
        }

        private static void Error(HollowScript script, int line, string message) =>
            script.Diagnostics.Add(new ScriptDiagnostic { Source = script.SourceName, Line = line, Message = message, IsError = true });

        private static void Warning(HollowScript script, int line, string message) =>
            script.Diagnostics.Add(new ScriptDiagnostic { Source = script.SourceName, Line = line, Message = message, IsError = false });
    }
}
