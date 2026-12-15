using System;
using System.Collections.Generic;
using System.Linq;
using HollowBelow.Narrative.Core;
using NUnit.Framework;

namespace HollowBelow.Tests
{
    public class HollowScriptParserTests
    {
        private const string Sample = @"
@chapter CH02
# comment
=== ch02_canteen_speaker
@context Canteen speaker.
@channel vox_speaker
@priority high
SFX sfx_speaker_pop
VOX_TEO ch02_canteen_010 (Ada's voice, too slow): You came.
WAIT 1.2
ADA ch02_canteen_011: That's not plugged in: really.
MUSIC unease
EVENT door_unlock_l1_canteen
CHOICE timeout=6 default=ch02_canteen_c3
  * ch02_canteen_c1 ""Who is this?"" -> ch02_canteen_who
  * ch02_canteen_c3 ""[Say nothing]"" -> ch02_canteen_silent
END

=== ch02_canteen_who
@context Ada asks.
@channel vox_speaker
SET teo_trust -= 1
GOTO ch02_canteen_silent

=== ch02_canteen_silent
@context Silence.
@channel vox_speaker
SET teo_trust += 1
IF teo_trust >= 1 GOTO ch02_canteen_who
";

        [Test]
        public void ParsesAllStatementTypes()
        {
            var script = HollowScriptParser.Parse(Sample, "sample.hollow");
            Assert.That(script.Diagnostics.Where(d => d.IsError), Is.Empty, string.Join("\n", script.Diagnostics));
            Assert.That(script.FileMetadata["chapter"], Is.EqualTo("CH02"));
            Assert.That(script.Sequences.Count, Is.EqualTo(3));
            var seq = script.Sequences[0];
            Assert.That(seq.Channel, Is.EqualTo("vox_speaker"));
            Assert.That(seq.Priority, Is.EqualTo("high"));
            Assert.That(seq.Commands.Select(c => c.Type), Is.EqualTo(new[]
            {
                ScriptCommandType.Sfx, ScriptCommandType.Line, ScriptCommandType.Wait, ScriptCommandType.Line,
                ScriptCommandType.Music, ScriptCommandType.Event, ScriptCommandType.Choice
            }));
            var line = seq.Commands[1];
            Assert.That(line.Speaker, Is.EqualTo("VOX_TEO"));
            Assert.That(line.Direction, Is.EqualTo("Ada's voice, too slow"));
            Assert.That(line.Text, Is.EqualTo("You came."));
            Assert.That(seq.Commands[3].Text, Is.EqualTo("That's not plugged in: really."), "colons inside text survive");
            var choice = seq.Commands[6];
            Assert.That(choice.ChoiceTimeout, Is.EqualTo(6f));
            Assert.That(choice.ChoiceDefault, Is.EqualTo("ch02_canteen_c3"));
            Assert.That(choice.Options.Select(o => o.TargetSequence), Is.EqualTo(new[] { "ch02_canteen_who", "ch02_canteen_silent" }));
        }

        [TestCase("=== Bad-Id\n@context x\n@channel world", "Invalid sequence id")]
        [TestCase("ADA x_001: hi", "outside of a sequence")]
        [TestCase("=== a\n@context x\n@channel world\nWAIT abc", "WAIT needs seconds")]
        [TestCase("=== a\n@context x\n@channel world\nMUSIC disco", "Unknown music state")]
        [TestCase("=== a\n@context x\n@channel world\nSET x += true", "needs an integer")]
        [TestCase("=== a\n@context x\n@channel world\nCHOICE timeout=3\n* c1 \"A\" -> a\nEND", "needs default")]
        [TestCase("=== a\n@context x\n@channel world\nCHOICE\n* c1 \"A\" -> a", "not closed")]
        [TestCase("=== a\n@context x\n@channel world\nCHOICE default=zz\n* c1 \"A\" -> a\nEND", "not one of its options")]
        [TestCase("=== a\n@channel world", "missing @context")]
        [TestCase("=== a\n@context x\n@channel telepathy", "unknown channel")]
        [TestCase("=== a\n@context x\n@channel world\nADA no colon here", "Malformed dialogue line")]
        [TestCase("=== a\n@context x\n@channel world\nEND", "END without CHOICE")]
        public void ReportsErrorsWithLineNumbers(string text, string expected)
        {
            var script = HollowScriptParser.Parse(text, "bad.hollow");
            var errors = script.Diagnostics.Where(d => d.IsError).ToList();
            Assert.That(errors, Is.Not.Empty);
            Assert.That(errors.Any(e => e.Message.Contains(expected)), Is.True, string.Join("\n", errors));
            Assert.That(errors.All(e => e.Line >= 1 && e.Source == "bad.hollow"));
        }

        [Test]
        public void LibraryDetectsDuplicatesUnknownSpeakersAndMissingTargets()
        {
            var lib = new ScriptLibrary();
            lib.AddText("=== a\n@context x\n@channel world\nADA l_001: one\nGHOST l_002: two\nGOTO nowhere", "one.hollow");
            lib.AddText("=== a\n@context x\n@channel world\nADA l_001: dup", "two.hollow");
            lib.Validate(new HashSet<string> { "ADA" });
            var messages = string.Join("\n", lib.Diagnostics.Select(d => d.Message));
            Assert.That(messages, Does.Contain("Duplicate sequence id 'a'"));
            Assert.That(messages, Does.Contain("Unknown speaker 'GHOST'"));
            Assert.That(messages, Does.Contain("'nowhere' does not exist"));
        }
    }

