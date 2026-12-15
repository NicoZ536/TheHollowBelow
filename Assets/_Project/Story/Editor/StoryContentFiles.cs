using System.Collections.Generic;

namespace HollowBelow.Story.EditorTools
{
    /// <summary>Content files read from disk by <see cref="StoryContentSetBuilder.ReadContentFiles"/>.</summary>
    public sealed class StoryContentFiles
    {
        public readonly List<StoryContentFile> Dialogue = new List<StoryContentFile>();
        public readonly List<StoryContentFile> Documents = new List<StoryContentFile>();
        public readonly List<StoryContentFile> Localization = new List<StoryContentFile>();
        public StoryContentFile Speakers = new StoryContentFile();
        public readonly List<StoryContentFile> Terminals = new List<StoryContentFile>();

        public int Count => Dialogue.Count + Documents.Count + Localization.Count + Terminals.Count + (Speakers.Text.Length > 0 ? 1 : 0);

        /// <summary>Parses everything exactly like the runtime does.</summary>
        public StoryContentDatabase BuildDatabase() => StoryContentDatabase.Build(Dialogue, Documents, Localization, Speakers, Terminals);
    }
}
