using System;
using UnityEngine;

namespace HollowBelow.Story
{
    /// <summary>
    /// One content text file (.hollow, document .md, .tsv) embedded into the <see cref="StoryContentSet"/>:
    /// project-relative source path (used in diagnostics) plus the full text.
    /// Embedded as text because Unity does not import .hollow/.tsv as TextAsset.
    /// </summary>
    [Serializable]
    public sealed class StoryContentFile
    {
        [SerializeField] private string _path = string.Empty;
        [SerializeField, TextArea(3, 12)] private string _text = string.Empty;

        public StoryContentFile()
        {
        }

        public StoryContentFile(string path, string text)
        {
            _path = path ?? string.Empty;
            _text = text ?? string.Empty;
        }

        /// <summary>Project-relative path, e.g. "Assets/_Project/Story/Content/Dialogue/ch00_playback.hollow".</summary>
        public string Path => _path ?? string.Empty;

        public string Text => _text ?? string.Empty;

        /// <summary>True when both path and text match (builder skips rewriting unchanged assets).</summary>
        public bool ContentEquals(StoryContentFile other) =>
            other != null && string.Equals(Path, other.Path, StringComparison.Ordinal) && string.Equals(Text, other.Text, StringComparison.Ordinal);
    }
}
