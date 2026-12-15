using System;
using System.Collections.Generic;
using System.Linq;
using HollowBelow.Core.Save;
using HollowBelow.Story.Domain;
using NUnit.Framework;

namespace HollowBelow.Story.Tests
{
    public class HollowScriptParserTests
    {
        private const string Sample = @"
@zone zone.z1_test
# comment
=== seq.test_speaker
@context Speaker on the wall.
@channel pa
@priority high
SFX sfx.speaker_pop
CHAR_A sub.test_speaker_010 (too slow, warm): You came.
de: Du bist gekommen.
WAIT 1.2
CHAR_B sub.test_speaker_011: That's not plugged in: really.
de: Das ist nicht eingesteckt: wirklich.
MUSIC unease
EVENT event.z1_door_unlock
BEAT beat.test_reached
AUTOSAVE beat.test_reached
STRESS 0.15
DISTORT resonance_shift 0.6 3.5
CHOICE timeout=6 default=choice.test_silent
  * choice.test_who ""Who is this?"" ""Wer ist da?"" -> seq.test_who
  * choice.test_silent ""[Say nothing]"" -> seq.test_silent
  de: ""[Nichts sagen]""
END

=== seq.test_who
@context Asks.
@channel world
SET counter.trust -= 1
GOTO seq.test_silent

=== seq.test_silent
@context Silence.
@channel world
SET counter.trust += 1
SET flag.silent = true
IF counter.trust >= 1 GOTO seq.test_who
";

        [Test]
        public void ParsesAllStatementTypesAndBothLanguages()
        {
            var script = HollowScriptParser.Parse(Sample, "sample.hollow");
            Assert.That(script.Diagnostics.Where(d => d.IsError), Is.Empty, string.Join("\n", script.Diagnostics));
            Assert.That(script.FileMetadata["zone"], Is.EqualTo("zone.z1_test"));
            Assert.That(script.Sequences.Count, Is.EqualTo(3));
            var seq = script.Sequences[0];
            Assert.That(seq.Channel, Is.EqualTo("pa"));
            Assert.That(seq.Commands.Select(c => c.Type), Is.EqualTo(new[]
            {
                ScriptCommandType.Sfx, ScriptCommandType.Line, ScriptCommandType.Wait, ScriptCommandType.Line,
                ScriptCommandType.Music, ScriptCommandType.Event, ScriptCommandType.Beat, ScriptCommandType.Autosave,
                ScriptCommandType.Stress, ScriptCommandType.Distort, ScriptCommandType.Choice
            }));
            var line = seq.Commands[1];
            Assert.That(line.Speaker, Is.EqualTo("CHAR_A"));
            Assert.That(line.Direction, Is.EqualTo("too slow, warm"));
            Assert.That(line.TextEn, Is.EqualTo("You came."));
            Assert.That(line.TextDe, Is.EqualTo("Du bist gekommen."));
            Assert.That(seq.Commands[3].TextEn, Is.EqualTo("That's not plugged in: really."), "colons inside text survive");
            Assert.That(seq.Commands[8].Number, Is.EqualTo(0.15f).Within(1e-5f));
            Assert.That(seq.Commands[9].Argument, Is.EqualTo("resonance_shift"));
            Assert.That(seq.Commands[9].Duration, Is.EqualTo(3.5f).Within(1e-5f));
            var choice = seq.Commands[10];
            Assert.That(choice.ChoiceTimeout, Is.EqualTo(6f));
            Assert.That(choice.Options[0].TextDe, Is.EqualTo("Wer ist da?"));
            Assert.That(choice.Options[1].TextDe, Is.EqualTo("[Nichts sagen]"), "de: line after an option");
        }

