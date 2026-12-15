using HollowBelow.Core.Logging;
using HollowBelow.Core.Services;
using HollowBelow.Story.Domain;
using UnityEngine;

namespace HollowBelow.Story
{
    /// <summary>
    /// Loads the <see cref="StoryContentSet"/> from Resources ("HollowBelow/StoryContentSet") and parses it once
    /// into a <see cref="StoryContentDatabase"/>. Every diagnostic is logged as an error (content must be clean).
    /// Works with a missing or empty set: nothing is playable, all lookups fail gracefully.
    /// Registered as concrete type (Story-internal service).
    /// </summary>
    public sealed class StoryContentService : IInitializable
    {
        private StoryContentDatabase _database;

        /// <summary>Parsed content. Never null after <see cref="EnsureLoaded"/>.</summary>
        public StoryContentDatabase Database
        {
            get
            {
                EnsureLoaded();
                return _database;
            }
        }

        public bool IsLoaded => _database != null;

        public void Initialize()
        {
            EnsureLoaded();
        }

        /// <summary>Loads and parses the content set if not done yet (idempotent; dependants call it from their Initialize).</summary>
        public void EnsureLoaded()
        {
            if (_database != null)
            {
                return;
            }

            StoryContentSet set = Resources.Load<StoryContentSet>(StoryContentSet.ResourcesPath);
            if (set == null)
            {
                Log.Warning(StoryLog.Channel, "No StoryContentSet at Resources/" + StoryContentSet.ResourcesPath +
                    ". Run 'Hollow Below/Story/Rebuild Content Set' in the editor. Story content is empty.");
            }

            Load(StoryContentDatabase.Build(set));
        }

        /// <summary>Replaces the content (tests, editor tooling). Logs all diagnostics.</summary>
        public void Load(StoryContentDatabase database)
        {
            _database = database ?? StoryContentDatabase.CreateEmpty();
            for (int i = 0; i < _database.Diagnostics.Count; i++)
            {
                Log.Error(StoryLog.Channel, _database.Diagnostics[i].ToString());
            }

            Log.Info(StoryLog.Channel, "Story content: " + _database.FileCount + " file(s), " + _database.Library.Sequences.Count +
                " sequence(s), " + _database.Documents.Count + " document(s), " + _database.Localization.Count + " string(s), " +
                _database.Diagnostics.Count + " diagnostic(s).");
        }

        public bool TryGetSequence(string sequenceId, out DialogueSequence sequence) => Database.TryGetSequence(sequenceId, out sequence);

        public bool TryGetDocument(string documentId, out NarrativeDocument document) => Database.TryGetDocument(documentId, out document);

        public bool TryGetSpeaker(string speakerId, out SpeakerInfo speaker) => Database.TryGetSpeaker(speakerId, out speaker);
    }
}
