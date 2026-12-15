using System;
using System.Globalization;
using System.Text;

namespace HollowBelow.UI.Domain
{
    /// <summary>
    /// Accessibility rules of the UI theme (R-08): which USS classes a themed root carries for the current a11y settings,
    /// and how the UI scale maps to the panel. Class names are public API for every session that builds UI on the theme.
    /// </summary>
    public static class UiThemeRules
    {
        public const string RootClass = "hb-root";
        public const string HighContrastClass = "hb-high-contrast";
        public const string ReduceMotionClass = "hb-reduce-motion";
        public const string ProtanClass = "hb-cvd-protan";
        public const string DeutanClass = "hb-cvd-deutan";
        public const string TritanClass = "hb-cvd-tritan";

        /// <summary>a11y.ui_scale range (SettingKeys).</summary>
        public const float MinUiScale = 0.8f, MaxUiScale = 1.5f;

        /// <summary>Reference resolution of all layouts; 16:10 panels (MacBook Neo 2408×1506) match on height.</summary>
        public const int ReferenceWidth = 1920, ReferenceHeight = 1080;
        public const float MatchWidthOrHeight = 1f;

        public static float ClampUiScale(float scale) =>
            float.IsNaN(scale) ? 1f : scale < MinUiScale ? MinUiScale : scale > MaxUiScale ? MaxUiScale : scale;

        public static ColorVisionMode ColorVision(int colorBlindMode) =>
            colorBlindMode < 0 || colorBlindMode > 3 ? ColorVisionMode.Normal : (ColorVisionMode)colorBlindMode;

        /// <summary>Whether <paramref name="className"/> must be enabled on a themed root for these settings.</summary>
        public static bool ClassEnabled(string className, bool highContrast, ColorVisionMode mode, bool reduceMotion)
        {
            switch (className)
            {
                case RootClass: return true;
                case HighContrastClass: return highContrast;
                case ReduceMotionClass: return reduceMotion;
                case ProtanClass: return mode == ColorVisionMode.Protanopia;
                case DeutanClass: return mode == ColorVisionMode.Deuteranopia;
                case TritanClass: return mode == ColorVisionMode.Tritanopia;
                default: return false;
            }
        }

        /// <summary>All classes the theme manages (toggled allocation-free with EnableInClassList).</summary>
        public static readonly string[] ManagedClasses = { RootClass, HighContrastClass, ReduceMotionClass, ProtanClass, DeutanClass, TritanClass };
    }

    /// <summary>
    /// Generates the token style sheet (UI/Theme/HB_Tokens.uss) from <see cref="UiPalette"/> plus typography and spacing
    /// tokens. The committed file must equal <see cref="BuildTokens"/> (test), so colours have a single source.
    /// </summary>
    public static class UiThemeStylesheet
    {
        /// <summary>Font sizes in px at the 1080p reference resolution.</summary>
        public static readonly (string name, int px)[] FontSizes =
        {
            ("caption", 18), ("body", 22), ("prompt", 22), ("subtitle", 28), ("title", 34), ("display", 52),
        };

        public static readonly (string name, int px)[] Spacing = { ("1", 4), ("2", 8), ("3", 12), ("4", 16), ("5", 24), ("6", 32), ("7", 48) };

        public static string BuildTokens()
        {
            var sb = new StringBuilder();
            sb.Append("/* THE HOLLOW BELOW – UI theme tokens. GENERATED from HollowBelow.UI.Domain.UiPalette/UiThemeStylesheet –\n");
            sb.Append("   do not edit by hand; run \"Hollow Below/UI/Generate Theme Assets\" (docs/systems/ui.md). */\n\n");

            var normal = UiPalette.Create(ColorVisionMode.Normal, false);
            sb.Append(":root {\n");
            foreach (var t in normal.Tokens()) Line(sb, "--hb-color-" + t.Key, t.Value.ToUss());
            foreach (var f in FontSizes) Line(sb, "--hb-font-" + f.name, f.px + "px");
            foreach (var s in Spacing) Line(sb, "--hb-space-" + s.name, s.px + "px");
            Line(sb, "--hb-radius", "3px");
            Line(sb, "--hb-border-width", "1px");
            Line(sb, "--hb-focus-width", "2px");
            Line(sb, "--hb-transition", "0.15s");
            sb.Append("}\n");

            Variant(sb, "." + UiThemeRules.HighContrastClass, normal, UiPalette.Create(ColorVisionMode.Normal, true),
                "--hb-border-width", "2px", "--hb-focus-width", "3px");
            Variant(sb, "." + UiThemeRules.ProtanClass, normal, UiPalette.Create(ColorVisionMode.Protanopia, false));
            Variant(sb, "." + UiThemeRules.DeutanClass, normal, UiPalette.Create(ColorVisionMode.Deuteranopia, false));
            Variant(sb, "." + UiThemeRules.TritanClass, normal, UiPalette.Create(ColorVisionMode.Tritanopia, false));
            sb.Append("\n.").Append(UiThemeRules.ReduceMotionClass).Append(" {\n");
            Line(sb, "--hb-transition", "0s");
            sb.Append("}\n");
            return sb.ToString();
        }

