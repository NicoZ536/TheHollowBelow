using System;
using System.Collections.Generic;
using System.Text;

namespace HollowBelow.Narrative.Core
{
    public struct SubtitlePage
    {
        public string Text;
        public float StartOffset;
        public float Duration;
    }

    /// <summary>
    /// Subtitle layout and timing (VOICE_AND_DIALOGUE_GUIDE.md section 4): max 42 characters per row,
    /// max 2 rows per page, minimum 1.2 s per page, reading speed 17 characters per second.
    /// </summary>
    public static class SubtitleFormatter
    {
        public const int MaxCharsPerRow = 42;
        public const int MaxRows = 2;
        public const float MinPageSeconds = 1.2f;
        public const float CharsPerSecond = 17f;
        /// <summary>Speech pace used when no VO file exists (words per minute, calm delivery).</summary>
        public const float FallbackWordsPerMinute = 150f;

        /// <summary>Estimated spoken duration for text-only fallback when a VO file is missing.</summary>
        public static float EstimateDuration(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return MinPageSeconds;
            int words = text.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries).Length;
            float speech = words / FallbackWordsPerMinute * 60f;
            // Ellipses and dashes mark pauses in delivery.
            int pauses = Count(text, "...") + Count(text, "—") + Count(text, " - ");
            float reading = text.Length / CharsPerSecond;
            return Math.Max(MinPageSeconds, Math.Max(speech + pauses * 0.35f, reading * 0.8f) + 0.3f);
        }

        /// <summary>Word-wraps text into rows of at most <paramref name="maxChars"/> characters.</summary>
        public static List<string> Wrap(string text, int maxChars = MaxCharsPerRow)
        {
            var rows = new List<string>();
            if (string.IsNullOrWhiteSpace(text)) return rows;
            var row = new StringBuilder();
            foreach (var rawWord in text.Split(new[] { ' ', '\n', '\t' }, StringSplitOptions.RemoveEmptyEntries))
            {
                string word = rawWord;
                while (word.Length > maxChars)
                {
                    // Extremely long tokens (URLs, file names) are hard-split.
                    if (row.Length > 0) { rows.Add(row.ToString()); row.Clear(); }
                    rows.Add(word.Substring(0, maxChars));
                    word = word.Substring(maxChars);
                }
                if (row.Length == 0) row.Append(word);
                else if (row.Length + 1 + word.Length <= maxChars) row.Append(' ').Append(word);
                else { rows.Add(row.ToString()); row.Clear(); row.Append(word); }
            }
            if (row.Length > 0) rows.Add(row.ToString());
            return rows;
        }

        /// <summary>Splits a line into pages and distributes <paramref name="totalDuration"/> by text length.</summary>
        public static List<SubtitlePage> Paginate(string text, float totalDuration)
        {
            var rows = Wrap(text);
            var pages = new List<SubtitlePage>();
            if (rows.Count == 0) return pages;

            var pageTexts = new List<string>();
            for (int i = 0; i < rows.Count; i += MaxRows)
            {
                int count = Math.Min(MaxRows, rows.Count - i);
                pageTexts.Add(string.Join("\n", rows.GetRange(i, count)));
            }

            int totalChars = 0;
            foreach (var p in pageTexts) totalChars += p.Length;
            float duration = Math.Max(totalDuration, pageTexts.Count * MinPageSeconds);
            float offset = 0f;
            for (int i = 0; i < pageTexts.Count; i++)
            {
                float share = totalChars == 0 ? 1f / pageTexts.Count : pageTexts[i].Length / (float)totalChars;
                float pageDuration = Math.Max(MinPageSeconds, duration * share);
                pages.Add(new SubtitlePage { Text = pageTexts[i], StartOffset = offset, Duration = pageDuration });
                offset += pageDuration;
            }
            return pages;
        }

        /// <summary>Closed caption text for a sound, e.g. "[Footsteps — behind]" or "[Footsteps?]" for uncertain sounds.</summary>
        public static string Caption(string description, string direction, bool uncertain)
        {
            if (string.IsNullOrWhiteSpace(description)) return string.Empty;
            string core = description.Trim().TrimStart('[').TrimEnd(']');
            if (uncertain) return $"[{core}?]";
            return string.IsNullOrWhiteSpace(direction) ? $"[{core}]" : $"[{core} — {direction.Trim()}]";
        }

        private static int Count(string text, string token)
        {
            int count = 0, index = 0;
            while ((index = text.IndexOf(token, index, StringComparison.Ordinal)) >= 0) { count++; index += token.Length; }
            return count;
        }
    }
}
