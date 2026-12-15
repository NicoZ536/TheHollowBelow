using System;
using System.Collections.Generic;
using HollowBelow.Contracts.Coupling;
using HollowBelow.Contracts.Ids;
using HollowBelow.Contracts.Interaction;
using HollowBelow.Contracts.Puzzles;
using HollowBelow.Contracts.Story;
using HollowBelow.Core.Events;
using HollowBelow.Core.Ids;
using HollowBelow.Core.Logging;
using HollowBelow.Core.Services;
using HollowBelow.Story.Domain;
using UnityEngine;

namespace HollowBelow.Story
{
    /// <summary>
    /// Entry point of the story runtime for other components:
    /// <list type="bullet">
    /// <item><see cref="StoryTriggerActivated"/> starts every sequence whose <c>@trigger</c> equals the trigger id,
    /// <see cref="PuzzleSolved"/> every sequence whose <c>@on_puzzle</c> equals the puzzle id – once per save game
    /// (played flag "flag.played.&lt;name&gt;") unless the sequence has <c>@repeat true</c>.</item>
    /// <item>A successful <see cref="InteractionPerformed"/> starts every sequence whose <c>@on_interact</c> equals the
    /// interactable id; <see cref="StoryFlagChanged"/> to true every sequence whose <c>@on_flag</c> equals the flag.</item>
    /// <item><c>@requires &lt;condition&gt;</c> (e.g. "counter.orlik_tapes&gt;=3") gates these automatic starts and
    /// <see cref="PlayOnce"/>; direct <see cref="Play"/> calls are not gated.</item>
    /// <item><see cref="Play"/>, <see cref="PlayOnce"/>, <see cref="PlayFromPool"/> (barks, <c>@pool</c>) for other components.</item>
    /// <item>Documents and recordings opened by gameplay-ai (<see cref="ContentViewRequested"/>): reader view or log sequence;
    /// first-time effects once per save via flag.read.* / flag.heard.* (the journal itself belongs to gameplay-ai, §5.6).</item>
    /// <item>Chapters: a started sequence whose script has <c>@chapter CHnn</c> advances the current chapter
    /// (forward only) → <see cref="ChapterChanged"/> via <see cref="StoryStateService.SetChapter"/>.</item>
    /// </list>
    /// Registered as concrete type; MonoBehaviours resolve it once via <c>Game.Services</c>.
    /// </summary>
    public sealed class StoryDirector : IInitializable, IDisposable
    {
        private readonly IServiceRegistry _services;
        private readonly IEventBus _eventBus;
        private readonly Dictionary<string, List<DialogueSequence>> _byTrigger = new Dictionary<string, List<DialogueSequence>>(StringComparer.Ordinal);
        private readonly Dictionary<string, List<DialogueSequence>> _byPuzzle = new Dictionary<string, List<DialogueSequence>>(StringComparer.Ordinal);
        private readonly Dictionary<string, List<DialogueSequence>> _byPool = new Dictionary<string, List<DialogueSequence>>(StringComparer.Ordinal);
        private readonly Dictionary<string, List<DialogueSequence>> _byFlag = new Dictionary<string, List<DialogueSequence>>(StringComparer.Ordinal);
        private readonly Dictionary<string, List<DialogueSequence>> _byInteract = new Dictionary<string, List<DialogueSequence>>(StringComparer.Ordinal);
        private readonly Dictionary<string, string> _lastFromPool = new Dictionary<string, string>(StringComparer.Ordinal);
        private readonly Dictionary<string, string> _chapterBySequence = new Dictionary<string, string>(StringComparer.Ordinal);
        private readonly List<IDisposable> _subscriptions = new List<IDisposable>(8);
        private readonly System.Random _random = new System.Random();
        private StoryContentService _content;
        private StoryStateService _state;
        private SequencePlayer _player;

        public StoryDirector(IServiceRegistry services, IEventBus eventBus)
        {
            _services = services ?? throw new ArgumentNullException(nameof(services));
            _eventBus = eventBus ?? throw new ArgumentNullException(nameof(eventBus));
        }

        /// <summary>Number of distinct trigger ids that start at least one sequence.</summary>
        public int TriggerCount => _byTrigger.Count;