        static void Variant(StringBuilder sb, string selector, UiPalette baseline, UiPalette variant, params string[] extra)
        {
            sb.Append('\n').Append(selector).Append(" {\n");
            using (var a = baseline.Tokens().GetEnumerator())
            using (var b = variant.Tokens().GetEnumerator())
            {
                while (a.MoveNext() && b.MoveNext())
                    if (!a.Current.Value.Equals(b.Current.Value)) Line(sb, "--hb-color-" + b.Current.Key, b.Current.Value.ToUss());
            }
            for (int i = 0; i + 1 < extra.Length; i += 2) Line(sb, extra[i], extra[i + 1]);
            sb.Append("}\n");
        }

        static void Line(StringBuilder sb, string name, string value) =>
            sb.Append("    ").Append(name).Append(": ").Append(value).Append(";\n");
    }

    /// <summary>Colour-vision simulation (Machado, Oliveira & Fernandes 2009, severity 1.0) and CIE Lab ΔE for tests/tools.</summary>
    public static class ColorVisionSimulation
    {
        static readonly double[,] Protan = { { 0.152286, 1.052583, -0.204868 }, { 0.114503, 0.786281, 0.099216 }, { -0.003882, -0.048116, 1.051998 } };
        static readonly double[,] Deutan = { { 0.367322, 0.860646, -0.227968 }, { 0.280085, 0.672501, 0.047413 }, { -0.011820, 0.042940, 0.968881 } };
        static readonly double[,] Tritan = { { 1.255528, -0.076749, -0.178779 }, { -0.078411, 0.930809, 0.147602 }, { 0.004733, 0.691367, 0.303900 } };

        public static UiColor Simulate(UiColor c, ColorVisionMode mode)
        {
            double[,] m = mode == ColorVisionMode.Protanopia ? Protan : mode == ColorVisionMode.Deuteranopia ? Deutan
                        : mode == ColorVisionMode.Tritanopia ? Tritan : null;
            if (m == null) return c;
            double r = ToLinear(c.R), g = ToLinear(c.G), b = ToLinear(c.B);
            double nr = m[0, 0] * r + m[0, 1] * g + m[0, 2] * b;
            double ng = m[1, 0] * r + m[1, 1] * g + m[1, 2] * b;
            double nb = m[2, 0] * r + m[2, 1] * g + m[2, 2] * b;
            return new UiColor(ToSrgb(nr), ToSrgb(ng), ToSrgb(nb), c.A);
        }

        /// <summary>CIE76 colour difference.</summary>
        public static double DeltaE(UiColor a, UiColor b)
        {
            Lab(a, out double l1, out double a1, out double b1);
            Lab(b, out double l2, out double a2, out double b2);
            return Math.Sqrt((l1 - l2) * (l1 - l2) + (a1 - a2) * (a1 - a2) + (b1 - b2) * (b1 - b2));
        }

        static void Lab(UiColor c, out double l, out double a, out double b)
        {
            double r = ToLinear(c.R), g = ToLinear(c.G), bl = ToLinear(c.B);
            double x = (0.4124 * r + 0.3576 * g + 0.1805 * bl) / 0.95047;
            double y = 0.2126 * r + 0.7152 * g + 0.0722 * bl;
            double z = (0.0193 * r + 0.1192 * g + 0.9505 * bl) / 1.08883;
            double fx = F(x), fy = F(y), fz = F(z);
            l = 116 * fy - 16;
            a = 500 * (fx - fy);
            b = 200 * (fy - fz);
        }

        static double F(double t) => t > 0.008856 ? Math.Pow(t, 1.0 / 3.0) : 7.787 * t + 16.0 / 116.0;
        static double ToLinear(byte c) { double v = c / 255.0; return v <= 0.04045 ? v / 12.92 : Math.Pow((v + 0.055) / 1.055, 2.4); }
        static byte ToSrgb(double v)
        {
            v = v < 0 ? 0 : v > 1 ? 1 : v;
            double s = v <= 0.0031308 ? v * 12.92 : 1.055 * Math.Pow(v, 1 / 2.4) - 0.055;
            return (byte)Math.Round(s * 255);
        }
    }
}
