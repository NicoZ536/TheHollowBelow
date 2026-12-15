using System;
using System.Collections.Generic;

namespace HollowBelow.Narrative.Core
{
    /// <summary>An in-game readable document (email, report, note …). Format: SCRIPT_FORMAT.md "Ingame-Dokumente".</summary>
    public sealed class NarrativeDocument
    {
        public static readonly string[] RequiredFields = { "id", "type", "title", "author", "date", "chapter", "location" };
        public static readonly string[] Types = { "email", "report", "note", "memo", "letter", "transcript", "log_sheet", "poster", "clipping", "form" };

        public string Id;
        public string Type;
        public string Title;
        public string Author;
        public string Date;
        public string Chapter;
        public string Location;
        public readonly List<string> Tags = new List<string>();
        /// <summary>Story effects applied when the document is picked up, e.g. "evidence_arbiter+=1".</summary>
        public readonly List<string> Effects = new List<string>();
        public string Body = string.Empty;
        public readonly Dictionary<string, string> Fields = new Dictionary<string, string>();

        public bool HasTag(string tag) => Tags.Contains(tag);
    }

    public static class NarrativeDocumentParser
    {
        /// <summary>Parses a Markdown document with YAML-like front matter. Supports scalars and inline lists [a, b].</summary>
        public static NarrativeDocument Parse(string text, string sourceName, List<ScriptDiagnostic> diagnostics)
        {
            diagnostics = diagnostics ?? new List<ScriptDiagnostic>();
            var doc = new NarrativeDocument();
            if (string.IsNullOrEmpty(text)) { Error(diagnostics, sourceName, 1, "Empty document."); return doc; }

            var lines = text.Replace("\r\n", "\n").Split('\n');
            if (lines.Length == 0 || lines[0].Trim() != "---") { Error(diagnostics, sourceName, 1, "Document must start with '---' front matter."); return doc; }

            int end = -1;
            for (int i = 1; i < lines.Length; i++)
            {
                if (lines[i].Trim() == "---") { end = i; break; }
                string line = lines[i];
                int hash = IndexOfCommentStart(line);
                if (hash >= 0) line = line.Substring(0, hash);
                if (line.Trim().Length == 0) continue;
                int colon = line.IndexOf(':');
                if (colon <= 0) { Error(diagnostics, sourceName, i + 1, $"Front matter line without 'key: value': '{lines[i].Trim()}'."); continue; }
                string key = line.Substring(0, colon).Trim();
                string value = Unquote(line.Substring(colon + 1).Trim());
                doc.Fields[key] = value;
            }
            if (end < 0) { Error(diagnostics, sourceName, 1, "Front matter not closed with '---'."); return doc; }

            foreach (var field in NarrativeDocument.RequiredFields)
            {
                if (!doc.Fields.TryGetValue(field, out var v) || string.IsNullOrWhiteSpace(v))
                    Error(diagnostics, sourceName, 1, $"Missing required field '{field}'.");
            }

            doc.Id = Get(doc, "id");
            doc.Type = Get(doc, "type");
            doc.Title = Get(doc, "title");
            doc.Author = Get(doc, "author");
            doc.Date = Get(doc, "date");
            doc.Chapter = Get(doc, "chapter");
            doc.Location = Get(doc, "location");
            doc.Tags.AddRange(ParseList(Get(doc, "tags")));
            doc.Effects.AddRange(ParseList(Get(doc, "sets")));

            if (!string.IsNullOrEmpty(doc.Id) && !HollowScriptParser.IsIdentifier(doc.Id)) Error(diagnostics, sourceName, 1, $"Invalid id '{doc.Id}'.");
            if (!string.IsNullOrEmpty(doc.Type) && Array.IndexOf(NarrativeDocument.Types, doc.Type) < 0) Error(diagnostics, sourceName, 1, $"Unknown type '{doc.Type}'.");
            foreach (var effect in doc.Effects)
            {
                if (!NarrativeState.TryParseEffect(effect, out _, out _, out _)) Error(diagnostics, sourceName, 1, $"Invalid effect '{effect}'.");
            }

            var body = new List<string>();
            for (int i = end + 1; i < lines.Length; i++) body.Add(lines[i]);
            doc.Body = string.Join("\n", body).Trim();
            if (doc.Body.Length == 0) Error(diagnostics, sourceName, end + 1, "Document body is empty.");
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

        private static int IndexOfCommentStart(string line)
        {
            // A '#' starts a comment only outside quotes and when preceded by whitespace.
            bool inQuotes = false;
            for (int i = 0; i < line.Length; i++)
            {
                if (line[i] == '"') inQuotes = !inQuotes;
                else if (line[i] == '#' && !inQuotes && (i == 0 || char.IsWhiteSpace(line[i - 1]))) return i;
            }
            return -1;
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
