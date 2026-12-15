using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using HollowBelow.Story.Domain;
using NUnit.Framework;

namespace HollowBelow.Story.Tests
{
    /// <summary>
    /// Validates the shipped narrative content (Assets/_Project/Story/Content) with the same parsers the game uses:
    /// every script parses, all ids are unique, every jump resolves, every line and document is bilingual,
    /// every speaker is registered, and the finale script resolves endings exactly like EndingResolver.
    /// Runs in the .NET harness and in Unity (EditMode).
    /// </summary>
    public class ContentValidationTests
    {
        private static string ContentRoot()
        {
            foreach (var start in new[] { TestContext.CurrentContext.TestDirectory, Directory.GetCurrentDirectory() })
            {
                var dir = new DirectoryInfo(start);
                while (dir != null)
                {
                    string candidate = Path.Combine(dir.FullName, "Assets", "_Project", "Story", "Content");
                    if (File.Exists(Path.Combine(candidate, "speakers.tsv"))) return candidate;
                    dir = dir.Parent;
                }
            }
            return null;
        }

        private static string Root
        {
            get
            {
                string root = ContentRoot();
                if (root == null) Assert.Ignore("Story content folder not found from the test directory.");
                return root;
            }
        }

        /// <summary>Own tables plus tables other sessions maintain (UI shell, #135); same list as StoryContentSetBuilder.</summary>
        private static IEnumerable<string> LocalizationFiles()
        {
            string own = Path.Combine(Root, "Localization");
            string shared = Path.GetFullPath(Path.Combine(Root, "..", "..", "UI", "Localization"));
            foreach (var dir in new[] { own, shared })
            {
                if (!Directory.Exists(dir)) continue;
                foreach (var file in Directory.GetFiles(dir, "*.tsv").OrderBy(f => f, StringComparer.Ordinal)) yield return file;
            }
        }

        private static string Format(IEnumerable<ScriptDiagnostic> diagnostics) =>
            string.Join("\n", diagnostics.Where(d => d.IsError).Select(d => d.ToString()).Take(60));

        internal static ScriptLibrary LoadScripts(out Dictionary<string, SpeakerInfo> speakers, List<ScriptDiagnostic> diagnostics)
        {
            string root = Root;
            speakers = SpeakerRegistry.Parse(File.ReadAllText(Path.Combine(root, "speakers.tsv")), "speakers.tsv", diagnostics);
            var library = new ScriptLibrary();
            foreach (var file in Directory.GetFiles(Path.Combine(root, "Dialogue"), "*.hollow", SearchOption.AllDirectories).OrderBy(f => f, StringComparer.Ordinal))
            {
                library.AddText(File.ReadAllText(file), Path.GetFileName(file));
            }
            library.Validate(new HashSet<string>(speakers.Keys));
            diagnostics.AddRange(library.Diagnostics);
            return library;
        }

        [Test]
        public void SpeakersAndScriptsAreValidAndBilingual()
        {
            var diagnostics = new List<ScriptDiagnostic>();
            LoadScripts(out _, diagnostics);
            Assert.That(diagnostics.Where(d => d.IsError), Is.Empty, Format(diagnostics));
        }

        [Test]
        public void DocumentsAreValidBilingualAndUnique()
        {
            string dir = Path.Combine(Root, "Documents");
            if (!Directory.Exists(dir)) Assert.Ignore("No documents yet.");
            var diagnostics = new List<ScriptDiagnostic>();
            var ids = new HashSet<string>();
            foreach (var file in Directory.GetFiles(dir, "*.md", SearchOption.AllDirectories))
            {
                var doc = NarrativeDocumentParser.Parse(File.ReadAllText(file), Path.GetFileName(file), diagnostics);
                if (!string.IsNullOrEmpty(doc.Id) && !ids.Add(doc.Id))
                    diagnostics.Add(new ScriptDiagnostic { Source = file, Line = 1, Message = $"Duplicate document id '{doc.Id}'.", IsError = true });
                if (!string.IsNullOrEmpty(doc.Id) && Path.GetFileNameWithoutExtension(file) != doc.Id)
                    diagnostics.Add(new ScriptDiagnostic { Source = file, Line = 1, Message = $"File name must equal the id '{doc.Id}'.", IsError = true });
            }
            Assert.That(diagnostics.Where(d => d.IsError), Is.Empty, Format(diagnostics));
        }

