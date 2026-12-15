using System;

namespace HollowBelow.Story.Domain
{
    /// <summary>
    /// Minimum coupling per chapter (STORY_BIBLE §7.1, ADR-021). Story sets it via ICouplingState.SetStoryFloor when a chapter
    /// starts; the authoritative coupling value stays with gameplay-ai.
    /// </summary>
    public static class ChapterCouplingFloors
    {
        public static float For(string chapterId)
        {
            switch (chapterId ?? string.Empty)
            {
                case "chapter.ch03_quiet_rooms": return 0.1f;
                case "chapter.ch04_corpus": return 0.2f;
                case "chapter.ch05_engram_k7": return 0.35f;
                case "chapter.ch06_galleries": return 0.45f;
                case "chapter.ch07_choir": return 0.6f;
                case "chapter.ep_epilogue": return 0f;
                default: return 0f;
            }
        }
    }
}