    public class DialogueRunnerTests
    {
        private static (DialogueRunner runner, NarrativeState state) Build(string text)
        {
            var lib = new ScriptLibrary();
            lib.AddText(text, "t.hollow");
            lib.Validate(null);
            Assert.That(lib.HasErrors, Is.False, string.Join("\n", lib.Diagnostics));
            var state = new NarrativeState();
            return (new DialogueRunner(lib, state), state);
        }

        [Test]
        public void RunsLinesHandlesLogicAndChoices()
        {
            var (runner, state) = Build(@"
=== start
@context c
@channel world
ADA s_001: Hello.
SET teo_trust += 2
IF teo_trust >= 2 GOTO trusted
ADA s_002: never

=== trusted
@context c
@channel world
CHOICE
* c_a ""Yes"" -> yes
* c_b ""No"" -> no
END

=== yes
@context c
@channel world
SET final_choice = cut_hum
ADA y_001: Yes.

=== no
@context c
@channel world
ADA n_001: No.
");
            runner.Start("start");
            var a = runner.Next();
            Assert.That(a.Type, Is.EqualTo(DialogueActionType.Line));
            Assert.That(a.Command.LineId, Is.EqualTo("s_001"));
            var choice = runner.Next();
            Assert.That(choice.Type, Is.EqualTo(DialogueActionType.Choice));
            Assert.That(state.GetInt("teo_trust"), Is.EqualTo(2));
            Assert.Throws<InvalidOperationException>(() => runner.Next());
            runner.Choose("c_a");
            var yes = runner.Next();
            Assert.That(yes.Command.LineId, Is.EqualTo("y_001"));
            Assert.That(state.GetSymbol("final_choice"), Is.EqualTo("cut_hum"));
            Assert.That(runner.Next().Type, Is.EqualTo(DialogueActionType.End));
            Assert.That(runner.IsRunning, Is.False);
            Assert.That(runner.Visited, Is.EqualTo(new[] { "start", "trusted", "yes" }));
        }

        [Test]
        public void TimedChoiceFallsBackToDefault()
        {
            var (runner, _) = Build(@"
=== q
@context c
@channel world
CHOICE timeout=5 default=c_quiet
* c_talk ""Talk"" -> talk
* c_quiet ""[Say nothing]"" -> quiet
END
=== talk
@context c
@channel world
ADA t_001: Talk.
=== quiet
@context c
@channel world
ADA q_001: ...
");
            runner.Start("q");
            Assert.That(runner.Next().Type, Is.EqualTo(DialogueActionType.Choice));
            runner.ChooseDefault();
            Assert.That(runner.Next().Command.LineId, Is.EqualTo("q_001"));
        }

        [Test]
        public void EndlessLoopsAreDetected()
        {
            var (runner, _) = Build("=== a\n@context c\n@channel world\nGOTO b\n=== b\n@context c\n@channel world\nGOTO a");
            runner.Start("a");
            Assert.Throws<InvalidOperationException>(() => runner.Next());
        }

        [Test]
        public void UnknownChoiceIsRejected()
        {
            var (runner, _) = Build("=== a\n@context c\n@channel world\nCHOICE\n* c1 \"x\" -> a\nEND");
            runner.Start("a");
            runner.Next();
            Assert.Throws<ArgumentException>(() => runner.Choose("nope"));
        }
    }

    public class NarrativeStateTests
    {
        [Test]
        public void DefaultsComparisonsAndEffects()
        {
            var state = new NarrativeState();
            Assert.That(state.GetInt("orlik_tapes"), Is.EqualTo(0));
            Assert.That(state.GetBool("lotte_met"), Is.False);
            state.ApplyEffect("evidence_arbiter+=1");
            state.ApplyEffect("evidence_arbiter += 2");
            state.ApplyEffect("hanna_letter_opened=true");
            Assert.That(state.GetInt("evidence_arbiter"), Is.EqualTo(3));
            Assert.That(state.Evaluate("hanna_letter_opened==true"), Is.True);
            Assert.That(state.Evaluate("evidence_arbiter>=4"), Is.False);
            Assert.That(state.Evaluate(""), Is.True);
            Assert.Throws<FormatException>(() => state.Evaluate("evidence arbiter"));
            Assert.Throws<FormatException>(() => state.ApplyEffect("x+=true"));
        }

        [Test]
        public void ExportImportRoundTrip()
        {
            var state = new NarrativeState();
            state.Set("final_choice", StoryValue.FromSymbol("tell_them"));
            state.Set("teo_trust", StoryValue.FromInt(3));
            state.Set("lotte_met", StoryValue.FromBool(true));
            var copy = new NarrativeState();
            copy.Import(state.Export());
            Assert.That(copy.GetSymbol("final_choice"), Is.EqualTo("tell_them"));
            Assert.That(copy.GetInt("teo_trust"), Is.EqualTo(3));
            Assert.That(copy.GetBool("lotte_met"), Is.True);
        }

        [TestCase("take_center", 6, true, 3, Ending.Choir)]
        [TestCase("cut_hum", 4, false, 0, Ending.Record)]
        [TestCase("cut_hum", 3, true, 3, Ending.Silence)]
        [TestCase("tell_them", 0, true, 2, Ending.RoomTone)]
        [TestCase("tell_them", 5, true, 1, Ending.Record)]
        [TestCase("tell_them", 0, false, 3, Ending.Silence)]
        public void EndingResolution(string choice, int evidence, bool reconstructed, int trust, Ending expected)
        {
            var state = new NarrativeState();
            state.Set(NarrativeState.FinalChoice, StoryValue.FromSymbol(choice));
            state.Set(NarrativeState.EvidenceArbiter, StoryValue.FromInt(evidence));
            state.Set(NarrativeState.OrlikReconstructed, StoryValue.FromBool(reconstructed));
            state.Set(NarrativeState.TeoTrust, StoryValue.FromInt(trust));
            Assert.That(EndingResolver.Resolve(state), Is.EqualTo(expected));
        }
    }

    public class SubtitleFormatterTests
    {
        [Test]
        public void WrapsAtWordBoundaries()
        {
            var rows = SubtitleFormatter.Wrap("Metal. Left. Three metres. Not a footstep. Something heavier, dragged slowly over salt.");
            Assert.That(rows.All(r => r.Length <= SubtitleFormatter.MaxCharsPerRow));
            Assert.That(string.Join(" ", rows), Is.EqualTo("Metal. Left. Three metres. Not a footstep. Something heavier, dragged slowly over salt."));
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
            var rows = SubtitleFormatter.Wrap("KESSLER_A_read_corpus_0001_0002_0003_0004_0005_0006.wav");
            Assert.That(rows.All(r => r.Length <= SubtitleFormatter.MaxCharsPerRow));
        }

        [Test]
        public void EstimatesPlausibleDurations()
        {
            Assert.That(SubtitleFormatter.EstimateDuration("Okay."), Is.EqualTo(SubtitleFormatter.MinPageSeconds).Within(0.5f));
            float longer = SubtitleFormatter.EstimateDuration("You're already listening to this twice. You always listen twice.");
            Assert.That(longer, Is.InRange(3f, 7f));
        }

        [Test]
        public void CaptionsNeverClaimCertaintyForUncertainSounds()
        {
            Assert.That(SubtitleFormatter.Caption("Footsteps", "behind", false), Is.EqualTo("[Footsteps — behind]"));
            Assert.That(SubtitleFormatter.Caption("[Footsteps]", "behind", true), Is.EqualTo("[Footsteps?]"));
        }
    }

    public class DocumentAndJsonTests
    {
        [Test]
        public void ParsesFrontMatter()
        {
            const string text = "---\nid: doc_ch02_test\ntype: email   # comment\ntitle: \"RE: ghost #footsteps\"\nauthor: Malik Osei\ndate: 2025-03-14\nchapter: CH02\nlocation: L1_staff_quarters_06\ntags: [evidence, teo]\nsets: [evidence_arbiter+=1]\n---\nFrom: Malik\n\nBody.";
            var diagnostics = new List<ScriptDiagnostic>();
            var doc = NarrativeDocumentParser.Parse(text, "doc.md", diagnostics);
            Assert.That(diagnostics, Is.Empty, string.Join("\n", diagnostics));
            Assert.That(doc.Title, Is.EqualTo("RE: ghost #footsteps"));
            Assert.That(doc.Type, Is.EqualTo("email"));
            Assert.That(doc.Tags, Is.EqualTo(new[] { "evidence", "teo" }));
            Assert.That(doc.Effects, Is.EqualTo(new[] { "evidence_arbiter+=1" }));
            Assert.That(doc.Body, Does.StartWith("From: Malik"));
        }

        [Test]
        public void ReportsMissingFields()
        {
            var diagnostics = new List<ScriptDiagnostic>();
            NarrativeDocumentParser.Parse("---\nid: doc_x\n---\nBody", "x.md", diagnostics);
            Assert.That(diagnostics.Count(d => d.Message.Contains("Missing required field")), Is.EqualTo(6));
        }

        [Test]
        public void MiniJsonParsesAndRejects()
        {
            var obj = (Dictionary<string, object>)MiniJson.Parse("{\"a\": [1, 2.5, true, null, \"x\\n\\u0041\"], \"b\": {}}");
            var list = (List<object>)obj["a"];
            Assert.That(list[0], Is.EqualTo(1.0));
            Assert.That(list[2], Is.EqualTo(true));
            Assert.That(list[3], Is.Null);
            Assert.That(list[4], Is.EqualTo("x\nA"));
            Assert.Throws<FormatException>(() => MiniJson.Parse("{\"a\": 1,}"));
            Assert.Throws<FormatException>(() => MiniJson.Parse("{\"a\": 1} x"));
            Assert.Throws<FormatException>(() => MiniJson.Parse("{\"a\": 1, \"a\": 2}"));
        }

        [Test]
        public void TerminalDefinitionParsesTreeAndChecksLogin()
        {
            const string json = @"{
  ""id"": ""term_test"", ""chapter"": ""CH02"", ""location"": ""L1_reception"", ""header"": ""SITE K"",
  ""login"": { ""user"": ""frontdesk"", ""password"": ""7014"", ""hint_doc"": ""doc_ch02_house_rules"" },
  ""root"": [
    { ""type"": ""folder"", ""label"": ""Mail"", ""children"": [ { ""type"": ""document"", ""label"": ""x"", ""doc"": ""doc_a"" } ] },
    { ""type"": ""action"", ""label"": ""Open"", ""event"": ""lift_gate_open"", ""once"": true, ""requires"": ""orlik_tapes>=7"" },
    { ""type"": ""dialogue"", ""label"": ""Talk"", ""sequence"": ""ch04_teo_talk"" }
  ]
}";
            var def = TerminalDefinition.FromJson(json);
            Assert.That(def.AllNodes().Count(), Is.EqualTo(4));
            Assert.That(def.CheckLogin("FRONTDESK", "7014"), Is.True);
            Assert.That(def.CheckLogin("frontdesk", "4107"), Is.False);
            var action = def.AllNodes().First(n => n.Type == TerminalNodeType.Action);
            Assert.That(action.Once, Is.True);
            Assert.That(action.Requires, Is.EqualTo("orlik_tapes>=7"));
        }

        [Test]
        public void SpeakerRevealChangesDisplayName()
        {
            var speakers = SpeakerRegistry.FromJson("{\"speakers\":[{\"id\":\"VOX_TEO\",\"display\":\"Ada?\",\"revealedDisplay\":\"VOX (Teo)\",\"revealFlag\":\"vox_source_revealed\"}]}");
            var state = new NarrativeState();
            Assert.That(speakers["VOX_TEO"].DisplayName(state), Is.EqualTo("Ada?"));
            state.Set("vox_source_revealed", StoryValue.FromBool(true));
            Assert.That(speakers["VOX_TEO"].DisplayName(state), Is.EqualTo("VOX (Teo)"));
        }
    }
}
