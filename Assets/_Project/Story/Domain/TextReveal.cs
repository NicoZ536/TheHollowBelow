using System.Text;

namespace HollowBelow.Story.Domain
{
    /// <summary>
    /// Shows a transcript as far as the tape analysis has made it audible: each letter appears once clarity passes its own
    /// threshold (stable per letter, so text never flickers while the player turns a knob). Spaces and punctuation stay visible.
    /// </summary>
    public static class TextReveal
    {
        public const char Hidden = '·';

        public static string Mask(string text, float clarity01, int seed)
        {
            if (string.IsNullOrEmpty(text)) return string.Empty;
            float clarity = clarity01 < 0f ? 0f : (clarity01 > 1f ? 1f : clarity01);
            if (clarity >= 1f) return text;
            var sb = new StringBuilder(text.Length);
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                if (!char.IsLetterOrDigit(c)) { sb.Append(c); continue; }
                sb.Append(Threshold(i, seed) < clarity ? c : Hidden);
            }
            return sb.ToString();
        }

        /// <summary>Deterministic pseudo-random threshold 0..1 per character position.</summary>
        public static float Threshold(int index, int seed)
        {
            unchecked
            {
                uint h = (uint)(index * 374761393 + seed * 668265263);
                h = (h ^ (h >> 13)) * 1274126177u;
                h ^= h >> 16;
                return (h & 0xFFFFFF) / (float)0x1000000;
            }
        }
    }
}