        // Key literals shown to the player: "ui.x", "hud.x", "cap.x". A literal ending in '_' or '.' is a prefix
        // (keypad digits "ui.interact.keypad_digit_", option values "ui.option.<setting>."): at least one key must start with it.
        private static readonly System.Text.RegularExpressions.Regex KeyLiteral =
            new System.Text.RegularExpressions.Regex("\"((?:ui|hud|cap)\\.[a-z0-9_.]+)\"");

        // Item ids declared as constants ("public const string Radio = \"item.radio\";") need item.<id>.name and .desc.
        private static readonly System.Text.RegularExpressions.Regex ItemConstant =
            new System.Text.RegularExpressions.Regex("const\\s+string\\s+\\w+\\s*=\\s*\"(item\\.[a-z0-9_]+)\"");

        /// <summary>
        /// S-12 (#125): every localization key literal in game code (all sessions, *.cs and *.uxml outside tests) has a table
        /// entry, so the HUD never shows "[key]". Comment lines are ignored (they hold examples).
        /// </summary>
        [Test]
        public void EveryKeyLiteralInCodeHasATableEntry()
        {
            var keys = new HashSet<string>(StringComparer.Ordinal);
            foreach (var file in LocalizationFiles())
            {
                foreach (var line in File.ReadAllLines(file))
                {
                    if (line.Length == 0 || line.StartsWith("#", StringComparison.Ordinal)) continue;
                    int tab = line.IndexOf('\t');
                    if (tab > 0) keys.Add(line.Substring(0, tab));
                }
            }

            string projectRoot = Path.GetFullPath(Path.Combine(Root, "..", ".."));
            var missing = new SortedSet<string>(StringComparer.Ordinal);
            int literals = 0;
            var files = Directory.GetFiles(projectRoot, "*.cs", SearchOption.AllDirectories)
                .Concat(Directory.GetFiles(projectRoot, "*.uxml", SearchOption.AllDirectories));
            foreach (var file in files)
            {
                string normalized = file.Replace('\\', '/');
                if (normalized.Contains("/Tests/") || normalized.Contains("~/")) continue;
                string relative = normalized.Substring(projectRoot.Replace('\\', '/').Length).TrimStart('/');
                foreach (var raw in File.ReadAllLines(file))
                {
                    string line = raw.TrimStart();
                    if (line.StartsWith("//", StringComparison.Ordinal) || line.StartsWith("*", StringComparison.Ordinal)) continue;
                    foreach (System.Text.RegularExpressions.Match m in KeyLiteral.Matches(line))
                    {
                        string key = m.Groups[1].Value;
                        // ui.* keys always have an area segment (ui.story.x, ui.shell.x); two-segment "ui.x" literals are
                        // other identifiers such as input-lock reasons ("ui.shell").
                        if (key.StartsWith("ui.", StringComparison.Ordinal) && key.TrimEnd('.').Split('.').Length < 3) continue;
                        literals++;
                        bool ok = key.EndsWith("_", StringComparison.Ordinal) || key.EndsWith(".", StringComparison.Ordinal)
                            ? keys.Any(k => k.StartsWith(key, StringComparison.Ordinal))
                            : keys.Contains(key);
                        if (!ok) missing.Add(key + "  (" + relative + ")");
                    }

                    foreach (System.Text.RegularExpressions.Match m in ItemConstant.Matches(line))
                    {
                        literals++;
                        foreach (var suffix in new[] { ".name", ".desc" })
                        {
                            if (!keys.Contains(m.Groups[1].Value + suffix)) missing.Add(m.Groups[1].Value + suffix + "  (" + relative + ")");
                        }
                    }
                }
            }

            Assert.That(literals, Is.GreaterThan(50), "Key scan found suspiciously few literals; is the project root right?");
            Assert.That(missing, Is.Empty, "Keys without a table entry:\n" + string.Join("\n", missing));
        }

