using System;
using System.Collections.Generic;

namespace HollowBelow.Story.Domain
{
    public enum TerminalOpenResult
    {
        EnteredFolder,
        ShowDocument,
        ShowText,
        ActionExecuted,
        ActionAlreadyDone,
        ActionBlocked,
        StartDialogue,
        NotLoggedIn,
        InvalidIndex
    }

    /// <summary>Port for story state and puzzles so the session stays engine- and contract-free.</summary>
    public interface ITerminalWorld
    {
        bool Evaluate(string condition);
        bool IsPuzzleSolved(string puzzleId);
        /// <summary>True when the effect would not change anything (e.g. the flag is already set).</summary>
        bool IsEffectApplied(string effect);
        void ApplyEffect(string effect);
    }

    /// <summary>
    /// One use of a terminal: login, folder navigation, executing nodes (ADR-023). No UI; the Story overlay renders it.
    /// </summary>
    public sealed class TerminalSession
    {
        public const int MaxFailedAttemptsBeforeHint = 3;

        private readonly TerminalDefinition _definition;
        private readonly ITerminalWorld _world;
        private readonly Stack<TerminalNode> _path = new Stack<TerminalNode>();

        public TerminalSession(TerminalDefinition definition, ITerminalWorld world, bool alreadyLoggedIn)
        {
            _definition = definition ?? throw new ArgumentNullException(nameof(definition));
            _world = world ?? throw new ArgumentNullException(nameof(world));
            IsLoggedIn = alreadyLoggedIn || definition.Login == null;
        }

        public TerminalDefinition Definition => _definition;
        public bool IsLoggedIn { get; private set; }
        public int FailedAttempts { get; private set; }
        /// <summary>After three wrong passwords the overlay shows the hint line of the login (clue document stays in the world).</summary>
        public bool ShowHint => FailedAttempts >= MaxFailedAttemptsBeforeHint;
        public int Depth => _path.Count;

        /// <summary>Nodes of the current folder (root when depth is 0).</summary>
        public IReadOnlyList<TerminalNode> CurrentNodes => _path.Count == 0 ? (IReadOnlyList<TerminalNode>)_definition.Root : _path.Peek().Children;

        public bool TryLogin(string user, string password)
        {
            if (IsLoggedIn) return true;
            if (_definition.CheckLogin(user, password))
            {
                IsLoggedIn = true;
                return true;
            }
            FailedAttempts++;
            return false;
        }

        public bool Back()
        {
            if (_path.Count == 0) return false;
            _path.Pop();
            return true;
        }

        /// <summary>Opens the node at <paramref name="index"/> of the current folder. <paramref name="node"/> is the opened node.</summary>
        public TerminalOpenResult Open(int index, out TerminalNode node)
        {
            node = null;
            if (!IsLoggedIn) return TerminalOpenResult.NotLoggedIn;
            var nodes = CurrentNodes;
            if (index < 0 || index >= nodes.Count) return TerminalOpenResult.InvalidIndex;
            node = nodes[index];
            switch (node.Type)
            {
                case TerminalNodeType.Folder:
                    _path.Push(node);
                    return TerminalOpenResult.EnteredFolder;
                case TerminalNodeType.Document:
                    return TerminalOpenResult.ShowDocument;
                case TerminalNodeType.Text:
                    return TerminalOpenResult.ShowText;
                case TerminalNodeType.Dialogue:
                    return TerminalOpenResult.StartDialogue;
                default:
                    if (_world.IsEffectApplied(node.Effect)) return TerminalOpenResult.ActionAlreadyDone;
                    if (node.Requires.Length > 0 && !_world.Evaluate(node.Requires)) return TerminalOpenResult.ActionBlocked;
                    if (node.RequiresPuzzle.Length > 0 && !_world.IsPuzzleSolved(node.RequiresPuzzle)) return TerminalOpenResult.ActionBlocked;
                    _world.ApplyEffect(node.Effect);
                    return TerminalOpenResult.ActionExecuted;
            }
        }
    }

    /// <summary>ITerminalWorld over StoryState (puzzles via a delegate supplied by the runtime).</summary>
    public sealed class StoryTerminalWorld : ITerminalWorld
    {
        private readonly StoryState _state;
        private readonly Func<string, bool> _puzzleSolved;

        public StoryTerminalWorld(StoryState state, Func<string, bool> puzzleSolved)
        {
            _state = state ?? throw new ArgumentNullException(nameof(state));
            _puzzleSolved = puzzleSolved;
        }

        public bool Evaluate(string condition) => _state.Evaluate(condition);

        public bool IsPuzzleSolved(string puzzleId) => _puzzleSolved != null && _puzzleSolved(puzzleId);

        public bool IsEffectApplied(string effect)
        {
            if (!StoryState.TryParseEffect(effect, out string variable, out SetOperator op, out StoryValue value)) return false;
            // Counter increments are never "already applied"; assignments are when the value already matches.
            return op == SetOperator.Assign && _state.Compare(variable, CompareOperator.Equal, value);
        }

        public void ApplyEffect(string effect) => _state.ApplyEffect(effect);
    }
}
