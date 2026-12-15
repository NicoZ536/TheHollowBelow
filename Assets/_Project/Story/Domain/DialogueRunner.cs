using System;
using System.Collections.Generic;

namespace HollowBelow.Story.Domain
{
    public enum DialogueActionType
    {
        Line,
        Wait,
        Sfx,
        Music,
        Event,
        Choice,
        Beat,
        Autosave,
        Stress,
        Distort,
        End
    }

    public struct DialogueAction
    {
        public DialogueActionType Type;
        public ScriptCommand Command;
        public DialogueSequence Sequence;

        public IReadOnlyList<ChoiceOption> Options => Command?.Options;
    }

    /// <summary>
    /// Executes .hollow sequences. Logic commands (SET, IF, GOTO) are handled internally; presentable actions
    /// (lines, waits, sounds, music, events, choices) are returned to the runtime player one by one.
    /// Engine independent: the Unity DialoguePlayer drives it.
    /// </summary>
    public sealed class DialogueRunner
    {
        public const int MaxInternalSteps = 1000;

        private readonly ScriptLibrary _library;
        private readonly StoryState _state;
        private DialogueSequence _sequence;
        private int _index;
        private ScriptCommand _pendingChoice;
        private readonly List<string> _visited = new List<string>();

        public DialogueRunner(ScriptLibrary library, StoryState state)
        {
            _library = library ?? throw new ArgumentNullException(nameof(library));
            _state = state ?? throw new ArgumentNullException(nameof(state));
        }

        public bool IsRunning => _sequence != null;
        public bool IsAwaitingChoice => _pendingChoice != null;
        public DialogueSequence CurrentSequence => _sequence;
        /// <summary>Sequence ids entered since Start (for debugging and tests).</summary>
        public IReadOnlyList<string> Visited => _visited;

        /// <summary>Raised whenever a sequence is entered (including via GOTO/choices).</summary>
        public event Action<DialogueSequence> SequenceEntered;

        public void Start(string sequenceId)
        {
            _visited.Clear();
            _pendingChoice = null;
            Enter(sequenceId);
        }

        public void Stop()
        {
            _sequence = null;
            _pendingChoice = null;
        }

        /// <summary>Returns the next presentable action. Returns End when the conversation is over.</summary>
        public DialogueAction Next()
        {
            if (_pendingChoice != null) throw new InvalidOperationException("A choice is pending. Call Choose() first.");

            for (int steps = 0; steps < MaxInternalSteps; steps++)
            {
                if (_sequence == null) return new DialogueAction { Type = DialogueActionType.End };
                if (_index >= _sequence.Commands.Count)
                {
                    var finished = _sequence;
                    _sequence = null;
                    return new DialogueAction { Type = DialogueActionType.End, Sequence = finished };
                }

                var cmd = _sequence.Commands[_index++];
                switch (cmd.Type)
                {
                    case ScriptCommandType.Set:
                        _state.Apply(cmd.Variable, cmd.SetOp, cmd.Value);
                        break;
                    case ScriptCommandType.IfGoto:
                        if (_state.Compare(cmd.Variable, cmd.CompareOp, cmd.Value)) Enter(cmd.TargetSequence);
                        break;
                    case ScriptCommandType.Goto:
                        Enter(cmd.TargetSequence);
                        break;
                    case ScriptCommandType.Choice:
                        _pendingChoice = cmd;
                        return new DialogueAction { Type = DialogueActionType.Choice, Command = cmd, Sequence = _sequence };
                    default:
                        return new DialogueAction { Type = Map(cmd.Type), Command = cmd, Sequence = _sequence };
                }
            }
            throw new InvalidOperationException($"Dialogue exceeded {MaxInternalSteps} logic steps without output (endless GOTO loop?). Path: {string.Join(" > ", _visited)}");
        }

        public void Choose(string choiceId)
        {
            if (_pendingChoice == null) throw new InvalidOperationException("No choice pending.");
            foreach (var option in _pendingChoice.Options)
            {
                if (option.Id != choiceId) continue;
                _pendingChoice = null;
                Enter(option.TargetSequence);
                return;
            }
            throw new ArgumentException($"Choice '{choiceId}' is not an option of the pending choice.", nameof(choiceId));
        }

        /// <summary>Called when a timed choice expires. Falls back to the first option without default.</summary>
        public void ChooseDefault()
        {
            if (_pendingChoice == null) throw new InvalidOperationException("No choice pending.");
            string id = string.IsNullOrEmpty(_pendingChoice.ChoiceDefault) ? _pendingChoice.Options[0].Id : _pendingChoice.ChoiceDefault;
            Choose(id);
        }

        private void Enter(string sequenceId)
        {
            if (!_library.TryGetSequence(sequenceId, out var seq))
                throw new KeyNotFoundException($"Dialogue sequence '{sequenceId}' not found.");
            _sequence = seq;
            _index = 0;
            _visited.Add(seq.Id);
            SequenceEntered?.Invoke(seq);
        }

        private static DialogueActionType Map(ScriptCommandType type)
        {
            switch (type)
            {
                case ScriptCommandType.Line: return DialogueActionType.Line;
                case ScriptCommandType.Wait: return DialogueActionType.Wait;
                case ScriptCommandType.Sfx: return DialogueActionType.Sfx;
                case ScriptCommandType.Music: return DialogueActionType.Music;
                case ScriptCommandType.Beat: return DialogueActionType.Beat;
                case ScriptCommandType.Autosave: return DialogueActionType.Autosave;
                case ScriptCommandType.Stress: return DialogueActionType.Stress;
                case ScriptCommandType.Distort: return DialogueActionType.Distort;
                default: return DialogueActionType.Event;
            }
        }
    }
}