        public void Initialize()
        {
            _services.TryResolve(out _content);
            _services.TryResolve(out _state);
            _services.TryResolve(out _player);
            if (_content == null || _state == null || _player == null)
            {
                Log.Error(StoryLog.Channel, "StoryDirector: story services missing (installer order?).");
            }

            BuildMaps();
            _subscriptions.Add(_eventBus.Subscribe<StoryTriggerActivated>(OnTriggerActivated));
            _subscriptions.Add(_eventBus.Subscribe<PuzzleSolved>(OnPuzzleSolved));
            _subscriptions.Add(_eventBus.Subscribe<StorySequenceStarted>(OnSequenceStarted));
            _subscriptions.Add(_eventBus.Subscribe<StoryFlagChanged>(OnFlagChanged));
            _subscriptions.Add(_eventBus.Subscribe<ChapterChanged>(OnChapterChanged));
            _subscriptions.Add(_eventBus.Subscribe<CreatureBarkRequested>(OnCreatureBark));
            _subscriptions.Add(_eventBus.Subscribe<ContentViewRequested>(OnContentViewRequested));
            _subscriptions.Add(_eventBus.Subscribe<InteractionPerformed>(OnInteractionPerformed));
        }

        // @on_interact: only successful interactions start story (a blocked door does not play its "opened" line).
        private void OnInteractionPerformed(InteractionPerformed evt)
        {
            if (evt.Result == InteractionResult.Success && evt.InteractableId.Length > 0) StartAll(_byInteract, evt.InteractableId);
        }

        // @on_flag: start sequences when a flag becomes true (e.g. reconstruction complete).
        private void OnFlagChanged(StoryFlagChanged evt)
        {
            if (evt.Value) StartAll(_byFlag, evt.FlagId);
        }

        // ADR-021: story sets the coupling floor per chapter; the authoritative value stays with gameplay-ai.
        private void OnChapterChanged(ChapterChanged evt)
        {
            if (_services.TryResolve(out ICouplingState coupling)) coupling.SetStoryFloor(ChapterCouplingFloors.For(evt.ChapterId));
        }

        private void OnCreatureBark(CreatureBarkRequested evt) => PlayFromPool(evt.Pool, evt.Follow);

        public void Dispose()
        {
            for (int i = 0; i < _subscriptions.Count; i++)
            {
                _subscriptions[i].Dispose();
            }

            _subscriptions.Clear();
        }

        /// <summary>Plays (or queues) a sequence regardless of its played flag. See <see cref="SequencePlayer.Request"/>.</summary>
        /// <param name="anchor">Optional source transform for world/creature lines and SFX.</param>
        public bool Play(string sequenceId, Transform anchor = null)
        {
            if (_player == null)
            {
                Log.Error(StoryLog.Channel, "Play('" + sequenceId + "'): SequencePlayer missing.");
                return false;
            }

            return _player.Request(sequenceId, anchor);
        }

        /// <summary>
        /// Plays the sequence unless it already played in this save game (ignored for <c>@repeat true</c>) or is
        /// already playing/queued.
        /// </summary>
        public bool PlayOnce(string sequenceId, Transform anchor = null)
        {
            if (_content == null || !_content.TryGetSequence(sequenceId, out DialogueSequence sequence))
            {
                Log.Error(StoryLog.Channel, "PlayOnce: unknown sequence '" + sequenceId + "'.");
                return false;
            }

            if (!IsRepeatable(sequence) && _state != null && _state.HasPlayed(sequenceId))
            {
                return false;
            }

            if (_player != null && _player.IsActiveOrQueued(sequenceId))
            {
                return false;
            }

            if (!RequirementsMet(sequence))
            {
                return false;
            }

            return Play(sequenceId, anchor);
        }

        /// <summary>
        /// Plays a random sequence of a bark pool (<c>@pool &lt;name&gt;</c>), avoiding the one played last from that pool.
        /// Pool sequences ignore played flags. Returns false for unknown pools or when the player drops the request.
        /// </summary>
        public bool PlayFromPool(string poolName, Transform anchor = null)
        {
            if (poolName == null || !_byPool.TryGetValue(poolName, out List<DialogueSequence> pool) || pool.Count == 0)
            {
                Log.Warning(StoryLog.Channel, "Unknown or empty bark pool '" + poolName + "'.");
                return false;
            }

            _lastFromPool.TryGetValue(poolName, out string last);
            int index = _random.Next(pool.Count);
            if (pool.Count > 1 && string.Equals(pool[index].Id, last, StringComparison.Ordinal))
            {
                index = (index + 1 + _random.Next(pool.Count - 1)) % pool.Count;
            }

            string id = pool[index].Id;
            if (!Play(id, anchor))
            {
                return false;
            }

            _lastFromPool[poolName] = id;
            return true;
        }

        public bool HasPlayed(string sequenceId) => _state != null && _state.HasPlayed(sequenceId);

