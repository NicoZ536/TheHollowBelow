using System;
using System.Collections.Generic;
using System.IO;
using HollowBelow.Contracts.Settings;
using HollowBelow.Core.Flow;
using HollowBelow.UI.Domain;
using NUnit.Framework;

namespace HollowBelow.UI.Tests
{
    public class ShellTests
    {
        static List<SettingInput> RealSettings()
        {
            var list = new List<SettingInput>();
            foreach (var d in SettingKeys.All)
                list.Add(new SettingInput { key = d.Key, kind = (int)d.Kind, defaultNumber = d.DefaultNumber, min = d.Min, max = d.Max, defaultString = d.DefaultString });
            return list;
        }

        static string Text(string key, string lang) => UiShellStrings.Fallback(key, lang);

        // ------------------------------------------------------------ options from SettingKeys.All

        [Test]
        public void EverySettingKey_HasAnOperableControl()
        {
            var options = OptionsCatalog.Build(RealSettings());
            Assert.AreEqual(SettingKeys.All.Count, options.Count);
            foreach (var o in options)
            {
                Assert.IsTrue(OptionsCatalog.HasRule(o.Key), o.Key + " has no curated rule (generic control would be used)");
                switch (o.Control)
                {
                    case OptionControl.Toggle:
                        Assert.AreEqual(SettingInput.KindBool, o.Kind, o.Key);
                        break;
                    case OptionControl.Slider:
                        Assert.That(o.Kind, Is.EqualTo(SettingInput.KindInt).Or.EqualTo(SettingInput.KindFloat), o.Key);
                        Assert.Less(o.Min, o.Max, o.Key);
                        Assert.That(o.DefaultNumber, Is.InRange(o.Min, o.Max), o.Key);
                        break;
                    case OptionControl.Choice:
                        Assert.IsNotEmpty(o.Choices, o.Key);
                        foreach (var c in o.Choices)
                        {
                            if (c.Text != null) Assert.AreEqual(SettingInput.KindString, o.Kind, o.Key);
                            else Assert.That(c.Number, Is.InRange(o.Min, o.Max), o.Key + " choice out of range");
                        }
                        Assert.GreaterOrEqual(o.ChoiceIndex(o.DefaultNumber, o.DefaultString), 0, o.Key);
                        break;
                    case OptionControl.Action:
                        Assert.IsNotNull(o.ActionValue, o.Key);
                        break;
                }
            }
        }

        [Test]
        public void DefaultChoices_MatchTheRegistryDefaults()
        {
            foreach (var o in OptionsCatalog.Build(RealSettings()))
            {
                if (o.Control != OptionControl.Choice) continue;
                int i = o.ChoiceIndex(o.DefaultNumber, o.DefaultString);
                if (o.Choices[i].Text != null) Assert.AreEqual(o.DefaultString, o.Choices[i].Text, o.Key);
                else Assert.AreEqual(o.DefaultNumber, o.Choices[i].Number, 1e-4f, o.Key);
            }
        }

        [Test]
        public void EveryLabel_HasEnglishAndGermanText()
        {
            var missing = new List<string>();
            foreach (var o in OptionsCatalog.Build(RealSettings()))
            {
                var keys = new List<string> { o.LabelKey };
                foreach (var c in o.Choices) keys.Add(c.LabelKey);
                if (o.Control == OptionControl.Action) keys.Add(o.ActionLabelKey);
                keys.Add("ui.shell.options.page." + o.Page.ToString().ToLowerInvariant());
                foreach (var k in keys)
                    if (string.IsNullOrEmpty(Text(k, "en")) || string.IsNullOrEmpty(Text(k, "de"))) missing.Add(k);
            }
            CollectionAssert.IsEmpty(missing);
        }

        [Test]
        public void VisibilityDependencies_PointAtBoolSettings()
        {
            var options = OptionsCatalog.Build(RealSettings());
            foreach (var o in options)
            {
                if (o.VisibleWhenKey == null) continue;
                Assert.IsTrue(SettingKeys.TryGet(o.VisibleWhenKey, out var dep), o.Key + " depends on unknown " + o.VisibleWhenKey);
                Assert.AreEqual(SettingKind.Bool, dep.Kind, o.Key);
            }
            var custom = options.Find(x => x.Key == SettingKeys.ShadowQuality);
            Assert.IsFalse(custom.IsVisible(k => false));
            Assert.IsTrue(custom.IsVisible(k => k == SettingKeys.CustomEnabled));
            var renderScale = options.Find(x => x.Key == SettingKeys.RenderScale);
            Assert.IsFalse(renderScale.IsVisible(k => k == SettingKeys.AutoQuality), "manual render scale hidden while auto quality is on");
        }

