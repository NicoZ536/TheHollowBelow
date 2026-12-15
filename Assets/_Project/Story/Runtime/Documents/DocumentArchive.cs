using System;
using System.Collections.Generic;
using HollowBelow.Core.Logging;
using HollowBelow.Core.Save;
using HollowBelow.Core.Services;

namespace HollowBelow.Story
{
    /// <summary>
    /// The player's archive: documents read and audio logs heard, in the order they were found.
    /// Saved as section "story_archive" (string lists "documents" and "logs"). The first entry of an id is what
    /// makes document/log effects apply exactly once (see <see cref="StoryDirector.ReadDocument"/>).
    /// </summary>
    public sealed class DocumentArchive : ISaveable, IInitializable, IDisposable
    {
        public const string SectionKey = "story_archive";
        public const int CurrentVersion = 1;
        private const string DocumentsKey = "documents";
        private const string LogsKey = "logs";

        private readonly IServiceRegistry _services;
        private readonly List<string> _documents = new List<string>();
        private readonly HashSet<string> _documentSet = new HashSet<string>(StringComparer.Ordinal);
        private readonly List<string> _logs = new List<string>();
        private readonly HashSet<string> _logSet = new HashSet<string>(StringComparer.Ordinal);
        private ISaveService _saveService;

        public DocumentArchive(IServiceRegistry services)
        {
            _services = services ?? throw new ArgumentNullException(nameof(services));
        }

        /// <summary>Raised after the archive changed (new entry or restore). For archive UIs.</summary>
        public event Action Changed;

        public string SaveKey => SectionKey;

        public int SaveVersion => CurrentVersion;

        /// <summary>Read document ids ("doc.*") in discovery order.</summary>
        public IReadOnlyList<string> Documents => _documents;

        /// <summary>Heard audio log sequence ids ("seq.*") in discovery order.</summary>
        public IReadOnlyList<string> Logs => _logs;

        public void Initialize()
        {
            if (_services.TryResolve(out _saveService))
            {
                _saveService.Register(this);
            }
            else
            {
                Log.Error(StoryLog.Channel, "ISaveService missing: the document archive will not be saved.");
            }
        }

        public void Dispose()
        {
            if (_saveService != null)
            {
                _saveService.Unregister(this);
                _saveService = null;
            }
        }

        public bool HasRead(string documentId) => documentId != null && _documentSet.Contains(documentId);

        public bool HasHeard(string sequenceId) => sequenceId != null && _logSet.Contains(sequenceId);

        /// <summary>Adds a document. Returns true only the first time (caller applies first-read effects).</summary>
        public bool MarkRead(string documentId)
        {
            if (string.IsNullOrEmpty(documentId) || !_documentSet.Add(documentId))
            {
                return false;
            }

            _documents.Add(documentId);
            Changed?.Invoke();
            return true;
        }

        /// <summary>Adds an audio log. Returns true only the first time.</summary>
        public bool MarkHeard(string sequenceId)
        {
            if (string.IsNullOrEmpty(sequenceId) || !_logSet.Add(sequenceId))
            {
                return false;
            }

            _logs.Add(sequenceId);
            Changed?.Invoke();
            return true;
        }

        public void Capture(ISaveWriter writer)
        {
            writer.WriteStringList(DocumentsKey, _documents);
            writer.WriteStringList(LogsKey, _logs);
        }

        /// <summary>Version 0 (no data, new game) clears the archive.</summary>
        public void Restore(ISaveReader reader)
        {
            _documents.Clear();
            _documentSet.Clear();
            _logs.Clear();
            _logSet.Clear();
            if (reader != null && reader.Version > 0)
            {
                if (reader.TryGetStringList(DocumentsKey, out IReadOnlyList<string> documents))
                {
                    Fill(documents, _documents, _documentSet);
                }

                if (reader.TryGetStringList(LogsKey, out IReadOnlyList<string> logs))
                {
                    Fill(logs, _logs, _logSet);
                }
            }

            Changed?.Invoke();
        }

        private static void Fill(IReadOnlyList<string> source, List<string> list, HashSet<string> set)
        {
            for (int i = 0; i < source.Count; i++)
            {
                string id = source[i];
                if (!string.IsNullOrEmpty(id) && set.Add(id))
                {
                    list.Add(id);
                }
            }
        }
    }
}