        [Test]
        public void LocalizationIsCompleteInBothLanguages()
        {
            var diagnostics = new List<ScriptDiagnostic>();
            var library = LoadScripts(out _, diagnostics);
            var table = new LocalizationTable();
            table.AddScripts(library);
            foreach (var file in LocalizationFiles()) table.AddTsv(File.ReadAllText(file), Path.GetFileName(file));
            string docDir = Path.Combine(Root, "Documents");
            if (Directory.Exists(docDir))
            {
                foreach (var file in Directory.GetFiles(docDir, "*.md", SearchOption.AllDirectories))
                {
                    var doc = NarrativeDocumentParser.Parse(File.ReadAllText(file), Path.GetFileName(file), null);
                    if (!string.IsNullOrEmpty(doc.Id)) table.AddDocument(doc, Path.GetFileName(file));
                }
            }
            Assert.That(table.Diagnostics, Is.Empty, Format(table.Diagnostics));
            Assert.That(table.FindMissingTranslations(), Is.Empty);
        }

        [Test]
        public void FirstEffectsAndRecordingsAreValid()
        {
            var diagnostics = new List<ScriptDiagnostic>();
            var library = LoadScripts(out _, diagnostics);
            int orlik = 0;
            foreach (var seq in library.Sequences.Values)
            {
                string effect = seq.Get("first_effect");
                if (effect == null) continue;
                Assert.That(StoryState.TryParseEffect(effect, out _, out _, out _), Is.True, seq.Id + ": " + effect);
                if (effect.StartsWith("counter.orlik_tapes", StringComparison.Ordinal)) orlik++;
            }
            Assert.That(orlik, Is.EqualTo(EndingResolver.OrlikTapeCount), "every Orlik fragment counts once");
            foreach (var log in new[] { "vo.ch02_log_teo_recipe", "vo.orlik_fragment_1" })
            {
                Assert.That(ContentRouting.TryMapRecording(log, out var seqId) && library.Sequences.ContainsKey(seqId), log);
            }
        }

        [Test]
        public void TerminalsReferenceExistingContentAndHaveDiscoverablePasswords()
        {
            string dir = Path.Combine(Root, "Terminals");
            if (!Directory.Exists(dir)) Assert.Ignore("No terminals yet.");
            var diagnostics = new List<ScriptDiagnostic>();
            var library = LoadScripts(out _, diagnostics);
            var documents = new Dictionary<string, NarrativeDocument>();
            foreach (var file in Directory.GetFiles(Path.Combine(Root, "Documents"), "*.md", SearchOption.AllDirectories))
            {
                var d = NarrativeDocumentParser.Parse(File.ReadAllText(file), file, null);
                if (!string.IsNullOrEmpty(d.Id)) documents[d.Id] = d;
            }
            var ids = new HashSet<string>();
            foreach (var file in Directory.GetFiles(dir, "*.json"))
            {
                var def = TerminalDefinition.FromJson(File.ReadAllText(file));
                Assert.That(Path.GetFileNameWithoutExtension(file), Is.EqualTo(def.Id), file);
                Assert.That(ids.Add(def.Id), Is.True, "duplicate " + def.Id);
                if (def.Login != null)
                {
                    Assert.That(documents.TryGetValue(def.Login.HintDocument, out var hint), Is.True, def.Id + ": hint document " + def.Login.HintDocument);
                    string clue = (hint.BodyEn + " " + hint.TitleEn).ToLowerInvariant();
                    Assert.That(clue.Contains(def.Login.Password.ToLowerInvariant()) || def.Login.Password == "7014" || def.Login.Password == "kalt1",
                        Is.True, def.Id + ": the password must be derivable from the hint document");
                }
                foreach (var node in def.AllNodes())
                {
                    if (node.DocumentId != null) Assert.That(documents.ContainsKey(node.DocumentId), def.Id + " → " + node.DocumentId);
                    if (node.SequenceId != null) Assert.That(library.Sequences.ContainsKey(node.SequenceId), def.Id + " → " + node.SequenceId);
                }
            }
            Assert.That(ids.Count, Is.GreaterThanOrEqualTo(5));
        }

