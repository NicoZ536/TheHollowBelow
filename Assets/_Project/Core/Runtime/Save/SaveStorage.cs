using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using HollowBelow.Core.Ids;

namespace HollowBelow.Core.Save
{
    /// <summary>Physical copies a slot can have on disk. Read in this order when loading.</summary>
    public enum SaveFileVariant
    {
        /// <summary>The committed save.</summary>
        Primary = 0,

        /// <summary>A fully written new save whose commit was interrupted (crash between delete and rename).</summary>
        Pending = 1,

        /// <summary>The previous committed save.</summary>
        Backup = 2
    }

    /// <summary>Byte-level persistence for save slots. Slot ids follow <see cref="StableIds"/> rules.</summary>
    public interface ISaveStorage
    {
        /// <summary>Writes atomically: the previous primary becomes the backup, the new content becomes primary.</summary>
        void Write(string slotId, string content);

        bool TryRead(string slotId, SaveFileVariant variant, out string content);

        bool Exists(string slotId);

        IReadOnlyList<string> ListSlots();

        bool Delete(string slotId);
    }

    /// <summary>
    /// File based storage: &lt;directory&gt;/&lt;slot&gt;.json (+ .json.tmp, .json.bak).
    /// Write sequence: write+flush tmp → copy primary to bak → replace primary with tmp.
    /// Any crash leaves at least one readable variant.
    /// </summary>
    public sealed class FileSaveStorage : ISaveStorage
    {
        private const string Extension = ".json";
        private const string PendingSuffix = ".tmp";
        private const string BackupSuffix = ".bak";
        private static readonly Encoding Utf8NoBom = new UTF8Encoding(false);

        private readonly string _directory;

        public FileSaveStorage(string directory)
        {
            if (string.IsNullOrWhiteSpace(directory))
            {
                throw new ArgumentException("Save directory required.", nameof(directory));
            }

            _directory = directory;
        }

        public string Directory => _directory;

        public void Write(string slotId, string content)
        {
            string primary = GetPath(slotId, SaveFileVariant.Primary);
            string pending = GetPath(slotId, SaveFileVariant.Pending);
            string backup = GetPath(slotId, SaveFileVariant.Backup);
            System.IO.Directory.CreateDirectory(_directory);

            byte[] bytes = Utf8NoBom.GetBytes(content ?? string.Empty);
            using (var stream = new FileStream(pending, FileMode.Create, FileAccess.Write, FileShare.None, 4096, FileOptions.WriteThrough))
            {
                stream.Write(bytes, 0, bytes.Length);
                stream.Flush(true);
            }

            if (File.Exists(primary))
            {
                File.Copy(primary, backup, true);
                File.Delete(primary);
            }

            File.Move(pending, primary);
        }

        public bool TryRead(string slotId, SaveFileVariant variant, out string content)
        {
            string path = GetPath(slotId, variant);
            if (!File.Exists(path))
            {
                content = null;
                return false;
            }

            content = File.ReadAllText(path, Utf8NoBom);
            return true;
        }

        public bool Exists(string slotId)
        {
            return File.Exists(GetPath(slotId, SaveFileVariant.Primary)) ||
                   File.Exists(GetPath(slotId, SaveFileVariant.Pending)) ||
                   File.Exists(GetPath(slotId, SaveFileVariant.Backup));
        }

        public IReadOnlyList<string> ListSlots()
        {
            var result = new SortedSet<string>(StringComparer.Ordinal);
            if (!System.IO.Directory.Exists(_directory))
            {
                return new List<string>();
            }

            foreach (string file in System.IO.Directory.GetFiles(_directory))
            {
                string name = Path.GetFileName(file);
                string slot = StripSuffix(name, Extension + PendingSuffix) ?? StripSuffix(name, Extension + BackupSuffix) ?? StripSuffix(name, Extension);
                if (slot != null && StableIds.IsValid(slot))
                {
                    result.Add(slot);
                }
            }

            return new List<string>(result);
        }

        public bool Delete(string slotId)
        {
            bool deleted = false;
            foreach (SaveFileVariant variant in new[] { SaveFileVariant.Primary, SaveFileVariant.Pending, SaveFileVariant.Backup })
            {
                string path = GetPath(slotId, variant);
                if (File.Exists(path))
                {
                    File.Delete(path);
                    deleted = true;
                }
            }

            return deleted;
        }

        private string GetPath(string slotId, SaveFileVariant variant)
        {
            StableIds.Require(slotId, nameof(slotId)); // also prevents path traversal
            string file = slotId + Extension;
            switch (variant)
            {
                case SaveFileVariant.Pending: file += PendingSuffix; break;
                case SaveFileVariant.Backup: file += BackupSuffix; break;
            }

            return Path.Combine(_directory, file);
        }

        private static string StripSuffix(string name, string suffix)
        {
            return name.EndsWith(suffix, StringComparison.Ordinal) ? name.Substring(0, name.Length - suffix.Length) : null;
        }
    }

    /// <summary>In-memory storage for tests and headless tools. Mirrors the primary/backup semantics of <see cref="FileSaveStorage"/>.</summary>
    public sealed class MemorySaveStorage : ISaveStorage
    {
        private readonly Dictionary<string, string>[] _variants =
        {
            new Dictionary<string, string>(StringComparer.Ordinal),
            new Dictionary<string, string>(StringComparer.Ordinal),
            new Dictionary<string, string>(StringComparer.Ordinal)
        };

        public void Write(string slotId, string content)
        {
            StableIds.Require(slotId, nameof(slotId));
            if (_variants[(int)SaveFileVariant.Primary].TryGetValue(slotId, out string previous))
            {
                _variants[(int)SaveFileVariant.Backup][slotId] = previous;
            }

            _variants[(int)SaveFileVariant.Primary][slotId] = content ?? string.Empty;
            _variants[(int)SaveFileVariant.Pending].Remove(slotId);
        }

        /// <summary>Test hook: places raw content into a specific variant (e.g. to simulate corruption).</summary>
        public void SetRaw(string slotId, SaveFileVariant variant, string content)
        {
            StableIds.Require(slotId, nameof(slotId));
            if (content == null)
            {
                _variants[(int)variant].Remove(slotId);
            }
            else
            {
                _variants[(int)variant][slotId] = content;
            }
        }

        public bool TryRead(string slotId, SaveFileVariant variant, out string content)
        {
            return _variants[(int)variant].TryGetValue(slotId ?? string.Empty, out content);
        }

        public bool Exists(string slotId)
        {
            for (int i = 0; i < _variants.Length; i++)
            {
                if (_variants[i].ContainsKey(slotId ?? string.Empty))
                {
                    return true;
                }
            }

            return false;
        }

        public IReadOnlyList<string> ListSlots()
        {
            var result = new SortedSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < _variants.Length; i++)
            {
                result.UnionWith(_variants[i].Keys);
            }

            return new List<string>(result);
        }

        public bool Delete(string slotId)
        {
            bool deleted = false;
            for (int i = 0; i < _variants.Length; i++)
            {
                deleted |= _variants[i].Remove(slotId ?? string.Empty);
            }

            return deleted;
        }
    }
}