        /// <summary>
        /// Opens a document: applies its "sets" effects on the first read only (flag.read.&lt;name&gt;) and asks the overlay to show it
        /// (<see cref="DocumentOpenRequested"/>). Returns false for unknown documents.
        /// </summary>
        public bool ReadDocument(string documentId)
        {
            if (_content == null || !_content.TryGetDocument(documentId, out NarrativeDocument document))
            {
                Log.Error(StoryLog.Channel, "Unknown document '" + documentId + "'.");
                return false;
            }

            if (_state != null)
            {
                string flag = ContentRouting.FirstReadFlag(document.Id);
                if (!_state.GetFlag(flag))
                {
                    _state.SetFlag(flag, true);
                    for (int i = 0; i < document.Effects.Count; i++)
                    {
                        _state.TryApplyEffect(document.Effects[i], document.Id);
                    }
                }
            }

            _eventBus.Publish(new DocumentOpenRequested(document.Id));
            return true;
        }

        /// <summary>
        /// Plays a recording (log sequence). Its <c>@first_effect</c> (e.g. "counter.orlik_tapes+=1") is applied only the first time
        /// it is heard (flag.heard.&lt;name&gt;). Replays are allowed.
        /// </summary>
        public bool PlayRecording(string sequenceId, Transform anchor = null)
        {
            if (_content == null || !_content.TryGetSequence(sequenceId, out DialogueSequence sequence))
            {
                Log.Error(StoryLog.Channel, "Unknown recording sequence '" + sequenceId + "'.");
                return false;
            }

            if (!Play(sequenceId, anchor))
            {
                return false;
            }

            if (_state != null)
            {
                string flag = ContentRouting.FirstHeardFlag(sequenceId);
                if (!_state.GetFlag(flag))
                {
                    _state.SetFlag(flag, true);
                    string effect = sequence.Get("first_effect");
                    if (!string.IsNullOrEmpty(effect)) _state.TryApplyEffect(effect, sequenceId);
                }
            }

            return true;
        }

        private void OnContentViewRequested(ContentViewRequested evt)
        {
            if (evt.Kind == ContentKind.Document)
            {
                ReadDocument(evt.ContentId);
                return;
            }

            if (ContentRouting.TryMapRecording(evt.ContentId, out string sequenceId)) PlayRecording(sequenceId);
            else Log.Error(StoryLog.Channel, "ContentViewRequested: '" + evt.ContentId + "' is not a recording id (vo.*).");
        }

        /// <summary>Sequences started by a trigger id (read-only; for debug tools and tests).</summary>
        public IReadOnlyList<DialogueSequence> GetSequencesForTrigger(string triggerId) => Lookup(_byTrigger, triggerId);

        /// <summary>Sequences started by a solved puzzle (read-only).</summary>
        public IReadOnlyList<DialogueSequence> GetSequencesForPuzzle(string puzzleId) => Lookup(_byPuzzle, puzzleId);

        /// <summary>Sequences of a bark pool (read-only).</summary>
        public IReadOnlyList<DialogueSequence> GetPool(string poolName) => Lookup(_byPool, poolName);

        /// <summary>Maps "@chapter CH03" to "chapter.ch03_quiet_rooms" (prefix match against <see cref="ChapterIds.All"/>); null if none.</summary>
        public static string MapChapter(string chapterMetadata)
        {
            if (string.IsNullOrEmpty(chapterMetadata))
            {
                return null;
            }

            string prefix = "chapter." + chapterMetadata.Trim().ToLowerInvariant() + "_";
            IReadOnlyList<string> all = ChapterIds.All;
            for (int i = 0; i < all.Count; i++)
            {
                if (all[i].StartsWith(prefix, StringComparison.Ordinal))
                {
                    return all[i];
                }
            }

            return null;
        }

        /// <summary>
        /// Evaluates <c>@requires</c> against the story state. Invalid conditions are reported and block the start (fail closed:
        /// a broken gate must not leak a late-game line early); the content validator rejects them at build time.
        /// </summary>
        public bool RequirementsMet(DialogueSequence sequence)
        {
            string condition = sequence?.Get("requires");
            if (string.IsNullOrWhiteSpace(condition))
            {
                return true;
            }

            if (_state == null)
            {
                return false;
            }

            try
            {
                return _state.State.Evaluate(condition);
            }
            catch (FormatException exception)
            {
                Log.Error(StoryLog.Channel, sequence.SourceName + ":" + sequence.SourceLine + ": @requires: " + exception.Message);
                return false;
            }
        }

        /// <summary>Sequences started by a successful interaction (read-only).</summary>
        public IReadOnlyList<DialogueSequence> GetSequencesForInteractable(string interactableId) => Lookup(_byInteract, interactableId);

