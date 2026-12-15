using System.Collections.Generic;

namespace HollowBelow.Story.Domain
{
    /// <summary>
    /// All loaded .hollow scripts. Performs cross-file validation: unique ids, resolvable jumps, known speakers.
    /// </summary>
    public sealed class ScriptLibrary
    {
        private readonly Dictionary<string, DialogueSequence> _sequences = new Dictionary<string, DialogueSequence>();
        private readonly Dictionary<string, ScriptCommand> _lines = new Dictionary<string, ScriptCommand>();
        private readonly List<HollowScript> _scripts = new List<HollowScript>();

        public IReadOnlyDictionary<string, DialogueSequence> Sequences => _sequences;
        public IReadOnlyDictionary<string, ScriptCommand> Lines => _lines;
        public IReadOnlyList<HollowScript> Scripts => _scripts;
        public readonly List<ScriptDiagnostic> Diagnostics = new List<ScriptDiagnostic>();

        public void Add(HollowScript script)
        {
            _scripts.Add(script);
            Diagnostics.AddRange(script.Diagnostics);
            var choiceIds = new HashSet<string>();
            foreach (var seq in script.Sequences)
            {
                if (_sequences.TryGetValue(seq.Id, out var existing))
                {
                    Error(seq.SourceName, seq.SourceLine, $"Duplicate sequence id '{seq.Id}' (first in {existing.SourceName}:{existing.SourceLine}).");
                    continue;
                }
                _sequences[seq.Id] = seq;
                foreach (var cmd in seq.Commands)
                {
                    if (cmd.Type == ScriptCommandType.Line)
                    {
                        if (_lines.ContainsKey(cmd.LineId)) Error(seq.SourceName, cmd.SourceLine, $"Duplicate line id '{cmd.LineId}'.");
                        else _lines[cmd.LineId] = cmd;
                    }
                    else if (cmd.Type == ScriptCommandType.Choice)
                    {
                        foreach (var option in cmd.Options)
                        {
                            if (!choiceIds.Add(option.Id) || _lines.ContainsKey(option.Id))
                                Error(seq.SourceName, option.SourceLine, $"Duplicate choice id '{option.Id}'.");
                        }
                    }
                }
            }
        }

        public HollowScript AddText(string text, string sourceName)
        {
            var script = HollowScriptParser.Parse(text, sourceName);
            Add(script);
            return script;
        }

        public bool TryGetSequence(string id, out DialogueSequence sequence) => _sequences.TryGetValue(id, out sequence);

        /// <summary>Cross-file checks. Call after all scripts are added.</summary>
        public void Validate(ICollection<string> knownSpeakers)
        {
            foreach (var seq in _sequences.Values)
            {
                foreach (var cmd in seq.Commands)
                {
                    switch (cmd.Type)
                    {
                        case ScriptCommandType.Line:
                            if (knownSpeakers != null && !knownSpeakers.Contains(cmd.Speaker))
                                Error(seq.SourceName, cmd.SourceLine, $"Unknown speaker '{cmd.Speaker}'.");
                            if (string.IsNullOrWhiteSpace(cmd.TextDe))
                                Error(seq.SourceName, cmd.SourceLine, $"Line '{cmd.LineId}' has no German translation (de:).");
                            break;
                        case ScriptCommandType.Goto:
                        case ScriptCommandType.IfGoto:
                            if (!_sequences.ContainsKey(cmd.TargetSequence))
                                Error(seq.SourceName, cmd.SourceLine, $"Jump target '{cmd.TargetSequence}' does not exist.");
                            break;
                        case ScriptCommandType.Choice:
                            foreach (var option in cmd.Options)
                            {
                                if (!_sequences.ContainsKey(option.TargetSequence))
                                    Error(seq.SourceName, option.SourceLine, $"Choice target '{option.TargetSequence}' does not exist.");
                                if (string.IsNullOrWhiteSpace(option.TextDe))
                                    Error(seq.SourceName, option.SourceLine, $"Choice '{option.Id}' has no German text.");
                            }
                            break;
                    }
                }
            }
        }

        public bool HasErrors
        {
            get
            {
                foreach (var d in Diagnostics) if (d.IsError) return true;
                return false;
            }
        }

        private void Error(string source, int line, string message) =>
            Diagnostics.Add(new ScriptDiagnostic { Source = source, Line = line, Message = message, IsError = true });
    }
}
