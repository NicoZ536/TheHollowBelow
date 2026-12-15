using System;
using System.Collections.Generic;

namespace HollowBelow.Story.Domain
{
    /// <summary>One speaker of the dialogue scripts (Content/speakers.tsv).</summary>
    public sealed class SpeakerInfo
    {
        public string Id;
        public string DisplayEn;
        public string DisplayDe;
        public string Color;
        public string RevealedEn;
        public string RevealedDe;
        public string RevealFlag;

        /// <summary>Subtitle name in the given language, honouring the reveal flag (e.g. "Ada?" → "VOX (Teo)").</summary>
        public string DisplayName(string language, StoryState state)
        {
            bool german = language == LocalizationTable.German;
            if (!string.IsNullOrEmpty(RevealFlag) && state != null && state.GetFlag(RevealFlag))
            {
                string revealed = german ? RevealedDe : RevealedEn;
                if (!string.IsNullOrEmpty(revealed)) return revealed;
            }
            return german ? DisplayDe : DisplayEn;
        }
    }

    public static class SpeakerRegistry
    {
        /// <summary>Parses "id, display_en, display_de, color, revealed_en, revealed_de, reveal_flag" (tab separated, header line first).</summary>
        public static Dictionary<string, SpeakerInfo> Parse(string text, string source, List<ScriptDiagnostic> diagnostics)
        {
            var result = new Dictionary<string, SpeakerInfo>(StringComparer.Ordinal);
            if (text == null) return result;
            var lines = text.Replace("\r\n", "\n").Split('\n');
            for (int i = 1; i < lines.Length; i++)
            {
                if (lines[i].Trim().Length == 0 || lines[i].StartsWith("#", StringComparison.Ordinal)) continue;
                var c = lines[i].Split('\t');
                if (c.Length != 7)
                {
                    Error(diagnostics, source, i + 1, $"Expected 7 tab-separated cells, got {c.Length}.");
                    continue;
                }
                var info = new SpeakerInfo { Id = c[0].Trim(), DisplayEn = c[1].Trim(), DisplayDe = c[2].Trim(), Color = c[3].Trim(), RevealedEn = c[4].Trim(), RevealedDe = c[5].Trim(), RevealFlag = c[6].Trim() };
                if (info.Id.Length == 0 || info.DisplayEn.Length == 0 || info.DisplayDe.Length == 0) Error(diagnostics, source, i + 1, "Speaker needs id, display_en and display_de.");
                else if (info.RevealFlag.Length > 0 && !HollowScriptParser.IsId(info.RevealFlag, "flag")) Error(diagnostics, source, i + 1, $"reveal_flag '{info.RevealFlag}' is not a flag.* id.");
                else if (result.ContainsKey(info.Id)) Error(diagnostics, source, i + 1, $"Duplicate speaker '{info.Id}'.");
                else result.Add(info.Id, info);
            }
            return result;
        }

        private static void Error(List<ScriptDiagnostic> diagnostics, string source, int line, string message) =>
            diagnostics?.Add(new ScriptDiagnostic { Source = source, Line = line, Message = message, IsError = true });
    }
}