        [TestCase("=== Bad\n@context x\n@channel world", "Invalid sequence id")]
        [TestCase("=== seq_without_category\n@context x\n@channel world", "Invalid sequence id")]
        [TestCase("A sub.x_001: hi", "outside of a sequence")]
        [TestCase("=== seq.a\n@context x\n@channel world\nWAIT abc", "WAIT needs seconds")]
        [TestCase("=== seq.a\n@context x\n@channel world\nMUSIC disco", "Unknown music state")]
        [TestCase("=== seq.a\n@context x\n@channel world\nSET flag.x += 1", "can only be set to true or false")]
        [TestCase("=== seq.a\n@context x\n@channel world\nSET counter.x = true", "needs an integer")]
        [TestCase("=== seq.a\n@context x\n@channel world\nSET teo_trust = 1", "is not a story variable")]
        [TestCase("=== seq.a\n@context x\n@channel world\nSFX door_open", "audio cue id")]
        [TestCase("=== seq.a\n@context x\n@channel world\nDISTORT wobble 0.5 2", "DISTORT syntax")]
        [TestCase("=== seq.a\n@context x\n@channel world\nCHOICE timeout=3\n* choice.c1 \"A\" -> seq.a\nEND", "needs default")]
        [TestCase("=== seq.a\n@context x\n@channel world\nCHOICE\n* choice.c1 \"A\" -> seq.a", "not closed")]
        [TestCase("=== seq.a\n@context x\n@channel world\nCHOICE default=choice.zz\n* choice.c1 \"A\" -> seq.a\nEND", "not one of its options")]
        [TestCase("=== seq.a\n@channel world", "missing @context")]
        [TestCase("=== seq.a\n@context x\n@channel telepathy", "unknown channel")]
        [TestCase("=== seq.a\n@context x\n@channel world\nA no colon here", "Malformed dialogue line")]
        [TestCase("=== seq.a\n@context x\n@channel world\nA line_001: wrong id", "must be sub.")]
        [TestCase("=== seq.a\n@context x\n@channel world\nde: orphan", "must directly follow")]
        [TestCase("=== seq.a\n@context x\n@channel world\nEND", "END without CHOICE")]
        [TestCase("=== seq.a\n@context x\n@channel world\n@requires tapes>3", "@requires")]
        [TestCase("=== seq.a\n@context x\n@channel world\n@on_interact Door 1", "@on_interact")]
        [TestCase("=== seq.a\n@context x\n@channel world\n@on_puzzle flag.x", "@on_puzzle")]
        [TestCase("=== seq.a\n@context x\n@channel world\n@on_flag counter.x", "@on_flag")]
        public void ReportsErrorsWithLineNumbers(string text, string expected)
        {
            var script = HollowScriptParser.Parse(text, "bad.hollow");
            var errors = script.Diagnostics.Where(d => d.IsError).ToList();
            Assert.That(errors, Is.Not.Empty);
            Assert.That(errors.Any(e => e.Message.Contains(expected)), Is.True, string.Join("\n", errors));
            Assert.That(errors.All(e => e.Line >= 1 && e.Source == "bad.hollow"));
        }

        [Test]
        public void AcceptsStartConditionsAndInteractTriggers()
        {
            var script = HollowScriptParser.Parse(
                "=== seq.a\n@context x\n@channel world\n@on_interact interact.z4_reel_shelf\n@requires counter.orlik_tapes>=3\nWAIT 0.5",
                "ok.hollow");
            Assert.That(script.Diagnostics.Where(d => d.IsError), Is.Empty, string.Join("\n", script.Diagnostics));
            var state = new StoryState();
            Assert.That(state.Evaluate(script.Sequences[0].Get("requires")), Is.False);
            state.ApplyEffect("counter.orlik_tapes+=3");
            Assert.That(state.Evaluate(script.Sequences[0].Get("requires")), Is.True);
        }

        [Test]
        public void LibraryDetectsDuplicatesUnknownSpeakersMissingTargetsAndTranslations()
        {
            var lib = new ScriptLibrary();
            lib.AddText("=== seq.a\n@context x\n@channel world\nA sub.l_001: one\nde: eins\nGHOST sub.l_002: two\nGOTO seq.nowhere", "one.hollow");
            lib.AddText("=== seq.a\n@context x\n@channel world\nA sub.l_001: dup\nde: dup", "two.hollow");
            lib.Validate(new HashSet<string> { "A" });
            var messages = string.Join("\n", lib.Diagnostics.Select(d => d.Message));
            Assert.That(messages, Does.Contain("Duplicate sequence id 'seq.a'"));
            Assert.That(messages, Does.Contain("Unknown speaker 'GHOST'"));
            Assert.That(messages, Does.Contain("'seq.nowhere' does not exist"));
            Assert.That(messages, Does.Contain("'sub.l_002' has no German translation"));
        }
    }

