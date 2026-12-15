using System.Collections.Generic;

namespace HollowBelow.Narrative.Core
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
        Choice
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

    public sealed class ChoiceOption
    {
        public string Id;
        public string Text;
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
        public string LineId;
        public string Direction;
        public string Text;

        // Wait
        public float Seconds;

        // Sfx / Music / Event: identifier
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
        public bool Interruptible => !string.Equals(Get("interruptible"), "false", System.StringComparison.OrdinalIgnoreCase);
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
