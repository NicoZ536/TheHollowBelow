using System;
using System.Collections.Generic;
using System.Text;
using HollowBelow.Core.Ids;

namespace HollowBelow.Story.Domain
{
    /// <summary>
    /// Bilingual string table (ADR-013). Sources: UI tables (TSV), dialogue scripts (sub.*, choice.*),
    /// documents (doc.*.title / doc.*.body). Format: docs/systems/story.md, "Localization".
    /// </summary>
    public sealed class LocalizationTable
    {
        public const string English = "en";
        public const string German = "de";
        public static readonly string[] Languages = { German, English };

        private readonly Dictionary<string, Entry> _entries = new Dictionary<string, Entry>(StringComparer.Ordinal);
        public readonly List<ScriptDiagnostic> Diagnostics = new List<ScriptDiagnostic>();

        private sealed class Entry
        {
            public string En;
            public string De;
            public string Source;
        }

        public int Count => _entries.Count;

        public IEnumerable<string> Keys => _entries.Keys;

        public static bool IsSupported(string language) => language == English || language == German;

        /// <summary>Adds a key. Duplicate keys and invalid Stable IDs are reported, first definition wins.</summary>
        public void Add(string key, string en, string de, string source)
        {
            if (!StableIds.IsValid(key))
            {
                Error(source, $"Invalid localization key '{key}'.");
                return;
            }
            if (_entries.TryGetValue(key, out var existing))
            {
                Error(source, $"Duplicate localization key '{key}' (first defined in {existing.Source}).");
                return;
            }
            _entries.Add(key, new Entry { En = en, De = de, Source = source });
        }

        public bool Contains(string key) => key != null && _entries.ContainsKey(key);

        /// <summary>Exact lookup without fallback. Returns false for missing or empty translations.</summary>
        public bool TryGetExact(string language, string key, out string value)
        {
            value = null;
            if (key == null || !_entries.TryGetValue(key, out var e)) return false;
            value = language == German ? e.De : (language == English ? e.En : null);
            return !string.IsNullOrEmpty(value);
        }

        /// <summary>
        /// Lookup with fallback rules: requested language → English (source language) → German. Returns false only when
        /// the key does not exist or has no text at all.
        /// </summary>
        public bool TryGet(string language, string key, out string value)
        {
            if (TryGetExact(language, key, out value)) return true;
            if (TryGetExact(English, key, out value)) return true;
            return TryGetExact(German, key, out value);
        }

        /// <summary>Reports keys missing a translation in any supported language.</summary>
        public List<string> FindMissingTranslations()
        {
            var missing = new List<string>();
            foreach (var pair in _entries)
            {
                if (string.IsNullOrWhiteSpace(pair.Value.En)) missing.Add(pair.Key + " [en]");
                if (string.IsNullOrWhiteSpace(pair.Value.De)) missing.Add(pair.Key + " [de]");
            }
            missing.Sort(StringComparer.Ordinal);
            return missing;
        }

        /// <summary>
        /// Parses a TSV table: first line header "key\ten\tde"; '#' lines are comments; "\n" and "\t" are escapes.
        /// </summary>
        public void AddTsv(string text, string source)
        {
            if (text == null) return;
            var lines = text.Replace("\r\n", "\n").Split('\n');
            bool headerSeen = false;
            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i];
                if (line.Trim().Length == 0 || line.TrimStart().StartsWith("#", StringComparison.Ordinal)) continue;
                var cells = line.Split('\t');
                if (!headerSeen)
                {
                    if (cells.Length < 3 || cells[0].Trim() != "key" || cells[1].Trim() != English || cells[2].Trim() != German)
                        Error(source + ":" + (i + 1), "TSV header must be 'key<TAB>en<TAB>de'.");
                    headerSeen = true;
                    continue;
                }
                if (cells.Length != 3)
                {
                    Error(source + ":" + (i + 1), $"Expected 3 tab-separated cells, got {cells.Length}.");
                    continue;
                }
                Add(cells[0].Trim(), Unescape(cells[1]), Unescape(cells[2]), source + ":" + (i + 1));
            }
        }

        /// <summary>Registers all bilingual texts of a script library (lines: sub.*, options: choice.*).</summary>
        public void AddScripts(ScriptLibrary library)
        {
            foreach (var seq in library.Sequences.Values)
            {
                foreach (var cmd in seq.Commands)
                {
                    if (cmd.Type == ScriptCommandType.Line)
                    {
                        Add(cmd.LineId, cmd.TextEn, cmd.TextDe, seq.SourceName + ":" + cmd.SourceLine);
                    }
                    else if (cmd.Type == ScriptCommandType.Choice)
                    {
                        foreach (var option in cmd.Options) Add(option.Id, option.TextEn, option.TextDe, seq.SourceName + ":" + option.SourceLine);
                    }
                }
            }
        }

        /// <summary>Registers title and body of a document (keys "&lt;id&gt;.title", "&lt;id&gt;.body").</summary>
        public void AddDocument(NarrativeDocument document, string source)
        {
            Add(document.Id + ".title", document.TitleEn, document.TitleDe, source);
            Add(document.Id + ".body", document.BodyEn, document.BodyDe, source);
        }

        private static string Unescape(string cell)
        {
            if (cell.IndexOf('\\') < 0) return cell;
            var sb = new StringBuilder(cell.Length);
            for (int i = 0; i < cell.Length; i++)
            {
                char c = cell[i];
                if (c == '\\' && i + 1 < cell.Length)
                {
                    char n = cell[i + 1];
                    if (n == 'n') { sb.Append('\n'); i++; continue; }
                    if (n == 't') { sb.Append('\t'); i++; continue; }
                    if (n == '\\') { sb.Append('\\'); i++; continue; }
                }
                sb.Append(c);
            }
            return sb.ToString();
        }

        private void Error(string source, string message) =>
            Diagnostics.Add(new ScriptDiagnostic { Source = source, Line = 0, Message = message, IsError = true });
    }
}
