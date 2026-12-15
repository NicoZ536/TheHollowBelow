using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;

namespace HollowBelow.Narrative.Core
{
    /// <summary>
    /// Parser for the .hollow dialogue format (Docs/Narrative/SCRIPT_FORMAT.md).
    /// Never throws on content errors: every problem becomes a diagnostic with file and line.
    /// </summary>
    public static class HollowScriptParser
    {
        private static readonly Regex IdentifierRegex = new Regex("^[a-z0-9_]+$", RegexOptions.CultureInvariant);
        private static readonly Regex SpeakerRegex = new Regex("^[A-Z][A-Z0-9_]*$", RegexOptions.CultureInvariant);
        private static readonly Regex LineRegex = new Regex(
            @"^(?<speaker>[A-Z][A-Z0-9_]*)\s+(?<id>[a-z0-9_]+)\s*(\((?<dir>[^)]*)\))?\s*:\s*(?<text>.+)$",
            RegexOptions.CultureInvariant);
        private static readonly Regex OptionRegex = new Regex(
            "^\\*\\s+(?<id>[a-z0-9_]+)\\s+\"(?<text>[^\"]+)\"\\s*->\\s*(?<target>[a-z0-9_]+)$",
            RegexOptions.CultureInvariant);
        private static readonly Regex SetRegex = new Regex(
            @"^SET\s+(?<var>[a-z0-9_]+)\s*(?<op>\+=|-=|=)\s*(?<val>\S+)$", RegexOptions.CultureInvariant);
        private static readonly Regex IfRegex = new Regex(
            @"^IF\s+(?<var>[a-z0-9_]+)\s*(?<cmp>==|!=|>=|<=|>|<)\s*(?<val>\S+)\s+GOTO\s+(?<target>[a-z0-9_]+)$", RegexOptions.CultureInvariant);

        public static readonly string[] Channels = { "world", "radio", "phone", "vox_speaker", "log", "memory", "inner", "creature", "tv", "archive" };
        public static readonly string[] Priorities = { "low", "normal", "high", "critical" };
        public static readonly string[] MusicStates = { "silence", "exploration", "unease", "suspense", "investigation", "threat", "chase", "climax", "aftermath" };

        public static bool IsIdentifier(string text) => !string.IsNullOrEmpty(text) && IdentifierRegex.IsMatch(text);

        public static HollowScript Parse(string text, string sourceName)
        {
            var script = new HollowScript { SourceName = sourceName ?? "<memory>" };
            if (text == null) return script;

            var lines = text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
            DialogueSequence current = null;
            ScriptCommand openChoice = null;

            for (int index = 0; index < lines.Length; index++)
            {
                int lineNo = index + 1;
                string line = lines[index].Trim();
                if (line.Length == 0 || line.StartsWith("#", StringComparison.Ordinal)) continue;

                if (line.StartsWith("===", StringComparison.Ordinal))
                {
                    if (openChoice != null) Error(script, lineNo, "CHOICE block not closed with END before new sequence.");
                    openChoice = null;
                    string id = line.Substring(3).Trim();
                    if (!IsIdentifier(id)) { Error(script, lineNo, $"Invalid sequence id '{id}'."); current = null; continue; }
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
                    Error(script, lineNo, "Content outside of a sequence (missing '=== id').");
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
                    if (!om.Success) { Error(script, lineNo, "Expected '* choice_id \"Text\" -> sequence_id' or END inside CHOICE."); continue; }
                    openChoice.Options.Add(new ChoiceOption
                    {
                        Id = om.Groups["id"].Value,
                        Text = om.Groups["text"].Value,
                        TargetSequence = om.Groups["target"].Value,
                        SourceLine = lineNo
                    });
                    continue;
                }

                var command = ParseCommand(script, line, lineNo, out bool opensChoice);
                if (command == null) continue;
                current.Commands.Add(command);
                if (opensChoice) openChoice = command;
            }

            if (openChoice != null) Error(script, openChoice.SourceLine, "CHOICE block not closed with END at end of file.");
            foreach (var seq in script.Sequences) ValidateSequenceMetadata(script, seq);
            return script;
        }

