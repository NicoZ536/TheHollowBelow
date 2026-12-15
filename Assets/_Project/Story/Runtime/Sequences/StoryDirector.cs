using System;
using System.Collections.Generic;
using HollowBelow.Contracts.Story;
using HollowBelow.Core.Events;
using HollowBelow.Core.Logging;
using HollowBelow.Core.Services;
using HollowBelow.Story.Domain;
using UnityEngine;

namespace HollowBelow.Story
{
    /// <summary>
    /// Entry point of the story runtime for other components:
    /// maps <see cref="StoryTriggerActivated"/> (world trigger volumes) to every sequence whose <c>@trigger</c> equals the
    /// trigger id and that has not played yet (played flag "flag.played.&lt;name&gt;"); plays sequences on request;
    /// opens documents and audio logs (archive + first-time effects). Registered as concrete type; MonoBehaviours
    /// resolve it once via <c>Game.Services</c>.
    /// </summary>
    public sealed class StoryDirector : IInitializable, IDisposable
    {
        private readonly IServiceRegistry _services;
        private readonly IEventBus _eventBus;
        private readonly Dictionary<string, List<DialogueSequence>> _byTrigger = new Dictionary<string, List<DialogueSequence>>(StringComparer.Ordinal);
        private StoryContentService _content;
        private StoryStateService _state;
        private SequencePlayer _player;
        private DocumentArchive _archive;
        private IDisposable _triggerSubscription;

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
            _services.TryResolve(out _archive);
            if (_content == null || _state == null || _player == null || _archive == null)
            {
                Log.Error(StoryLog.Channel, "StoryDirector: story services missing (installer order?).");
            }

            BuildTriggerMap();
            _triggerSubscription = _eventBus.Subscribe<StoryTriggerActivated>(OnTriggerActivated);
        }

        public void Dispose()
        {
            _triggerSubscription?.Dispose();
            _triggerSubscription = null;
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

        /// <summary>Plays the sequence only if it has not played before and is not already playing/queued.</summary>
        public bool PlayOnce(string sequenceId, Transform anchor = null)
        {
            if (_state != null && _state.HasPlayed(sequenceId))
            {
                return false;
            }

            if (_player != null && _player.IsActiveOrQueued(sequenceId))
            {
                return false;
            }

            return Play(sequenceId, anchor);
        }

        public bool HasPlayed(string sequenceId) => _state != null && _state.HasPlayed(sequenceId);

        /// <summary>
        /// Opens a document: adds it to the archive, applies its "sets" effects on the first read only, and asks the
        /// overlay to show it (<see cref="DocumentOpenRequested"/>). Returns false for unknown documents.
        /// </summary>
        public bool ReadDocument(string documentId)
        {
            if (_content == null || !_content.TryGetDocument(documentId, out NarrativeDocument document))
            {
                Log.Error(StoryLog.Channel, "Unknown document '" + documentId + "'.");
                return false;
            }

            bool firstRead = _archive != null && _archive.MarkRead(document.Id);
            if (firstRead && _state != null)
            {
                for (int i = 0; i < document.Effects.Count; i++)
                {
                    _state.TryApplyEffect(document.Effects[i], document.Id);
                }
            }

            _eventBus.Publish(new DocumentOpenRequested(document.Id));
            return true;
        }

        /// <summary>
        /// Plays an audio log sequence and archives it. <paramref name="firstTimeEffect"/> (e.g. "counter.orlik_tapes+=1")
        /// is applied only the first time the log is heard. Replays are allowed.
        /// </summary>
        public bool PlayAudioLog(string sequenceId, string firstTimeEffect, Transform anchor = null)
        {
            if (_content == null || !_content.TryGetSequence(sequenceId, out _))
            {
                Log.Error(StoryLog.Channel, "Unknown audio log sequence '" + sequenceId + "'.");
                return false;
            }

            if (!Play(sequenceId, anchor))
            {
                return false;
            }

            bool firstTime = _archive != null && _archive.MarkHeard(sequenceId);
            if (firstTime && !string.IsNullOrEmpty(firstTimeEffect) && _state != null)
            {
                _state.TryApplyEffect(firstTimeEffect, sequenceId);
            }

            return true;
        }

        /// <summary>Sequences started by a trigger id (read-only; for debug tools and tests).</summary>
        public IReadOnlyList<DialogueSequence> GetSequencesForTrigger(string triggerId)
        {
            return triggerId != null && _byTrigger.TryGetValue(triggerId, out List<DialogueSequence> list) ? list : (IReadOnlyList<DialogueSequence>)Array.Empty<DialogueSequence>();
        }

        private void BuildTriggerMap()
        {
            _byTrigger.Clear();
            if (_content == null)
            {
                return;
            }

            ScriptLibrary library = _content.Database.Library;
            IReadOnlyList<HollowScript> scripts = library.Scripts;
            for (int s = 0; s < scripts.Count; s++)
            {
                List<DialogueSequence> sequences = scripts[s].Sequences;
                for (int i = 0; i < sequences.Count; i++)
                {
                    DialogueSequence sequence = sequences[i];
                    string trigger = sequence.Trigger;
                    if (string.IsNullOrEmpty(trigger))
                    {
                        continue;
                    }

                    // Skip duplicates rejected by the library (keep the registered instance only).
                    if (!library.TryGetSequence(sequence.Id, out DialogueSequence registered) || !ReferenceEquals(registered, sequence))
                    {
                        continue;
                    }

                    if (!HollowScriptParser.IsId(trigger, "trigger"))
                    {
                        Log.Error(StoryLog.Channel, sequence.SourceName + ":" + sequence.SourceLine + ": @trigger '" + trigger + "' is not a trigger.* id.");
                        continue;
                    }

                    if (!_byTrigger.TryGetValue(trigger, out List<DialogueSequence> list))
                    {
                        list = new List<DialogueSequence>(1);
                        _byTrigger.Add(trigger, list);
                    }

                    list.Add(sequence);
                }
            }
        }

        private void OnTriggerActivated(StoryTriggerActivated evt)
        {
            if (!_byTrigger.TryGetValue(evt.TriggerId, out List<DialogueSequence> list))
            {
                return;
            }

            for (int i = 0; i < list.Count; i++)
            {
                PlayOnce(list[i].Id);
            }
        }
    }
}
