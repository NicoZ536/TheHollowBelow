using System;
using System.IO;
using HollowBelow.UI.Domain;
using NUnit.Framework;

namespace HollowBelow.UI.Tests
{
    public class ThemeTests
    {
        static readonly ColorVisionMode[] Modes = { ColorVisionMode.Normal, ColorVisionMode.Protanopia, ColorVisionMode.Deuteranopia, ColorVisionMode.Tritanopia };

        static UiColor Panel(UiPalette p) => p.Background.Over(UiPalette.WorldBackdrop);

        [Test]
        public void TextContrast_MeetsWcag_InEveryVariant()
        {
            foreach (var mode in Modes)
            foreach (bool hc in new[] { false, true })
            {
                var p = UiPalette.Create(mode, hc);
                string ctx = mode + (hc ? " high contrast" : "");
                double required = hc ? 7.0 : 4.5;
                Assert.GreaterOrEqual(UiColor.ContrastRatio(p.TextPrimary, Panel(p)), required, ctx + " text");
                Assert.GreaterOrEqual(UiColor.ContrastRatio(p.TextSecondary, Panel(p)), hc ? 7.0 : 4.5, ctx + " secondary text");
                Assert.GreaterOrEqual(UiColor.ContrastRatio(p.AccentText, p.Accent), required, ctx + " text on accent");
                Assert.GreaterOrEqual(UiColor.ContrastRatio(p.PromptText, p.PromptBackground.Over(UiPalette.WorldBackdrop)), required, ctx + " prompt");
                // Non-text UI components (WCAG 1.4.11): ≥ 3:1 against the panel.
                foreach (var c in new[] { p.Accent, p.Danger, p.Warning, p.Safe, p.Info })
                    Assert.GreaterOrEqual(UiColor.ContrastRatio(c, Panel(p)), 3.0, ctx + " semantic " + c);
            }
        }

        [Test]
        public void SemanticColours_StayDistinguishable_ForEachColourVisionMode()
        {
            foreach (var mode in new[] { ColorVisionMode.Protanopia, ColorVisionMode.Deuteranopia, ColorVisionMode.Tritanopia })
            {
                var p = UiPalette.Create(mode, false);
                var danger = ColorVisionSimulation.Simulate(p.Danger, mode);
                var safe = ColorVisionSimulation.Simulate(p.Safe, mode);
                var warning = ColorVisionSimulation.Simulate(p.Warning, mode);
                Assert.Greater(ColorVisionSimulation.DeltaE(danger, safe), 30, mode + " danger vs safe");
                Assert.Greater(ColorVisionSimulation.DeltaE(danger, warning), 20, mode + " danger vs warning");
                Assert.Greater(ColorVisionSimulation.DeltaE(safe, warning), 20, mode + " safe vs warning");
            }
        }

        [Test]
        public void ColourVisionVariants_ImproveOnDefaultPalette()
        {
            var normal = UiPalette.Create(ColorVisionMode.Normal, false);
            foreach (var mode in new[] { ColorVisionMode.Protanopia, ColorVisionMode.Deuteranopia })
            {
                var v = UiPalette.Create(mode, false);
                double before = ColorVisionSimulation.DeltaE(ColorVisionSimulation.Simulate(normal.Danger, mode), ColorVisionSimulation.Simulate(normal.Safe, mode));
                double after = ColorVisionSimulation.DeltaE(ColorVisionSimulation.Simulate(v.Danger, mode), ColorVisionSimulation.Simulate(v.Safe, mode));
                Assert.Greater(after, before * 1.5, mode.ToString());
            }
        }

        [Test]
        public void ClassRules_FollowSettings()
        {
            Assert.IsTrue(UiThemeRules.ClassEnabled(UiThemeRules.RootClass, false, ColorVisionMode.Normal, false));
            Assert.IsTrue(UiThemeRules.ClassEnabled(UiThemeRules.HighContrastClass, true, ColorVisionMode.Normal, false));
            Assert.IsFalse(UiThemeRules.ClassEnabled(UiThemeRules.HighContrastClass, false, ColorVisionMode.Normal, false));
            Assert.IsTrue(UiThemeRules.ClassEnabled(UiThemeRules.DeutanClass, false, ColorVisionMode.Deuteranopia, false));
            Assert.IsFalse(UiThemeRules.ClassEnabled(UiThemeRules.ProtanClass, false, ColorVisionMode.Deuteranopia, false));
            Assert.IsTrue(UiThemeRules.ClassEnabled(UiThemeRules.ReduceMotionClass, false, ColorVisionMode.Normal, true));
            Assert.AreEqual(ColorVisionMode.Normal, UiThemeRules.ColorVision(7));
            Assert.AreEqual(ColorVisionMode.Tritanopia, UiThemeRules.ColorVision(3));
            Assert.AreEqual(0.8f, UiThemeRules.ClampUiScale(0.1f));
            Assert.AreEqual(1.5f, UiThemeRules.ClampUiScale(9f));
            Assert.AreEqual(1f, UiThemeRules.ClampUiScale(float.NaN));
        }

        [Test]
        public void GeneratedTokens_MatchCommittedStylesheet()
        {
            string path = FindRepoFile(Path.Combine("Assets", "_Project", "UI", "Theme", "HB_Tokens.uss"));
            string committed = File.ReadAllText(path).Replace("\r\n", "\n");
            Assert.AreEqual(UiThemeStylesheet.BuildTokens(), committed,
                "HB_Tokens.uss is out of date – run Hollow Below/UI/Generate Theme Assets");
        }

        [Test]
        public void Tokens_ContainEveryVariantSelector()
        {
            string uss = UiThemeStylesheet.BuildTokens();
            foreach (var c in new[] { UiThemeRules.HighContrastClass, UiThemeRules.ProtanClass, UiThemeRules.DeutanClass, UiThemeRules.TritanClass, UiThemeRules.ReduceMotionClass })
                StringAssert.Contains("." + c + " {", uss);
            StringAssert.Contains("--hb-color-danger", uss);
            StringAssert.Contains("--hb-font-body: 22px;", uss);
        }

        static string FindRepoFile(string relative)
        {
            var dir = new DirectoryInfo(Directory.GetCurrentDirectory());
            while (dir != null)
            {
                string candidate = Path.Combine(dir.FullName, relative);
                if (File.Exists(candidate)) return candidate;
                dir = dir.Parent;
            }
            dir = new DirectoryInfo(AppDomain.CurrentDomain.BaseDirectory);
            while (dir != null)
            {
                string candidate = Path.Combine(dir.FullName, relative);
                if (File.Exists(candidate)) return candidate;
                dir = dir.Parent;
            }
            Assert.Fail("not found: " + relative);
            return null;
        }
    }
}
