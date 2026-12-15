using System;
using System.Collections.Generic;
using HollowBelow.Contracts.Story;
using HollowBelow.Contracts.World;
using HollowBelow.Core.Events;
using HollowBelow.Core.Ids;
using HollowBelow.Core.Save;
using HollowBelow.Gameplay.Documents;
using HollowBelow.Gameplay.Doors;

namespace HollowBelow.Gameplay.Puzzles
{
    public enum PuzzleState
    {
        Unsolved = 0,
        Solved = 1
    }

    public readonly struct PuzzleSolved
    {
        public PuzzleSolved(string puzzleId)
        {
            PuzzleId = puzzleId ?? string.Empty;
        }

        public string PuzzleId { get; }
    }

    /// <summary>Feedback from a puzzle step: sound semantics + gameplay noise (overloads and alarms attract creatures).</summary>
    public readonly struct PuzzleFeedback
    {
        public PuzzleFeedback(bool accepted, string cue, float noiseRadius = 0f, string messageKey = null)
        {
            Accepted = accepted;
            Cue = cue ?? string.Empty;
            NoiseRadius = noiseRadius;
            MessageKey = messageKey ?? string.Empty;
        }

        public bool Accepted { get; }

        /// <summary>Semantic audio cue suffix ("beep", "error", "spark", "clunk", "solved").</summary>
        public string Cue { get; }

        public float NoiseRadius { get; }

        /// <summary>Optional localization key for a short on-screen hint ("puzzle.hint.missing_fuse").</summary>
        public string MessageKey { get; }

        public static PuzzleFeedback Rejected(string cue, string messageKey = null, float noise = 0f) => new PuzzleFeedback(false, cue, noise, messageKey);
    }

    /// <summary>What happens in the world when a puzzle is solved. Authored as data on the puzzle component.</summary>
    [Serializable]
    public sealed class PuzzleOutcome
    {
        public List<string> PowerGridsOn = new List<string>();
        public List<string> PowerGridsOff = new List<string>();
        public List<string> UnlockOpenables = new List<string>();
        public List<string> OpenOpenables = new List<string>();
        public List<string> StoryFlags = new List<string>();
        public List<string> KnowledgeIds = new List<string>();
        public List<string> StoryTriggers = new List<string>();
    }

    /// <summary>World access puzzles use to apply their outcome. Missing services are skipped (logged by the engine).</summary>
    public sealed class PuzzleEffectContext
    {
        public PuzzleEffectContext(IEventBus eventBus, IPowerGridService power, IOpenableRegistry openables, IStoryState story, IKnowledgeLog knowledge)
        {
            EventBus = eventBus;
            Power = power;
            Openables = openables;
            Story = story;
            Knowledge = knowledge;
        }

        public IEventBus EventBus { get; }

        public IPowerGridService Power { get; }

        public IOpenableRegistry Openables { get; }

        public IStoryState Story { get; }

        public IKnowledgeLog Knowledge { get; }

        public void Apply(PuzzleOutcome outcome)
        {
            if (outcome == null)
            {
                return;
            }

            foreach (string grid in outcome.PowerGridsOn)
            {
                Power?.SetPowered(grid, true);
            }

            foreach (string grid in outcome.PowerGridsOff)
            {
                Power?.SetPowered(grid, false);
            }

            foreach (string id in outcome.UnlockOpenables)
            {
                if (Openables != null && Openables.TryGet(id, out OpenableModel o))
                {
                    o.Unlock();
                }
            }

            foreach (string id in outcome.OpenOpenables)
            {
                if (Openables != null && Openables.TryGet(id, out OpenableModel o))
                {
                    o.Unlock();
                    o.ScriptSet(true, false);
                }
            }

            foreach (string flag in outcome.StoryFlags)
            {
                Story?.SetFlag(flag, true);
            }

            foreach (string info in outcome.KnowledgeIds)
            {
                Knowledge?.Unlock(info);
            }

            foreach (string trigger in outcome.StoryTriggers)
            {
                EventBus?.Publish(new StoryTriggerActivated(trigger));
            }
        }
    }

    /// <summary>
    /// Base for all puzzles: identity, solved state, outcome application and persistence.
    /// Puzzles are deterministic state machines without engine dependencies; interactables call into them.
    /// </summary>
    public abstract class PuzzleBase : ISaveable
    {
        protected PuzzleBase(string id, PuzzleOutcome outcome)
        {
            Id = StableIds.Require(id, nameof(id));
            Outcome = outcome ?? new PuzzleOutcome();
        }

        public string Id { get; }

        public PuzzleOutcome Outcome { get; }

        public PuzzleState State { get; private set; }

        public bool IsSolved => State == PuzzleState.Solved;

        /// <summary>Set by the registry; used to apply outcomes when solved.</summary>
        public PuzzleEffectContext Effects { get; set; }

        public string SaveKey => "puzzle." + Id;

        public virtual int SaveVersion => 1;

        public event Action<PuzzleBase> Solved;

        public void Capture(ISaveWriter writer)
        {
            writer.WriteBool("solved", IsSolved);
            CaptureState(writer);
        }

        public void Restore(ISaveReader reader)
        {
            if (reader.Version == 0)
            {
                return;
            }

            // Restoring a solved puzzle does not re-apply outcomes: their results are saved by their owners.
            State = reader.GetBool("solved", false) ? PuzzleState.Solved : PuzzleState.Unsolved;
            RestoreState(reader);
        }

        /// <summary>Marks solved, applies the outcome once and notifies listeners.</summary>
        protected void MarkSolved()
        {
            if (IsSolved)
            {
                return;
            }

            State = PuzzleState.Solved;
            Effects?.Apply(Outcome);
            Effects?.EventBus?.Publish(new PuzzleSolved(Id));
            Solved?.Invoke(this);
        }

        protected abstract void CaptureState(ISaveWriter writer);

        protected abstract void RestoreState(ISaveReader reader);
    }

    public interface IPuzzleRegistry
    {
        bool TryGet(string puzzleId, out PuzzleBase puzzle);

        bool IsSolved(string puzzleId);
    }

    public sealed class PuzzleRegistry : IPuzzleRegistry
    {
        private readonly Dictionary<string, PuzzleBase> _puzzles = new Dictionary<string, PuzzleBase>(StringComparer.Ordinal);
        private readonly PuzzleEffectContext _effects;

        public PuzzleRegistry(PuzzleEffectContext effects)
        {
            _effects = effects;
        }

        public void Register(PuzzleBase puzzle)
        {
            if (puzzle == null)
            {
                return;
            }

            puzzle.Effects = _effects;
            _puzzles[puzzle.Id] = puzzle;
        }

        public void Unregister(PuzzleBase puzzle)
        {
            if (puzzle != null && _puzzles.TryGetValue(puzzle.Id, out PuzzleBase current) && ReferenceEquals(current, puzzle))
            {
                _puzzles.Remove(puzzle.Id);
            }
        }

        public bool TryGet(string puzzleId, out PuzzleBase puzzle)
        {
            if (puzzleId == null)
            {
                puzzle = null;
                return false;
            }

            return _puzzles.TryGetValue(puzzleId, out puzzle);
        }

        public bool IsSolved(string puzzleId) => TryGet(puzzleId, out PuzzleBase p) && p.IsSolved;
    }
}
