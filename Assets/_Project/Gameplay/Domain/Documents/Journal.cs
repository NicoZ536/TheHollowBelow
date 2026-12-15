using System;
using System.Collections.Generic;
using HollowBelow.Core.Events;
using HollowBelow.Core.Ids;
using HollowBelow.Core.Save;

namespace HollowBelow.Gameplay.Documents
{
    public readonly struct DocumentCollected
    {
        public DocumentCollected(string documentId)
        {
            DocumentId = documentId ?? string.Empty;
        }

        public string DocumentId { get; }
    }

    public readonly struct KnowledgeUnlocked
    {
        public KnowledgeUnlocked(string infoId)
        {
            InfoId = infoId ?? string.Empty;
        }

        public string InfoId { get; }
    }

    public interface IDocumentJournal
    {
        bool IsCollected(string documentId);

        bool IsRead(string documentId);

        IReadOnlyList<string> Collected { get; }
    }

    public interface IKnowledgeLog
    {
        /// <summary>Unlocked information ("info.lab_code_part1"). Puzzles use it for hints and terminal logins.</summary>
        bool IsUnlocked(string infoId);

        bool Unlock(string infoId);

        IReadOnlyList<string> Unlocked { get; }
    }

    /// <summary>
    /// Collected documents and audio logs (ids "doc.*" / "vo.*") in discovery order plus their read state.
    /// The text/audio itself belongs to story-audio; gameplay only tracks progress.
    /// </summary>
    public sealed class DocumentJournal : IDocumentJournal, ISaveable
    {
        public const string SaveSectionKey = "journal";

        private readonly IEventBus _eventBus;
        private readonly List<string> _collected = new List<string>();
        private readonly HashSet<string> _collectedSet = new HashSet<string>(StringComparer.Ordinal);
        private readonly HashSet<string> _read = new HashSet<string>(StringComparer.Ordinal);

        public DocumentJournal(IEventBus eventBus)
        {
            _eventBus = eventBus;
        }

        public IReadOnlyList<string> Collected => _collected;

        public int UnreadCount => _collected.Count - _read.Count;

        public string SaveKey => SaveSectionKey;

        public int SaveVersion => 1;

        /// <summary>Returns true for newly collected documents.</summary>
        public bool Collect(string documentId)
        {
            if (!StableIds.IsValid(documentId) || !_collectedSet.Add(documentId))
            {
                return false;
            }

            _collected.Add(documentId);
            _eventBus?.Publish(new DocumentCollected(documentId));
            return true;
        }

        public bool IsCollected(string documentId) => documentId != null && _collectedSet.Contains(documentId);

        public bool IsRead(string documentId) => documentId != null && _read.Contains(documentId);

        public void MarkRead(string documentId)
        {
            if (IsCollected(documentId))
            {
                _read.Add(documentId);
            }
        }

        public void Capture(ISaveWriter writer)
        {
            writer.WriteStringList("collected", _collected);
            writer.WriteStringList("read", new List<string>(_read));
        }

        public void Restore(ISaveReader reader)
        {
            _collected.Clear();
            _collectedSet.Clear();
            _read.Clear();
            if (reader.TryGetStringList("collected", out IReadOnlyList<string> collected))
            {
                foreach (string id in collected)
                {
                    if (StableIds.IsValid(id) && _collectedSet.Add(id))
                    {
                        _collected.Add(id);
                    }
                }
            }

            if (reader.TryGetStringList("read", out IReadOnlyList<string> read))
            {
                foreach (string id in read)
                {
                    if (_collectedSet.Contains(id))
                    {
                        _read.Add(id);
                    }
                }
            }
        }
    }

    public sealed class KnowledgeLog : IKnowledgeLog, ISaveable
    {
        public const string SaveSectionKey = "knowledge";

        private readonly IEventBus _eventBus;
        private readonly List<string> _unlocked = new List<string>();
        private readonly HashSet<string> _set = new HashSet<string>(StringComparer.Ordinal);

        public KnowledgeLog(IEventBus eventBus)
        {
            _eventBus = eventBus;
        }

        public IReadOnlyList<string> Unlocked => _unlocked;

        public string SaveKey => SaveSectionKey;

        public int SaveVersion => 1;

        public bool IsUnlocked(string infoId) => infoId != null && _set.Contains(infoId);

        public bool Unlock(string infoId)
        {
            if (!StableIds.IsValid(infoId) || !_set.Add(infoId))
            {
                return false;
            }

            _unlocked.Add(infoId);
            _eventBus?.Publish(new KnowledgeUnlocked(infoId));
            return true;
        }

        public void Capture(ISaveWriter writer) => writer.WriteStringList("unlocked", _unlocked);

        public void Restore(ISaveReader reader)
        {
            _unlocked.Clear();
            _set.Clear();
            if (reader.TryGetStringList("unlocked", out IReadOnlyList<string> ids))
            {
                foreach (string id in ids)
                {
                    if (StableIds.IsValid(id) && _set.Add(id))
                    {
                        _unlocked.Add(id);
                    }
                }
            }
        }
    }
}