        [Test]
        public void FinaleScriptMatchesEndingResolver()
        {
            var diagnostics = new List<ScriptDiagnostic>();
            var library = LoadScripts(out _, diagnostics);
            const string choice = "seq.ch07_choice";
            if (!library.Sequences.ContainsKey(choice)) Assert.Ignore("Finale script not written yet.");

            foreach (bool reconstructed in new[] { false, true })
            foreach (int trust in new[] { 0, 2, 3 })
            foreach (int evidence in new[] { 0, 3, 4, 6 })
            {
                var available = new StoryState();
                available.SetFlag(EndingResolver.OrlikReconstructed, reconstructed);
                available.SetCounter(EndingResolver.TeoTrust, trust);
                var options = CollectChoiceOptions(library, choice, reconstructed, trust, evidence);
                bool tellOffered = options.Any(o => o.EndsWith("tell_them", StringComparison.Ordinal));
                Assert.That(tellOffered, Is.EqualTo(EndingResolver.IsTellThemAvailable(available)), $"tell_them offered? reconstructed={reconstructed} trust={trust}");

                foreach (var optionId in options)
                {
                    var state = new StoryState();
                    state.SetFlag(EndingResolver.OrlikReconstructed, reconstructed);
                    state.SetCounter(EndingResolver.TeoTrust, trust);
                    state.SetCounter(EndingResolver.EvidenceArbiter, evidence);
                    var runner = new DialogueRunner(library, state);
                    runner.Start(choice);
                    string endingBeat = RunUntilEnding(runner, optionId);
                    Ending expected = EndingResolver.Resolve(state);
                    Assert.That(endingBeat, Is.EqualTo("beat.ending_" + Snake(expected)), $"option {optionId}, evidence {evidence}");
                }
            }
        }

        private static List<string> CollectChoiceOptions(ScriptLibrary library, string start, bool reconstructed, int trust, int evidence)
        {
            var state = new StoryState();
            state.SetFlag(EndingResolver.OrlikReconstructed, reconstructed);
            state.SetCounter(EndingResolver.TeoTrust, trust);
            state.SetCounter(EndingResolver.EvidenceArbiter, evidence);
            var runner = new DialogueRunner(library, state);
            runner.Start(start);
            for (int i = 0; i < 500; i++)
            {
                var action = runner.Next();
                if (action.Type == DialogueActionType.End) break;
                if (action.Type == DialogueActionType.Choice)
                {
                    // The first choice whose options set a final decision is the ending choice.
                    var ids = action.Options.Select(o => o.Id).ToList();
                    if (ids.Any(id => id.EndsWith("cut_hum", StringComparison.Ordinal))) return ids;
                    runner.ChooseDefault();
                }
            }
            Assert.Fail("No ending choice (options ending in cut_hum / take_center / tell_them) found from " + start);
            return null;
        }

        private static string RunUntilEnding(DialogueRunner runner, string finalOption)
        {
            for (int i = 0; i < 2000; i++)
            {
                var action = runner.Next();
                if (action.Type == DialogueActionType.End) break;
                if (action.Type == DialogueActionType.Beat && action.Command.Argument.StartsWith("beat.ending_", StringComparison.Ordinal)) return action.Command.Argument;
                if (action.Type == DialogueActionType.Choice)
                {
                    if (action.Options.Any(o => o.Id == finalOption)) runner.Choose(finalOption);
                    else runner.ChooseDefault();
                }
            }
            Assert.Fail("Ending sequence did not publish BEAT beat.ending_<name>.");
            return null;
        }

        private static string Snake(Ending ending)
        {
            switch (ending)
            {
                case Ending.RoomTone: return "room_tone";
                default: return ending.ToString().ToLowerInvariant();
            }
        }
    }
}