        [Test]
        public void Options_AreGroupedByPage_InCuratedOrder()
        {
            var options = OptionsCatalog.Build(RealSettings());
            for (int i = 1; i < options.Count; i++)
                Assert.LessOrEqual((int)options[i - 1].Page, (int)options[i].Page);
            Assert.AreEqual(OptionPage.Gameplay, options.Find(x => x.Key == SettingKeys.FieldOfView).Page);
            Assert.AreEqual(SettingKeys.QualityTier, options.Find(x => x.Page == OptionPage.Graphics).Key, "quality first");
        }

        [Test]
        public void UnknownFutureKeys_GetGenericControls()
        {
            var options = OptionsCatalog.Build(new List<SettingInput>
            {
                new SettingInput { key = "audio.new_float", kind = SettingInput.KindFloat, min = 0, max = 2, defaultNumber = 1 },
                new SettingInput { key = "a11y.new_bool", kind = SettingInput.KindBool, max = 1 },
                new SettingInput { key = "foo.new_string", kind = SettingInput.KindString, defaultString = "x" },
            });
            Assert.AreEqual(OptionPage.Audio, options[0].Page);
            Assert.AreEqual(OptionControl.Slider, options[0].Control);
            Assert.AreEqual(OptionControl.Toggle, options.Find(o => o.Key == "a11y.new_bool").Control);
            var s = options.Find(o => o.Key == "foo.new_string");
            Assert.AreEqual(OptionControl.Action, s.Control);
            Assert.AreEqual("x", s.ActionValue, "reset to default");
            Assert.AreEqual("New string", UiShellStrings.Humanize(s.LabelKey));
        }

        [Test]
        public void Normalize_SnapsAndClamps()
        {
            var options = OptionsCatalog.Build(RealSettings());
            var scale = options.Find(o => o.Key == SettingKeys.RenderScale);
            Assert.AreEqual(0.75f, scale.Normalize(0.76f), 1e-5f);
            Assert.AreEqual(0.5f, scale.Normalize(0.1f), 1e-5f);
            Assert.AreEqual(scale.DefaultNumber, scale.Normalize(float.NaN));
            var cap = options.Find(o => o.Key == SettingKeys.FrameRateCap);
            Assert.AreEqual(40f, cap.Normalize(43f));
            Assert.AreEqual("75 %", scale.FormatValue(0.75f));
        }

        // ------------------------------------------------------------ navigation

        [Test]
        public void Warning_ComesBeforeMainMenu()
        {
            var n = new ShellNavigator(showWarning: true);
            n.OnGameState(GameState.MainMenu);
            Assert.AreEqual(ShellScreen.Warning, n.Current);
            Assert.AreEqual(ShellIntentKind.None, n.NewGame(false).Kind, "main menu actions blocked behind the warning");
            n.AcknowledgeWarning();
            Assert.AreEqual(ShellScreen.MainMenu, n.Current);
        }

        [Test]
        public void NewGame_AsksOnlyWhenSavesExist()
        {
            var n = new ShellNavigator(false);
            n.OnGameState(GameState.MainMenu);
            Assert.AreEqual(ShellIntentKind.StartNewGame, n.NewGame(false).Kind);
            Assert.AreEqual(ShellIntentKind.None, n.NewGame(true).Kind);
            Assert.AreEqual(ShellScreen.Confirm, n.Current);
            Assert.AreEqual(ConfirmAction.NewGameOverSaves, n.PendingConfirm);
            Assert.AreEqual(ShellIntentKind.StartNewGame, n.Confirm().Kind);
            Assert.AreEqual(ShellScreen.MainMenu, n.Current);
        }

        [Test]
        public void Continue_NeedsASlot()
        {
            var n = new ShellNavigator(false);
            n.OnGameState(GameState.MainMenu);
            Assert.AreEqual(ShellIntentKind.None, n.Continue(null).Kind);
            var i = n.Continue("checkpoint");
            Assert.AreEqual(ShellIntentKind.LoadSlot, i.Kind);
            Assert.AreEqual("checkpoint", i.SlotId);
        }

        [Test]
        public void PauseFlow_OpenOptionsBackResume()
        {
            var n = new ShellNavigator(false);
            n.OnGameState(GameState.Playing);
            Assert.AreEqual(ShellScreen.None, n.Current);
            Assert.IsFalse(n.IsMenuOpen);
            Assert.AreEqual(ShellIntentKind.Pause, n.PauseButton().Kind);
            n.OnGameState(GameState.Paused);
            Assert.AreEqual(ShellScreen.Pause, n.Current);
            n.OpenOptions();
            Assert.AreEqual(ShellScreen.Options, n.Current);
            Assert.AreEqual(ShellIntentKind.None, n.PauseButton().Kind, "Esc in options goes back");
            Assert.AreEqual(ShellScreen.Pause, n.Current);
            Assert.AreEqual(ShellIntentKind.Resume, n.PauseButton().Kind);
            n.OnGameState(GameState.Playing);
            Assert.AreEqual(ShellScreen.None, n.Current);
        }