        private static bool IsRepeatable(DialogueSequence sequence) =>
            string.Equals(sequence.Get("repeat"), "true", StringComparison.Ordinal);

        private static IReadOnlyList<DialogueSequence> Lookup(Dictionary<string, List<DialogueSequence>> map, string key)
        {
            if (key != null && map.TryGetValue(key, out List<DialogueSequence> list))
            {
                return list;
            }

            return Array.Empty<DialogueSequence>();
        }

        private void BuildMaps()
        {
            _byTrigger.Clear();
            _byPuzzle.Clear();
            _byPool.Clear();
            _byFlag.Clear();
            _byInteract.Clear();
            _chapterBySequence.Clear();
            if (_content == null)
            {
                return;
            }

            ScriptLibrary library = _content.Database.Library;
            IReadOnlyList<HollowScript> scripts = library.Scripts;
            for (int s = 0; s < scripts.Count; s++)
            {
                HollowScript script = scripts[s];
                script.FileMetadata.TryGetValue("chapter", out string chapterMeta);
                string chapterId = MapChapter(chapterMeta);
                List<DialogueSequence> sequences = script.Sequences;
                for (int i = 0; i < sequences.Count; i++)
                {
                    DialogueSequence sequence = sequences[i];

                    // Skip duplicates rejected by the library (keep the registered instance only).
                    if (!library.TryGetSequence(sequence.Id, out DialogueSequence registered) || !ReferenceEquals(registered, sequence))
                    {
                        continue;
                    }

                    if (chapterId != null)
                    {
                        _chapterBySequence[sequence.Id] = chapterId;
                    }

                    AddMapped(_byTrigger, sequence, "trigger", "trigger");
                    AddMapped(_byPuzzle, sequence, "on_puzzle", "puzzle");
                    AddMapped(_byPool, sequence, "pool", null);
                    AddMapped(_byFlag, sequence, "on_flag", "flag");
                    AddMapped(_byInteract, sequence, "on_interact", string.Empty);
                }
            }
        }

        private static void AddMapped(Dictionary<string, List<DialogueSequence>> map, DialogueSequence sequence, string metadataKey, string requiredCategory)
        {
            string key = sequence.Get(metadataKey);
            if (string.IsNullOrEmpty(key))
            {
                return;
            }

            // requiredCategory: null = snake_case name, "" = any stable id (interactables belong to gameplay-ai/world), else category.
            bool valid = requiredCategory == null ? HollowScriptParser.IsKey(key)
                : requiredCategory.Length == 0 ? StableIds.IsValid(key)
                : HollowScriptParser.IsId(key, requiredCategory);
            if (!valid)
            {
                Log.Error(StoryLog.Channel, sequence.SourceName + ":" + sequence.SourceLine + ": @" + metadataKey + " '" + key + "' is invalid" +
                    (requiredCategory == null ? " (snake_case name expected)."
                        : requiredCategory.Length == 0 ? " (stable id expected)."
                        : " (" + requiredCategory + ".* id expected)."));
                return;
            }

            if (!map.TryGetValue(key, out List<DialogueSequence> list))
            {
                list = new List<DialogueSequence>(1);
                map.Add(key, list);
            }

            list.Add(sequence);
        }

        private void OnTriggerActivated(StoryTriggerActivated evt)
        {
            StartAll(_byTrigger, evt.TriggerId);
        }

        private void OnPuzzleSolved(PuzzleSolved evt)
        {
            StartAll(_byPuzzle, evt.PuzzleId);
        }

        private void StartAll(Dictionary<string, List<DialogueSequence>> map, string key)
        {
            if (!map.TryGetValue(key, out List<DialogueSequence> list))
            {
                return;
            }

            for (int i = 0; i < list.Count; i++)
            {
                PlayOnce(list[i].Id);
            }
        }

        private void OnSequenceStarted(StorySequenceStarted evt)
        {
            if (_state == null || !_chapterBySequence.TryGetValue(evt.SequenceId, out string chapterId))
            {
                return;
            }

            // Chapters only advance: replaying an older log must not move the story back.
            int next = IndexOfChapter(chapterId);
            int current = IndexOfChapter(_state.CurrentChapterId);
            if (next > current)
            {
                _state.SetChapter(chapterId);
            }
        }

        private static int IndexOfChapter(string chapterId)
        {
            if (string.IsNullOrEmpty(chapterId))
            {
                return -1;
            }

            IReadOnlyList<string> all = ChapterIds.All;
            for (int i = 0; i < all.Count; i++)
            {
                if (string.Equals(all[i], chapterId, StringComparison.Ordinal))
                {
                    return i;
                }
            }

            return -1;
        }
    }
}
