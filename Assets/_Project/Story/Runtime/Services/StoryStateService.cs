using System;
using System.Collections.Generic;
using HollowBelow.Contracts.Story;
using HollowBelow.Core.Events;
using HollowBelow.Core.Logging;
using HollowBelow.Core.Save;
using HollowBelow.Core.Services;
using HollowBelow.Story.Domain;

namespace HollowBelow.Story
{
    /// <summary>
    /// <see cref="IStoryState"/> implementation: wraps the engine-free <see cref="StoryState"/>, saves it as section
    /// "story" through <see cref="ISaveService"/> and publishes <see cref="StoryFlagChanged"/> for every flag change
    /// (script SET, document effects, other systems, and differences after loading a save).
    /// Played sequences are tracked as flags "flag.played.&lt;name&gt;" ("seq.ch02_canteen" → "flag.played.ch02_canteen").
    /// Also owns the current chapter (<c>Contracts.Ids.ChapterIds</c>, saved in the same section under key "chapter") and
    /// publishes <see cref="ChapterChanged"/>.
    /// </summary>
    public sealed class StoryStateService : IStoryState, ISaveable, IInitializable, IDisposable
    {
        /// <summary>Prefix of the played-sequence flags.</summary>
        public const string PlayedFlagPrefix = "flag.played.";

        private const string SequencePrefix = "seq.";
        private const string ChapterKey = "chapter";

        private readonly IServiceRegistry _services;
        private readonly IEventBus _eventBus;
        private readonly Dictionary<string, string> _playedFlagCache = new Dictionary<string, string>(StringComparer.Ordinal);
        private readonly Dictionary<string, bool> _flagsBeforeRestore = new Dictionary<string, bool>(StringComparer.Ordinal);
        private readonly List<string> _changedBuffer = new List<string>();
        private ISaveService _saveService;
        private bool _restoring;
        private string _chapterId = string.Empty;

        public StoryStateService(IServiceRegistry services, IEventBus eventBus)
        {
            _services = services ?? throw new ArgumentNullException(nameof(services));
            _eventBus = eventBus ?? throw new ArgumentNullException(nameof(eventBus));
            State = new StoryState();
            State.FlagChanged += OnFlagChanged;
        }

        /// <summary>Domain state used by the dialogue runner (SET/IF) and the ending resolver.</summary>
        public StoryState State { get; }

        public string SaveKey => StoryState.SectionKey;

        public int SaveVersion => StoryState.CurrentVersion;

        /// <summary>Current chapter id ("chapter.*"), empty before the first chapter started.</summary>
        public string CurrentChapterId => _chapterId;

        public void Initialize()
        {
            if (_services.TryResolve(out _saveService))
            {
                _saveService.Register(this);
            }
            else
            {
                Log.Error(StoryLog.Channel, "ISaveService missing: story state will not be saved.");
            }
        }

        public void Dispose()
        {
            if (_saveService != null)
            {
                _saveService.Unregister(this);
                _saveService = null;
            }

            State.FlagChanged -= OnFlagChanged;
        }

        public bool GetFlag(string flagId)
        {
            if (!HollowScriptParser.IsId(flagId, "flag"))
            {
                Log.Error(StoryLog.Channel, "GetFlag: invalid flag id '" + flagId + "'.");
                return false;
            }

            return State.GetFlag(flagId);
        }

        public void SetFlag(string flagId, bool value)
        {
            if (!HollowScriptParser.IsId(flagId, "flag"))
            {
                Log.Error(StoryLog.Channel, "SetFlag: invalid flag id '" + flagId + "'.");
                return;
            }

            State.SetFlag(flagId, value);
        }

        public int GetCounter(string counterId)
        {
            if (!HollowScriptParser.IsId(counterId, "counter"))
            {
                Log.Error(StoryLog.Channel, "GetCounter: invalid counter id '" + counterId + "'.");
                return 0;
            }

            return State.GetCounter(counterId);
        }

        public void SetCounter(string counterId, int value)
        {
            if (!HollowScriptParser.IsId(counterId, "counter"))
            {
                Log.Error(StoryLog.Channel, "SetCounter: invalid counter id '" + counterId + "'.");
                return;
            }

            State.SetCounter(counterId, value);
        }

        /// <summary>
        /// Applies an effect such as "counter.orlik_tapes+=1" or "flag.read_osei_mail=true" (document "sets", log pickups).
        /// Returns false (and logs) for invalid effects.
        /// </summary>
        public bool TryApplyEffect(string effect, string context)
        {
            if (!StoryState.TryParseEffect(effect, out string variable, out SetOperator op, out StoryValue value))
            {
                Log.Error(StoryLog.Channel, "Invalid story effect '" + effect + "' (" + context + ").");
                return false;
            }

            State.Apply(variable, op, value);
            return true;
        }

