using System.Collections.Generic;

namespace HollowBelow.Story.Domain
{
    public enum ScriptCommandType
    {
        Line,
        Wait,
        Sfx,
        Music,
        Event,
        Set,
        IfGoto,
        Goto,
        Choice,
        Beat,
        Autosave,
        Stress,
        Distort
    }

    public enum SetOperator
    {
        Assign,
        Add,
        Subtract
    }

    public enum CompareOperator
    {
        Equal,
        NotEqual,
        GreaterOrEqual,
        LessOrEqual,
        Greater,
        Less
    }

    /// <summary>One option of a CHOICE block. Text is bilingual (EN source, DE translation).</summary>
    public sealed class ChoiceOption
    {
        public string Id;
        public string TextEn;
        public string TextDe;
        public string TargetSequence;
        public int SourceLine;
    }

    /// <summary>One executable instruction of a .hollow sequence. Fields used depend on <see cref="Type"/>.</summary>
    public sealed class ScriptCommand
    {
        public ScriptCommandType Type;
        public int SourceLine;

        // Line
        public string Speaker;
        /// <summary>Stable ID of the line ("sub.*"); also the localization key and the VO cue suffix.</summary>
        public string LineId;
        public string Direction;
        public string TextEn;
        public string TextDe;

        // Wait (seconds), Stress (amount), Distort (intensity)
        public float Number;
        // Distort duration
        public float Duration;

        // Sfx / Music / Event / Beat / Autosave / Distort kind: argument
        public string Argument;

        // Set / If
        public string Variable;
        public SetOperator SetOp;
        public CompareOperator CompareOp;
        public StoryValue Value;

        // If / Goto
        public string TargetSequence;

        // Choice
        public List<ChoiceOption> Options;
        public float ChoiceTimeout;
        public string ChoiceDefault;
    }

    /// <summary>A named, executable block of a .hollow script (conversation, audio log, bark).</summary>
    public sealed class DialogueSequence
    {
        public string Id;
        public string SourceName;
        public int SourceLine;
        public readonly Dictionary<string, string> Metadata = new Dictionary<string, string>();
        public readonly List<ScriptCommand> Commands = new List<ScriptCommand>();

        public string Context => Get("context");
        public string Channel => Get("channel");
        public string Priority => Get("priority") ?? "normal";
        public bool Interruptible => !string.Equals(Get("interruptible"), "false", System.StringComparison.Ordinal);
        /// <summary>True when the sequence locks player input while it runs (cutscene-like moments).</summary>
        public bool LocksInput => string.Equals(Get("lock_input"), "true", System.StringComparison.Ordinal);
        public string Trigger => Get("trigger");

        public string Get(string key) => Metadata.TryGetValue(key, out var v) ? v : null;
    }

    public sealed class ScriptDiagnostic
    {
        public string Source;
        public int Line;
        public string Message;
        public bool IsError;

        public override string ToString() => $"{Source}:{Line}: {(IsError ? "error" : "warning")}: {Message}";
    }

    public sealed class HollowScript
    {
        public string SourceName;
        public readonly Dictionary<string, string> FileMetadata = new Dictionary<string, string>();
        public readonly List<DialogueSequence> Sequences = new List<DialogueSequence>();
        public readonly List<ScriptDiagnostic> Diagnostics = new List<ScriptDiagnostic>();

        public bool HasErrors
        {
            get
            {
                foreach (var d in Diagnostics) if (d.IsError) return true;
                return false;
            }
        }
    }
}
