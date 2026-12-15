using System;
using System.Collections.Generic;
using System.Text;

namespace HollowBelow.Story.Domain
{
    /// <summary>
    /// A readable document (report, email, note, drawing caption, terminal printout). Bilingual.
    /// Format: docs/narrative/SCRIPT_FORMAT.md, "Documents".
    /// </summary>
    public sealed class NarrativeDocument
    {
        public static readonly string[] RequiredFields = { "id", "type", "title_en", "title_de", "author", "date", "zone", "location" };
        public static readonly string[] Types = { "email", "report", "note", "memo", "letter", "diary", "transcript", "form", "poster", "drawing", "terminal", "clipping" };
        public const int MaxWords = 150;

        public string Id;
        public string Type;
        public string TitleEn;
        public string TitleDe;
        public string Author;
        public string Date;
        public string Zone;
        public string Location;
        public readonly List<string> Tags = new List<string>();
        /// <summary>Story effects applied when the document is first read, e.g. "flag.read_miriam_diary=true".</summary>
        public readonly List<string> Effects = new List<string>();
        public string BodyEn = string.Empty;
        public string BodyDe = string.Empty;
        public readonly Dictionary<string, string> Fields = new Dictionary<string, string>(StringComparer.Ordinal);

        public bool HasTag(string tag) => Tags.Contains(tag);

        public static int CountWords(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return 0;
            return text.Split(new[] { ' ', '\n', '\t' }, StringSplitOptions.RemoveEmptyEntries).Length;
        }
    }

    public static class NarrativeDocumentParser
    {
        /// <summary>
        /// Parses front matter ("key: value" between '---' lines, inline lists "[a, b]") and two body sections
        /// introduced by lines "[en]" and "[de]".
        /// </summary>
        public static NarrativeDocument Parse(string text, string sourceName, List<ScriptDiagnostic> diagnostics)
        {
            diagnostics = diagnostics ?? new List<ScriptDiagnostic>();
            var doc = new NarrativeDocument();
            if (string.IsNullOrEmpty(text)) { Error(diagnostics, sourceName, 1, "Empty document."); return doc; }

            var lines = text.Replace("\r\n", "\n").Split('\n');
            if (lines[0].Trim() != "---") { Error(diagnostics, sourceName, 1, "Document must start with '---' front matter."); return doc; }

            int end = -1;
            for (int i = 1; i < lines.Length; i++)
            {
                if (lines[i].Trim() == "---") { end = i; break; }
                string line = StripComment(lines[i]);
                if (line.Trim().Length == 0) continue;
                int colon = line.IndexOf(':');
                if (colon <= 0) { Error(diagnostics, sourceName, i + 1, $"Front matter line without 'key: value': '{lines[i].Trim()}'."); continue; }
                doc.Fields[line.Substring(0, colon).Trim()] = Unquote(line.Substring(colon + 1).Trim());
            }
            if (end < 0) { Error(diagnostics, sourceName, 1, "Front matter not closed with '---'."); return doc; }

            foreach (var field in NarrativeDocument.RequiredFields)
            {
                if (!doc.Fields.TryGetValue(field, out var v) || string.IsNullOrWhiteSpace(v)) Error(diagnostics, sourceName, 1, $"Missing required field '{field}'.");
            }

            doc.Id = Get(doc, "id");
            doc.Type = Get(doc, "type");
            doc.TitleEn = Get(doc, "title_en");
            doc.TitleDe = Get(doc, "title_de");
            doc.Author = Get(doc, "author");
            doc.Date = Get(doc, "date");
            doc.Zone = Get(doc, "zone");
            doc.Location = Get(doc, "location");
            doc.Tags.AddRange(ParseList(Get(doc, "tags")));
            doc.Effects.AddRange(ParseList(Get(doc, "sets")));

            if (doc.Id.Length > 0 && !HollowScriptParser.IsId(doc.Id, "doc")) Error(diagnostics, sourceName, 1, $"Invalid id '{doc.Id}' (expected doc.<name>).");
            if (doc.Zone.Length > 0 && !HollowScriptParser.IsId(doc.Zone, "zone")) Error(diagnostics, sourceName, 1, $"Invalid zone '{doc.Zone}'.");
            if (doc.Type.Length > 0 && Array.IndexOf(NarrativeDocument.Types, doc.Type) < 0) Error(diagnostics, sourceName, 1, $"Unknown type '{doc.Type}'.");
            foreach (var effect in doc.Effects)
            {
                if (!StoryState.TryParseEffect(effect, out _, out _, out _)) Error(diagnostics, sourceName, 1, $"Invalid effect '{effect}'.");
            }

            var en = new StringBuilder();
            var de = new StringBuilder();
            StringBuilder target = null;
            for (int i = end + 1; i < lines.Length; i++)
            {
                string trimmed = lines[i].Trim();
                if (trimmed == "[en]") { target = en; continue; }
                if (trimmed == "[de]") { target = de; continue; }
                if (target == null)
                {
                    if (trimmed.Length > 0) Error(diagnostics, sourceName, i + 1, "Body text before the first [en]/[de] marker.");
                    continue;
                }
                target.Append(lines[i]).Append('\n');
            }
            doc.BodyEn = en.ToString().Trim();
            doc.BodyDe = de.ToString().Trim();
            if (doc.BodyEn.Length == 0) Error(diagnostics, sourceName, end + 1, "English body [en] is empty.");
            if (doc.BodyDe.Length == 0) Error(diagnostics, sourceName, end + 1, "German body [de] is empty.");
            int words = NarrativeDocument.CountWords(doc.BodyEn);
            if (words > NarrativeDocument.MaxWords) Error(diagnostics, sourceName, end + 1, $"English body has {words} words (GDD §4: max {NarrativeDocument.MaxWords}).");
            return doc;
        }

        public static List<string> ParseList(string value)
        {
            var result = new List<string>();
            if (string.IsNullOrWhiteSpace(value)) return result;
            value = value.Trim();
            if (value.StartsWith("[", StringComparison.Ordinal) && value.EndsWith("]", StringComparison.Ordinal)) value = value.Substring(1, value.Length - 2);
            foreach (var part in value.Split(','))
            {
                string item = Unquote(part.Trim());
                if (item.Length > 0) result.Add(item);
            }
            return result;
        }

        private static string StripComment(string line)
        {
            bool inQuotes = false;
            for (int i = 0; i < line.Length; i++)
            {
                if (line[i] == '"') inQuotes = !inQuotes;
                else if (line[i] == '#' && !inQuotes && (i == 0 || char.IsWhiteSpace(line[i - 1]))) return line.Substring(0, i);
            }
            return line;
        }

        private static string Unquote(string value)
        {
            if (value.Length >= 2 && ((value[0] == '"' && value[value.Length - 1] == '"') || (value[0] == '\'' && value[value.Length - 1] == '\'')))
                return value.Substring(1, value.Length - 2);
            return value;
        }

        private static string Get(NarrativeDocument doc, string key) => doc.Fields.TryGetValue(key, out var v) ? v : string.Empty;

        private static void Error(List<ScriptDiagnostic> diagnostics, string source, int line, string message) =>
            diagnostics.Add(new ScriptDiagnostic { Source = source, Line = line, Message = message, IsError = true });
    }
}