        [Test]
        public void LoadFromPause_AndMainMenu_AreConfirmed()
        {
            var n = new ShellNavigator(false);
            n.OnGameState(GameState.Paused);
            n.OpenLoad();
            Assert.AreEqual(ShellIntentKind.None, n.LoadSlot("slot_2").Kind);
            Assert.AreEqual(ConfirmAction.LoadFromPause, n.PendingConfirm);
            var i = n.Confirm();
            Assert.AreEqual(ShellIntentKind.LoadSlot, i.Kind);
            Assert.AreEqual("slot_2", i.SlotId);

            n.ReturnToMainMenu();
            Assert.AreEqual(ShellScreen.Confirm, n.Current);
            n.Back();
            Assert.AreEqual(ConfirmAction.None, n.PendingConfirm, "Back cancels the confirmation");
            Assert.AreEqual(ShellIntentKind.None, n.Confirm().Kind);
        }

        [Test]
        public void LoadFromMainMenu_IsImmediate()
        {
            var n = new ShellNavigator(false);
            n.OnGameState(GameState.MainMenu);
            n.OpenLoad();
            Assert.AreEqual(ShellIntentKind.LoadSlot, n.LoadSlot("autosave").Kind);
        }

        [Test]
        public void StateChange_ClosesOverlays_AndLoadingShowsBusy()
        {
            var n = new ShellNavigator(false);
            n.OnGameState(GameState.MainMenu);
            n.OpenOptions();
            n.OnGameState(GameState.Loading);
            Assert.AreEqual(ShellScreen.Busy, n.Current);
            Assert.AreEqual(ShellIntentKind.None, n.PauseButton().Kind);
            n.OnGameState(GameState.Cutscene);
            Assert.IsFalse(n.IsMenuOpen);
            Assert.AreEqual(ShellIntentKind.None, n.PauseButton().Kind, "cutscenes are paused by their owner, not the shell");
        }

        [Test]
        public void Quit_IsConfirmed()
        {
            var n = new ShellNavigator(false);
            n.OnGameState(GameState.MainMenu);
            Assert.AreEqual(ShellIntentKind.None, n.Quit().Kind);
            Assert.AreEqual(ShellIntentKind.Quit, n.Confirm().Kind);
        }

        // ------------------------------------------------------------ strings

        [Test]
        public void Tsv_IsInSyncWithCommittedFile()
        {
            string path = FindRepoFile(Path.Combine("Assets", "_Project", "UI", "Localization", "ui_shell.tsv"));
            Assert.IsNotNull(path, "UI/Localization/ui_shell.tsv missing – run Hollow Below > UI > Generate Theme Assets");
            Assert.AreEqual(UiShellStrings.BuildTsv(), File.ReadAllText(path).Replace("\r\n", "\n"));
        }

        [Test]
        public void Texts_HaveNoTabsOrNewlines_AndBothLanguages()
        {
            foreach (var k in UiShellStrings.Keys)
            {
                foreach (var lang in new[] { "en", "de" })
                {
                    string t = Text(k, lang);
                    Assert.IsFalse(string.IsNullOrEmpty(t), k + " " + lang);
                    Assert.IsFalse(t.Contains("\t") || t.Contains("\n"), k);
                }
                StringAssert.StartsWith("ui.", k);
            }
        }

        [Test]
        public void SlotRows_AreFormatted()
        {
            Assert.AreEqual(("ui.shell.load.slot.manual", "3"), UiShellStrings.SlotTitle("slot_3"));
            Assert.AreEqual("ui.shell.load.slot.autosave", UiShellStrings.SlotTitle("autosave").key);
            Assert.AreEqual("1:05", UiShellStrings.FormatPlaytime(3900));
            Assert.AreEqual("42 min", UiShellStrings.FormatPlaytime(42 * 60 + 5));
            Assert.AreEqual("15.12.2026 22:30", UiShellStrings.FormatSavedAt("2026-12-15T22:30:00Z", TimeZoneInfo.Utc, "de"));
            Assert.AreEqual(string.Empty, UiShellStrings.FormatSavedAt("garbage", TimeZoneInfo.Utc, "en"));
        }

        static string FindRepoFile(string relative)
        {
            foreach (var start in new[] { Directory.GetCurrentDirectory(), AppContext.BaseDirectory })
            {
                var dir = new DirectoryInfo(start);
                while (dir != null)
                {
                    string candidate = Path.Combine(dir.FullName, relative);
                    if (File.Exists(candidate)) return candidate;
                    dir = dir.Parent;
                }
            }
            return null;
        }
    }
}
