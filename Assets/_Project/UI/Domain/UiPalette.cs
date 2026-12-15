using System;
using System.Collections.Generic;

namespace HollowBelow.UI.Domain
{
    /// <summary>sRGB colour with alpha (0..255), engine-free.</summary>
    public readonly struct UiColor : IEquatable<UiColor>
    {
        public readonly byte R, G, B, A;

        public UiColor(byte r, byte g, byte b, byte a = 255)
        {
            R = r; G = g; B = b; A = a;
        }

        public static UiColor Hex(string hex, byte alpha = 255)
        {
            if (hex == null) throw new ArgumentNullException(nameof(hex));
            if (hex.StartsWith("#", StringComparison.Ordinal)) hex = hex.Substring(1);
            if (hex.Length != 6) throw new FormatException("Expected #RRGGBB: " + hex);
            return new UiColor(Convert.ToByte(hex.Substring(0, 2), 16), Convert.ToByte(hex.Substring(2, 2), 16), Convert.ToByte(hex.Substring(4, 2), 16), alpha);
        }

        /// <summary>USS literal: #RRGGBB or rgba(r, g, b, a).</summary>
        public string ToUss()
        {
            if (A == 255) return "#" + R.ToString("X2") + G.ToString("X2") + B.ToString("X2");
            return "rgba(" + R + ", " + G + ", " + B + ", " + (A / 255.0).ToString("0.##", System.Globalization.CultureInfo.InvariantCulture) + ")";
        }

        /// <summary>Alpha-composites this colour over an opaque background.</summary>
        public UiColor Over(UiColor background)
        {
            double a = A / 255.0;
            return new UiColor((byte)Math.Round(R * a + background.R * (1 - a)), (byte)Math.Round(G * a + background.G * (1 - a)),
                (byte)Math.Round(B * a + background.B * (1 - a)));
        }

        /// <summary>WCAG 2.x relative luminance.</summary>
        public double RelativeLuminance()
        {
            return 0.2126 * Lin(R) + 0.7152 * Lin(G) + 0.0722 * Lin(B);
        }

        static double Lin(byte c)
        {
            double v = c / 255.0;
            return v <= 0.04045 ? v / 12.92 : Math.Pow((v + 0.055) / 1.055, 2.4);
        }

        /// <summary>WCAG contrast ratio (1..21) of two opaque colours.</summary>
        public static double ContrastRatio(UiColor a, UiColor b)
        {
            double la = a.RelativeLuminance(), lb = b.RelativeLuminance();
            return (Math.Max(la, lb) + 0.05) / (Math.Min(la, lb) + 0.05);
        }

        public bool Equals(UiColor o) => R == o.R && G == o.G && B == o.B && A == o.A;
        public override bool Equals(object obj) => obj is UiColor c && Equals(c);
        public override int GetHashCode() => (R << 24) | (G << 16) | (B << 8) | A;
        public override string ToString() => ToUss();
    }

    /// <summary>Colour-vision variants selected by a11y.color_blind_mode (0 none, 1 protan, 2 deutan, 3 tritan).</summary>
    public enum ColorVisionMode
    {
        Normal = 0,
        Protanopia = 1,
        Deuteranopia = 2,
        Tritanopia = 3,
    }

    /// <summary>
    /// The single source of the UI colour tokens (docs/systems/ui.md). The USS token file is generated from it
    /// (<see cref="UiThemeStylesheet"/>) and a test asserts that the committed file matches.
    ///
    /// Semantic colours ("danger", "safe", "warning", "info") change per colour-vision mode so the meaning
    /// never depends on a red/green (or blue/yellow) distinction; high contrast raises text/background contrast to ≥ 7:1.
    /// </summary>
    public sealed class UiPalette
    {
        public UiColor Background;        // panels (semi-transparent over the game)
        public UiColor BackgroundElevated;
        public UiColor Border;
        public UiColor TextPrimary;
        public UiColor TextSecondary;
        public UiColor TextDisabled;
        public UiColor Accent;            // focus, selection, interaction prompts
        public UiColor AccentText;        // text on accent
        public UiColor Danger;
        public UiColor Warning;
        public UiColor Safe;
        public UiColor Info;
        public UiColor PromptBackground;
        public UiColor PromptText;
        public UiColor SubtitleBackground;