        private static void ParseMetadata(HollowScript script, DialogueSequence current, string line, int lineNo)
        {
            int space = line.IndexOf(' ');
            string key = (space < 0 ? line.Substring(1) : line.Substring(1, space - 1)).Trim();
            string value = space < 0 ? string.Empty : line.Substring(space + 1).Trim();
            if (!IsIdentifier(key)) { Error(script, lineNo, $"Invalid metadata key '{key}'."); return; }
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
                    if (!float.TryParse(rest, NumberStyles.Float, CultureInfo.InvariantCulture, out float seconds) || seconds < 0f || seconds > 120f)
                    {
                        Error(script, lineNo, $"WAIT needs seconds between 0 and 120, got '{rest}'.");
                        return null;
                    }
                    return new ScriptCommand { Type = ScriptCommandType.Wait, Seconds = seconds, SourceLine = lineNo };

                case "SFX":
                case "EVENT":
                    if (!IsIdentifier(rest)) { Error(script, lineNo, $"{keyword} needs a snake_case id, got '{rest}'."); return null; }
                    return new ScriptCommand { Type = keyword == "SFX" ? ScriptCommandType.Sfx : ScriptCommandType.Event, Argument = rest, SourceLine = lineNo };

                case "MUSIC":
                    if (Array.IndexOf(MusicStates, rest) < 0) { Error(script, lineNo, $"Unknown music state '{rest}'."); return null; }
                    return new ScriptCommand { Type = ScriptCommandType.Music, Argument = rest, SourceLine = lineNo };

                case "GOTO":
                    if (!IsIdentifier(rest)) { Error(script, lineNo, $"GOTO needs a sequence id, got '{rest}'."); return null; }
                    return new ScriptCommand { Type = ScriptCommandType.Goto, TargetSequence = rest, SourceLine = lineNo };

                case "SET":
                {
                    var m = SetRegex.Match(line);
                    if (!m.Success || !StoryValue.TryParse(m.Groups["val"].Value, out var value))
                    {
                        Error(script, lineNo, "SET syntax: SET var = value | SET var += n | SET var -= n.");
                        return null;
                    }
                    var op = m.Groups["op"].Value == "+=" ? SetOperator.Add : m.Groups["op"].Value == "-=" ? SetOperator.Subtract : SetOperator.Assign;
                    if (op != SetOperator.Assign && value.Kind != StoryValueKind.Integer)
                    {
                        Error(script, lineNo, "SET += / -= needs an integer value.");
                        return null;
                    }
                    return new ScriptCommand { Type = ScriptCommandType.Set, Variable = m.Groups["var"].Value, SetOp = op, Value = value, SourceLine = lineNo };
                }

                case "IF":
                {
                    var m = IfRegex.Match(line);
                    if (!m.Success || !StoryValue.TryParse(m.Groups["val"].Value, out var value))
                    {
                        Error(script, lineNo, "IF syntax: IF var <cmp> value GOTO sequence_id.");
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
                        if (key == "timeout" && float.TryParse(val, NumberStyles.Float, CultureInfo.InvariantCulture, out float t) && t > 0f) command.ChoiceTimeout = t;
                        else if (key == "default" && IsIdentifier(val)) command.ChoiceDefault = val;
                        else Error(script, lineNo, $"Unknown CHOICE argument '{token}'.");
                    }
                    if (command.ChoiceTimeout > 0f && string.IsNullOrEmpty(command.ChoiceDefault))
                        Error(script, lineNo, "CHOICE with timeout needs default=<choice_id>.");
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
                string text = lm.Groups["text"].Value.Trim();
                if (text.Length == 0) { Error(script, lineNo, "Dialogue line without text."); return null; }
                return new ScriptCommand
                {
                    Type = ScriptCommandType.Line,
                    Speaker = lm.Groups["speaker"].Value,
                    LineId = lm.Groups["id"].Value,
                    Direction = lm.Groups["dir"].Success ? lm.Groups["dir"].Value.Trim() : string.Empty,
                    Text = text,
                    SourceLine = lineNo
                };
            }

            if (SpeakerRegex.IsMatch(keyword))
                Error(script, lineNo, $"Malformed dialogue line. Expected 'SPEAKER line_id (direction): text'.");
            else
                Error(script, lineNo, $"Unrecognised statement '{keyword}'.");
            return null;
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
            string interruptible = seq.Get("interruptible");
            if (interruptible != null && interruptible != "true" && interruptible != "false") Error(script, seq.SourceLine, $"Sequence '{seq.Id}': @interruptible must be true or false.");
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