        /// <summary>Flag id that marks <paramref name="sequenceId"/> as played; null for invalid ids. Cached (no allocation after the first call).</summary>
        public string GetPlayedFlag(string sequenceId)
        {
            if (string.IsNullOrEmpty(sequenceId))
            {
                return null;
            }

            if (_playedFlagCache.TryGetValue(sequenceId, out string flag))
            {
                return flag;
            }

            string name = sequenceId.StartsWith(SequencePrefix, StringComparison.Ordinal) ? sequenceId.Substring(SequencePrefix.Length) : sequenceId;
            flag = PlayedFlagPrefix + name;
            if (!HollowScriptParser.IsId(flag, "flag"))
            {
                Log.Error(StoryLog.Channel, "Sequence id '" + sequenceId + "' does not map to a valid played flag.");
                flag = null;
            }

            _playedFlagCache.Add(sequenceId, flag);
            return flag;
        }

        public bool HasPlayed(string sequenceId)
        {
            string flag = GetPlayedFlag(sequenceId);
            return flag != null && State.GetFlag(flag);
        }

        public void MarkPlayed(string sequenceId)
        {
            string flag = GetPlayedFlag(sequenceId);
            if (flag != null)
            {
                State.SetFlag(flag, true);
            }
        }

        /// <summary>
        /// Sets the current chapter and publishes <see cref="ChapterChanged"/> when it differs. Invalid ids are rejected.
        /// Normally driven by <see cref="StoryDirector"/> from the @chapter metadata of started sequences.
        /// </summary>
        public bool SetChapter(string chapterId)
        {
            if (!HollowScriptParser.IsId(chapterId, "chapter"))
            {
                Log.Error(StoryLog.Channel, "SetChapter: invalid chapter id '" + chapterId + "'.");
                return false;
            }

            if (string.Equals(_chapterId, chapterId, StringComparison.Ordinal))
            {
                return true;
            }

            string previous = _chapterId;
            _chapterId = chapterId;
            Log.Info(StoryLog.Channel, "Chapter " + chapterId + " started.");
            _eventBus.Publish(new ChapterChanged(previous, chapterId));
            return true;
        }

        public void Capture(ISaveWriter writer)
        {
            State.Capture(writer);
            if (_chapterId.Length > 0)
            {
                writer.WriteString(ChapterKey, _chapterId);
            }
        }

        /// <summary>Restores the domain state and publishes <see cref="StoryFlagChanged"/> for every flag that differs afterwards.</summary>
        public void Restore(ISaveReader reader)
        {
            _flagsBeforeRestore.Clear();
            foreach (KeyValuePair<string, bool> pair in State.Flags)
            {
                _flagsBeforeRestore[pair.Key] = pair.Value;
            }

            _restoring = true;
            try
            {
                State.Restore(reader);
            }
            finally
            {
                _restoring = false;
            }

            _changedBuffer.Clear();
            foreach (KeyValuePair<string, bool> pair in State.Flags)
            {
                bool before = _flagsBeforeRestore.TryGetValue(pair.Key, out bool b) && b;
                if (before != pair.Value)
                {
                    _changedBuffer.Add(pair.Key);
                }
            }

            foreach (KeyValuePair<string, bool> pair in _flagsBeforeRestore)
            {
                if (pair.Value && !State.Flags.ContainsKey(pair.Key))
                {
                    _changedBuffer.Add(pair.Key);
                }
            }

            for (int i = 0; i < _changedBuffer.Count; i++)
            {
                string key = _changedBuffer[i];
                _eventBus.Publish(new StoryFlagChanged(key, State.GetFlag(key)));
            }

            _changedBuffer.Clear();
            _flagsBeforeRestore.Clear();

            string chapter = string.Empty;
            if (reader != null && reader.Version > 0 && reader.TryGetString(ChapterKey, out string stored) && HollowScriptParser.IsId(stored, "chapter"))
            {
                chapter = stored;
            }

            if (!string.Equals(chapter, _chapterId, StringComparison.Ordinal))
            {
                string previous = _chapterId;
                _chapterId = chapter;
                _eventBus.Publish(new ChapterChanged(previous, chapter));
            }
        }

        private void OnFlagChanged(string flagId, bool value)
        {
            if (_restoring)
            {
                return; // Restore publishes the differences itself.
            }

            _eventBus.Publish(new StoryFlagChanged(flagId, value));
        }
    }
}
