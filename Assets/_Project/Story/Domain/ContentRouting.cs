using System;

namespace HollowBelow.Story.Domain
{
    /// <summary>
    /// Maps content ids of ContentViewRequested (gameplay-ai) to story content and derives the "first time" flags that
    /// make document/recording effects apply once per save (the journal of collected ids belongs to gameplay-ai, §5.6).
    /// Documents: "doc.&lt;name&gt;". Recordings: "vo.&lt;name&gt;" → dialogue sequence "seq.&lt;name&gt;" (e.g. vo.ch02_log_teo_recipe).
    /// </summary>
    public static class ContentRouting
    {
        public static bool TryMapRecording(string contentId, out string sequenceId)
        {
            sequenceId = null;
            if (HollowScriptParser.IsId(contentId, "vo")) sequenceId = "seq." + contentId.Substring(3);
            else if (HollowScriptParser.IsId(contentId, "seq")) sequenceId = contentId;
            return sequenceId != null;
        }

        /// <summary>"doc.ch02_house_rules" → "flag.read.ch02_house_rules".</summary>
        public static string FirstReadFlag(string documentId)
        {
            if (!HollowScriptParser.IsId(documentId, "doc")) throw new ArgumentException($"'{documentId}' is not a doc.* id.", nameof(documentId));
            return "flag.read." + documentId.Substring(4);
        }

        /// <summary>"seq.orlik_fragment_3" → "flag.heard.orlik_fragment_3".</summary>
        public static string FirstHeardFlag(string sequenceId)
        {
            if (!HollowScriptParser.IsId(sequenceId, "seq")) throw new ArgumentException($"'{sequenceId}' is not a seq.* id.", nameof(sequenceId));
            return "flag.heard." + sequenceId.Substring(4);
        }
    }
}