    public class DialogueRunnerTests
    {
        private static (DialogueRunner runner, StoryState state) Build(string text)
        {
            var lib = new ScriptLibrary();
            lib.AddText(text, "t.hollow");
            lib.Validate(null);
            var errors = lib.Diagnostics.Where(d => d.IsError && !d.Message.Contains("German")).ToList();
            Assert.That(errors, Is.Empty, string.Join("\n", errors));
            var state = new StoryState();
            return (new DialogueRunner(lib, state), state);
        }

        [Test]
        public void RunsLinesHandlesLogicAndChoices()
        {
            var (runner, state) = Build(@"
=== seq.start
@context c
@channel world
A sub.s_001: Hello.
SET counter.trust += 2
IF counter.trust >= 2 GOTO seq.trusted
A sub.s_002: never

=== seq.trusted
@context c
@channel world
CHOICE
* choice.c_a ""Yes"" -> seq.yes
* choice.c_b ""No"" -> seq.no
END

=== seq.yes
@context c
@channel world
SET flag.said_yes = true
BEAT beat.test_yes
A sub.y_001: Yes.

=== seq.no
@context c
@channel world
A sub.n_001: No.
");
            runner.Start("seq.start");
            var a = runner.Next();
            Assert.That(a.Type, Is.EqualTo(DialogueActionType.Line));
            Assert.That(a.Command.LineId, Is.EqualTo("sub.s_001"));
            var choice = runner.Next();
            Assert.That(choice.Type, Is.EqualTo(DialogueActionType.Choice));
            Assert.That(state.GetCounter("counter.trust"), Is.EqualTo(2));
            Assert.Throws<InvalidOperationException>(() => runner.Next());
            runner.Choose("choice.c_a");
            Assert.That(runner.Next().Type, Is.EqualTo(DialogueActionType.Beat));
            Assert.That(runner.Next().Command.LineId, Is.EqualTo("sub.y_001"));
            Assert.That(state.GetFlag("flag.said_yes"), Is.True);
            Assert.That(runner.Next().Type, Is.EqualTo(DialogueActionType.End));
            Assert.That(runner.IsRunning, Is.False);
            Assert.That(runner.Visited, Is.EqualTo(new[] { "seq.start", "seq.trusted", "seq.yes" }));
        }

        [Test]
        public void TimedChoiceFallsBackToDefault()
        {
            var (runner, _) = Build(@"
=== seq.q
@context c
@channel world
CHOICE timeout=5 default=choice.quiet
* choice.talk ""Talk"" -> seq.talk
* choice.quiet ""[Say nothing]"" -> seq.quiet
END
=== seq.talk
@context c
@channel world
A sub.t_001: Talk.
=== seq.quiet
@context c
@channel world
A sub.q_001: ...
");
            runner.Start("seq.q");
            Assert.That(runner.Next().Type, Is.EqualTo(DialogueActionType.Choice));
            runner.ChooseDefault();
            Assert.That(runner.Next().Command.LineId, Is.EqualTo("sub.q_001"));
        }

        [Test]
        public void EndlessLoopsAreDetected()
        {
            var (runner, _) = Build("=== seq.a\n@context c\n@channel world\nGOTO seq.b\n=== seq.b\n@context c\n@channel world\nGOTO seq.a");
            runner.Start("seq.a");
            Assert.Throws<InvalidOperationException>(() => runner.Next());
        }

        [Test]
        public void UnknownChoiceIsRejected()
        {
            var (runner, _) = Build("=== seq.a\n@context c\n@channel world\nCHOICE\n* choice.c1 \"x\" -> seq.a\nEND");
            runner.Start("seq.a");
            runner.Next();
            Assert.Throws<ArgumentException>(() => runner.Choose("choice.nope"));
        }
    }

    public class StoryStateTests
    {
        [Test]
        public void FlagsCountersConditionsAndEffects()
        {
            var state = new StoryState();
            var changes = new List<string>();
            state.FlagChanged += (id, v) => changes.Add(id + "=" + v);
            Assert.That(state.GetCounter("counter.shards"), Is.EqualTo(0));
            Assert.That(state.GetFlag("flag.met_lotte"), Is.False);
            state.ApplyEffect("counter.shards+=1");
            state.ApplyEffect("counter.shards += 2");
            state.ApplyEffect("flag.met_lotte=true");
            state.ApplyEffect("flag.met_lotte=true");
            Assert.That(changes, Is.EqualTo(new[] { "flag.met_lotte=True" }), "no event when value unchanged");
            Assert.That(state.GetCounter("counter.shards"), Is.EqualTo(3));
            Assert.That(state.Evaluate("flag.met_lotte==true"), Is.True);
            Assert.That(state.Evaluate("counter.shards>=4"), Is.False);
            Assert.That(state.Evaluate(""), Is.True);
            Assert.Throws<FormatException>(() => state.Evaluate("shards>=1"));
            Assert.Throws<FormatException>(() => state.ApplyEffect("flag.x+=1"));
            Assert.Throws<ArgumentException>(() => state.SetFlag("counter.x", true));
        }

        [Test]
        public void SaveRoundTripThroughCoreSaveSection()
        {
            var state = new StoryState();
            state.SetFlag("flag.met_lotte", true);
            state.SetCounter("counter.trust", 3);
            var section = new SaveSection(state.SaveVersion);
            state.Capture(section);

            var restored = new StoryState();
            restored.SetFlag("flag.stale", true);
            restored.Restore(section);
            Assert.That(restored.GetFlag("flag.met_lotte"), Is.True);
            Assert.That(restored.GetCounter("counter.trust"), Is.EqualTo(3));
            Assert.That(restored.GetFlag("flag.stale"), Is.False, "restore replaces state");

            restored.Restore(SaveSection.Empty);
            Assert.That(restored.Flags.Count + restored.Counters.Count, Is.EqualTo(0), "version 0 resets to defaults");
        }
    }

    public class EndingResolverTests
    {
        [TestCase("take", 6, true, 3, Ending.Choir)]
        [TestCase("cut", 4, false, 0, Ending.Record)]
        [TestCase("cut", 3, true, 3, Ending.Silence)]
        [TestCase("tell", 0, true, 2, Ending.RoomTone)]
        [TestCase("tell", 5, true, 1, Ending.Record)]
        [TestCase("tell", 0, false, 3, Ending.Silence)]
        public void Resolution(string choice, int evidence, bool reconstructed, int trust, Ending expected)
        {
            var state = new StoryState();
            state.SetFlag(choice == "take" ? EndingResolver.ChoseTakeCenter : choice == "tell" ? EndingResolver.ChoseTellThem : EndingResolver.ChoseCutHum, true);
            state.SetCounter(EndingResolver.EvidenceArbiter, evidence);
            state.SetFlag(EndingResolver.OrlikReconstructed, reconstructed);
            state.SetCounter(EndingResolver.TeoTrust, trust);
            Assert.That(EndingResolver.Resolve(state), Is.EqualTo(expected));
        }
    }

    public class ChapterCouplingFloorTests
    {
        [Test]
        public void FloorsRiseTowardsTheFinale()
        {
            Assert.That(ChapterCouplingFloors.For("chapter.ch00_playback"), Is.EqualTo(0f));
            Assert.That(ChapterCouplingFloors.For("chapter.ch03_quiet_rooms"), Is.LessThan(ChapterCouplingFloors.For("chapter.ch05_engram_k7")));
            Assert.That(ChapterCouplingFloors.For("chapter.ch07_choir"), Is.EqualTo(0.6f));
            Assert.That(ChapterCouplingFloors.For("unknown"), Is.EqualTo(0f));
        }
    }

    public class ContentRoutingTests
    {
        [Test]
        public void MapsRecordingsAndFirstTimeFlags()
        {
            Assert.That(ContentRouting.TryMapRecording("vo.ch02_log_teo_recipe", out var seq) && seq == "seq.ch02_log_teo_recipe");
            Assert.That(ContentRouting.TryMapRecording("seq.orlik_fragment_1", out var same) && same == "seq.orlik_fragment_1");
            Assert.That(ContentRouting.TryMapRecording("doc.x", out _), Is.False);
            Assert.That(ContentRouting.FirstReadFlag("doc.ch02_house_rules"), Is.EqualTo("flag.read.ch02_house_rules"));
            Assert.That(ContentRouting.FirstHeardFlag("seq.orlik_fragment_3"), Is.EqualTo("flag.heard.orlik_fragment_3"));
            Assert.That(HollowScriptParser.IsId(ContentRouting.FirstReadFlag("doc.ch02_house_rules"), "flag"));
            Assert.Throws<ArgumentException>(() => ContentRouting.FirstReadFlag("seq.x"));
        }
    }

    public class TextRevealTests
    {
        [Test]
        public void RevealsMonotonicallyAndStably()
        {
            const string text = "No. No, I'm alone. Only the television.";
            Assert.That(TextReveal.Mask(text, 0f, 7).Replace("·", ""), Does.Not.Contain("television"));
            Assert.That(TextReveal.Mask(text, 1f, 7), Is.EqualTo(text));
            Assert.That(TextReveal.Mask(text, 0.5f, 7), Is.EqualTo(TextReveal.Mask(text, 0.5f, 7)), "deterministic");
            int Hidden(string s) { int n = 0; foreach (char c in s) if (c == TextReveal.Hidden) n++; return n; }
            Assert.That(Hidden(TextReveal.Mask(text, 0.8f, 7)), Is.LessThanOrEqualTo(Hidden(TextReveal.Mask(text, 0.3f, 7))));
            Assert.That(TextReveal.Mask(text, 0f, 7).Length, Is.EqualTo(text.Length));
            Assert.That(TextReveal.Mask(text, 0f, 7)[2], Is.EqualTo('.'), "punctuation stays visible");
        }
    }

    public class SubtitleFormatterTests
    {
        [Test]
        public void WrapsAtWordBoundaries()
        {
            const string text = "Metal. Left. Three metres. Not a footstep. Something heavier, dragged slowly over salt.";
            var rows = SubtitleFormatter.Wrap(text);
            Assert.That(rows.All(r => r.Length <= SubtitleFormatter.MaxCharsPerRow));
            Assert.That(string.Join(" ", rows), Is.EqualTo(text));
        }

        [Test]
        public void PaginatesIntoTwoRowPagesWithMinimumDuration()
        {
            string text = string.Join(" ", Enumerable.Repeat("Four thousand two hundred files of my own voice.", 4));
            var pages = SubtitleFormatter.Paginate(text, 2f);
            Assert.That(pages.Count, Is.GreaterThan(1));
            Assert.That(pages.All(p => p.Text.Split('\n').Length <= SubtitleFormatter.MaxRows));
            Assert.That(pages.All(p => p.Duration >= SubtitleFormatter.MinPageSeconds));
            for (int i = 1; i < pages.Count; i++) Assert.That(pages[i].StartOffset, Is.EqualTo(pages[i - 1].StartOffset + pages[i - 1].Duration).Within(1e-4f));
        }

        [Test]
        public void HardSplitsOverlongTokens()
        {
            var rows = SubtitleFormatter.Wrap("READ_corpus_0001_0002_0003_0004_0005_0006_0007.wav");
            Assert.That(rows.All(r => r.Length <= SubtitleFormatter.MaxCharsPerRow));
        }

        [Test]
        public void EstimatesPlausibleDurations()
        {
            Assert.That(SubtitleFormatter.EstimateDuration("Okay."), Is.EqualTo(SubtitleFormatter.MinPageSeconds).Within(0.5f));
            Assert.That(SubtitleFormatter.EstimateDuration("You're already listening to this twice. You always listen twice."), Is.InRange(3f, 7f));
        }

        [Test]
        public void CaptionsNeverClaimCertaintyForUncertainSounds()
        {
            Assert.That(SubtitleFormatter.Caption("Footsteps", "behind", false), Is.EqualTo("[Footsteps — behind]"));
            Assert.That(SubtitleFormatter.Caption("[Footsteps]", "behind", true), Is.EqualTo("[Footsteps?]"));
        }
    }

    public class DocumentAndLocalizationTests
    {
        private const string Doc = "---\nid: doc.z1_test\ntype: email   # comment\ntitle_en: \"RE: ghost #footsteps\"\ntitle_de: \"AW: Geisterschritte\"\nauthor: Malik Osei\ndate: 2025-03-14\nzone: zone.z1_test\nlocation: staff_room_06\ntags: [evidence, teo]\nsets: [counter.evidence+=1]\n---\n[en]\nFrom: Malik\n\nBody.\n[de]\nVon: Malik\n\nText.";

        [Test]
        public void ParsesBilingualDocument()
        {
            var diagnostics = new List<ScriptDiagnostic>();
            var doc = NarrativeDocumentParser.Parse(Doc, "doc.md", diagnostics);
            Assert.That(diagnostics, Is.Empty, string.Join("\n", diagnostics));
            Assert.That(doc.TitleEn, Is.EqualTo("RE: ghost #footsteps"));
            Assert.That(doc.TitleDe, Is.EqualTo("AW: Geisterschritte"));
            Assert.That(doc.Tags, Is.EqualTo(new[] { "evidence", "teo" }));
            Assert.That(doc.Effects, Is.EqualTo(new[] { "counter.evidence+=1" }));
            Assert.That(doc.BodyEn, Does.StartWith("From: Malik"));
            Assert.That(doc.BodyDe, Does.StartWith("Von: Malik"));
        }

        [Test]
        public void ReportsMissingFieldsAndLanguages()
        {
            var diagnostics = new List<ScriptDiagnostic>();
            NarrativeDocumentParser.Parse("---\nid: doc.x\n---\n[en]\nBody", "x.md", diagnostics);
            Assert.That(diagnostics.Count(d => d.Message.Contains("Missing required field")), Is.EqualTo(7));
            Assert.That(diagnostics.Any(d => d.Message.Contains("German body")), Is.True);
        }

        [Test]
        public void TableFallbackRulesAndValidation()
        {
            var table = new LocalizationTable();
            table.AddTsv("key\ten\tde\n# comment\nui.menu.continue\tContinue\tFortsetzen\nui.menu.only_en\tOnly English\t\nui.menu.multi\tLine one\\nLine two\tZeile eins\\nZeile zwei\n", "ui.tsv");
            Assert.That(table.Diagnostics, Is.Empty, string.Join("\n", table.Diagnostics));
            Assert.That(table.TryGet("de", "ui.menu.continue", out var de) && de == "Fortsetzen");
            Assert.That(table.TryGet("de", "ui.menu.only_en", out var fallback) && fallback == "Only English", "falls back to English");
            Assert.That(table.TryGet("en", "ui.menu.multi", out var multi) && multi == "Line one\nLine two");
            Assert.That(table.TryGet("de", "ui.missing", out _), Is.False);
            Assert.That(table.FindMissingTranslations(), Is.EqualTo(new[] { "ui.menu.only_en [de]" }));
        }

        [Test]
        public void TableRejectsBadKeysDuplicatesAndBadRows()
        {
            var table = new LocalizationTable();
            table.AddTsv("key\ten\tde\nBad Key\ta\tb\nui.a\tx\ty\nui.a\tx\ty\nui.b\tonly two cells\n", "ui.tsv");
            var messages = string.Join("\n", table.Diagnostics.Select(d => d.Message));
            Assert.That(messages, Does.Contain("Invalid localization key"));
            Assert.That(messages, Does.Contain("Duplicate localization key 'ui.a'"));
            Assert.That(messages, Does.Contain("Expected 3 tab-separated cells"));
        }

        [Test]
        public void ScriptsAndDocumentsFeedTheTable()
        {
            var lib = new ScriptLibrary();
            lib.AddText("=== seq.a\n@context x\n@channel world\nA sub.a_001: Hi.\nde: Hallo.\nCHOICE\n* choice.a_yes \"Yes\" \"Ja\" -> seq.a\nEND", "a.hollow");
            var table = new LocalizationTable();
            table.AddScripts(lib);
            table.AddDocument(NarrativeDocumentParser.Parse(Doc, "doc.md", null), "doc.md");
            Assert.That(table.TryGetExact("de", "sub.a_001", out var line) && line == "Hallo.");
            Assert.That(table.TryGetExact("de", "choice.a_yes", out var yes) && yes == "Ja");
            Assert.That(table.TryGetExact("de", "doc.z1_test.title", out var title) && title == "AW: Geisterschritte");
            Assert.That(table.Contains("doc.z1_test.body"));
        }
    }

    public class TerminalModelTests
    {
        private const string Json = @"{
  ""id"": ""term.z2_test"", ""location"": ""l1_reception"", ""header"": ""SITE K"",
  ""login"": { ""user"": ""frontdesk"", ""password"": ""7014"", ""hint_doc"": ""doc.ch02_house_rules"" },
  ""root"": [
    { ""type"": ""folder"", ""label_en"": ""Mail"", ""label_de"": ""Post"", ""children"": [ { ""type"": ""document"", ""label_en"": ""x"", ""label_de"": ""x"", ""doc"": ""doc.ch02_a"" } ] },
    { ""type"": ""action"", ""label_en"": ""Assemble"", ""label_de"": ""Zusammensetzen"", ""effect"": ""flag.orlik_reconstructed=true"", ""requires"": ""counter.orlik_tapes>=7"" },
    { ""type"": ""action"", ""label_en"": ""Patch"", ""label_de"": ""Patchen"", ""effect"": ""flag.patched=true"", ""requires_puzzle"": ""puzzle.z4_vox_patchbay"" },
    { ""type"": ""dialogue"", ""label_en"": ""Talk"", ""label_de"": ""Sprechen"", ""sequence"": ""seq.ch04_teo_talk"" },
    { ""type"": ""text"", ""label_en"": ""Log"", ""label_de"": ""Protokoll"", ""text_en"": ""EN"", ""text_de"": ""DE"" }
  ]
}";

        [Test]
        public void ParsesBilingualTreeAndChecksLogin()
        {
            var def = TerminalDefinition.FromJson(Json);
            Assert.That(def.AllNodes().Count(), Is.EqualTo(6));
            Assert.That(def.CheckLogin("FRONTDESK", "7014"), Is.True);
            Assert.That(def.CheckLogin("frontdesk", "4107"), Is.False);
            Assert.That(def.Root[0].Label("de"), Is.EqualTo("Post"));
            Assert.That(def.Root[4].Text("en"), Is.EqualTo("EN"));
        }

        [Test]
        public void SessionHandlesLoginNavigationConditionsAndPuzzles()
        {
            var state = new StoryState();
            bool puzzleSolved = false;
            var session = new TerminalSession(TerminalDefinition.FromJson(Json), new StoryTerminalWorld(state, id => puzzleSolved), false);
            Assert.That(session.Open(0, out _), Is.EqualTo(TerminalOpenResult.NotLoggedIn));
            for (int i = 0; i < 3; i++) Assert.That(session.TryLogin("frontdesk", "wrong"), Is.False);
            Assert.That(session.ShowHint, Is.True);
            Assert.That(session.TryLogin("frontdesk", "7014"), Is.True);

            Assert.That(session.Open(0, out _), Is.EqualTo(TerminalOpenResult.EnteredFolder));
            Assert.That(session.Open(0, out var doc), Is.EqualTo(TerminalOpenResult.ShowDocument));
            Assert.That(doc.DocumentId, Is.EqualTo("doc.ch02_a"));
            Assert.That(session.Back(), Is.True);
            Assert.That(session.Back(), Is.False);

            Assert.That(session.Open(1, out _), Is.EqualTo(TerminalOpenResult.ActionBlocked), "needs 7 tapes");
            state.SetCounter("counter.orlik_tapes", 7);
            Assert.That(session.Open(1, out _), Is.EqualTo(TerminalOpenResult.ActionExecuted));
            Assert.That(state.GetFlag("flag.orlik_reconstructed"), Is.True);
            Assert.That(session.Open(1, out _), Is.EqualTo(TerminalOpenResult.ActionAlreadyDone));

            Assert.That(session.Open(2, out _), Is.EqualTo(TerminalOpenResult.ActionBlocked), "puzzle via IPuzzleQuery");
            puzzleSolved = true;
            Assert.That(session.Open(2, out _), Is.EqualTo(TerminalOpenResult.ActionExecuted));
            Assert.That(session.Open(3, out var dialogue), Is.EqualTo(TerminalOpenResult.StartDialogue));
            Assert.That(dialogue.SequenceId, Is.EqualTo("seq.ch04_teo_talk"));
            Assert.That(session.Open(9, out _), Is.EqualTo(TerminalOpenResult.InvalidIndex));
        }

        [Test]
        public void RejectsMalformedTerminals()
        {
            Assert.That(() => TerminalDefinition.FromJson("{\"id\":\"term.x\"}"), Throws.InstanceOf<FormatException>());
            Assert.That(() => TerminalDefinition.FromJson("{\"id\":\"x\",\"root\":[]}"), Throws.InstanceOf<FormatException>(), "id must be term.*");
            Assert.That(() => TerminalDefinition.FromJson("{\"id\":\"term.x\",\"root\":[{\"type\":\"teleport\",\"label_en\":\"a\",\"label_de\":\"b\"}]}"), Throws.InstanceOf<FormatException>());
            Assert.That(() => TerminalDefinition.FromJson("{\"id\":\"term.x\",\"root\":[{\"type\":\"action\",\"label_en\":\"a\",\"label_de\":\"b\",\"effect\":\"open the door\"}]}"), Throws.InstanceOf<FormatException>());
        }
    }
}