        /// <summary>The world behind HUD/menus is dark; contrast is checked against panels composited over this.</summary>
        public static readonly UiColor WorldBackdrop = UiColor.Hex("#000000");

        public static UiPalette Create(ColorVisionMode mode, bool highContrast)
        {
            var p = new UiPalette
            {
                Background = UiColor.Hex("#0B0D10", 224),
                BackgroundElevated = UiColor.Hex("#171B21", 240),
                Border = UiColor.Hex("#3A3F46"),
                TextPrimary = UiColor.Hex("#E8E4DC"),
                TextSecondary = UiColor.Hex("#ADA89E"),
                TextDisabled = UiColor.Hex("#7A766E"),
                Accent = UiColor.Hex("#C9A86A"),        // aged brass
                AccentText = UiColor.Hex("#14110B"),
                Danger = UiColor.Hex("#D2564A"),
                Warning = UiColor.Hex("#D89B3C"),
                Safe = UiColor.Hex("#7FB08C"),
                Info = UiColor.Hex("#86A9C8"),
                PromptBackground = UiColor.Hex("#0B0D10", 200),
                PromptText = UiColor.Hex("#E8E4DC"),
                SubtitleBackground = UiColor.Hex("#000000", 153),
            };

            switch (mode)
            {
                // Okabe–Ito based, distinguishable for the respective dichromacy (checked by simulation in tests).
                case ColorVisionMode.Protanopia:
                case ColorVisionMode.Deuteranopia:
                    p.Danger = UiColor.Hex("#E36C1F");   // vermillion/orange
                    p.Warning = UiColor.Hex("#F0D65A");  // yellow
                    p.Safe = UiColor.Hex("#3E9BE0");     // blue
                    p.Info = UiColor.Hex("#B8B8F0");
                    break;
                case ColorVisionMode.Tritanopia:
                    p.Danger = UiColor.Hex("#E0484B");   // red
                    p.Warning = UiColor.Hex("#E89AC7");  // pink
                    p.Safe = UiColor.Hex("#3FB6A8");     // teal
                    p.Info = UiColor.Hex("#C8C8C8");
                    break;
            }

            if (highContrast)
            {
                p.Background = UiColor.Hex("#000000", 242);
                p.BackgroundElevated = UiColor.Hex("#0A0A0A", 250);
                p.Border = UiColor.Hex("#FFFFFF");
                p.TextPrimary = UiColor.Hex("#FFFFFF");
                p.TextSecondary = UiColor.Hex("#E6E6E6");
                p.TextDisabled = UiColor.Hex("#A6A6A6");
                p.Accent = UiColor.Hex("#FFD54A");
                p.AccentText = UiColor.Hex("#000000");
                p.PromptBackground = UiColor.Hex("#000000", 250);
                p.PromptText = UiColor.Hex("#FFFFFF");
                p.SubtitleBackground = UiColor.Hex("#000000", 230);
            }
            return p;
        }

        /// <summary>Token name → colour, in stable order (USS custom properties without the leading "--hb-color-").</summary>
        public IEnumerable<KeyValuePair<string, UiColor>> Tokens()
        {
            yield return new KeyValuePair<string, UiColor>("bg", Background);
            yield return new KeyValuePair<string, UiColor>("bg-elevated", BackgroundElevated);
            yield return new KeyValuePair<string, UiColor>("border", Border);
            yield return new KeyValuePair<string, UiColor>("text", TextPrimary);
            yield return new KeyValuePair<string, UiColor>("text-secondary", TextSecondary);
            yield return new KeyValuePair<string, UiColor>("text-disabled", TextDisabled);
            yield return new KeyValuePair<string, UiColor>("accent", Accent);
            yield return new KeyValuePair<string, UiColor>("accent-text", AccentText);
            yield return new KeyValuePair<string, UiColor>("danger", Danger);
            yield return new KeyValuePair<string, UiColor>("warning", Warning);
            yield return new KeyValuePair<string, UiColor>("safe", Safe);
            yield return new KeyValuePair<string, UiColor>("info", Info);
            yield return new KeyValuePair<string, UiColor>("prompt-bg", PromptBackground);
            yield return new KeyValuePair<string, UiColor>("prompt-text", PromptText);
            yield return new KeyValuePair<string, UiColor>("subtitle-bg", SubtitleBackground);
        }
    }
}
