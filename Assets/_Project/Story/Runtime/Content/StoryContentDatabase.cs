using System;
using System.Collections.Generic;
using HollowBelow.Story.Domain;

namespace HollowBelow.Story
{
    /// <summary>
    /// Parsed story content: script library, documents, speakers, bilingual string table and all diagnostics.
    /// Built once at boot (<see cref="StoryContentService"/>) and by the editor validator from the same files,
    /// so editor validation and runtime see exactly the same result. Never parses per frame.
    /// </summary>
    public sealed class StoryContentDatabase
    {
        private readonly Dictionary<string, NarrativeDocument> _documents = new Dictionary<string, NarrativeDocument>(StringComparer.Ordinal);
        private readonly Dictionary<string, TerminalDefinition> _terminals = new Dictionary<string, TerminalDefinition>(StringComparer.Ordinal);
        private readonly List<ScriptDiagnostic> _diagnostics = new List<ScriptDiagnostic>();
        private Dictionary<string, SpeakerInfo> _speakers = new Dictionary<string, SpeakerInfo>(StringComparer.Ordinal);

        private StoryContentDatabase()
        {
        }

        /// <summary>All dialogue sequences (validated cross-file).</summary>
        public ScriptLibrary Library { get; } = new ScriptLibrary();

        /// <summary>UI tables + script lines/choices + document titles/bodies.</summary>
        public LocalizationTable Localization { get; } = new LocalizationTable();

        public IReadOnlyDictionary<string, NarrativeDocument> Documents => _documents;

        public IReadOnlyDictionary<string, SpeakerInfo> Speakers => _speakers;

        /// <summary>Terminal definitions by id (term.*).</summary>
        public IReadOnlyDictionary<string, TerminalDefinition> Terminals => _terminals;

        /// <summary>Every diagnostic of every source (parser, cross-file validation, localization).</summary>
        public IReadOnlyList<ScriptDiagnostic> Diagnostics => _diagnostics;

        public int ErrorCount { get; private set; }

        public int FileCount { get; private set; }

        /// <summary>Content without any file (valid, nothing playable).</summary>
        public static StoryContentDatabase CreateEmpty() => new StoryContentDatabase();

        /// <summary>Builds the database from a content set (null = empty).</summary>
        public static StoryContentDatabase Build(StoryContentSet set)
        {
            if (set == null)
            {
                return CreateEmpty();
            }

            return Build(set.Dialogue, set.Documents, set.Localization, set.Speakers, set.Terminals);
        }

        /// <summary>Parses and validates all given files. Never throws for content errors.</summary>
        public static StoryContentDatabase Build(
            IReadOnlyList<StoryContentFile> dialogue,
            IReadOnlyList<StoryContentFile> documents,
            IReadOnlyList<StoryContentFile> localization,
            StoryContentFile speakers,
            IReadOnlyList<StoryContentFile> terminals = null)
        {
            var db = new StoryContentDatabase();
            var localDiagnostics = new List<ScriptDiagnostic>();

            bool hasSpeakerFile = speakers != null && speakers.Text.Length > 0;
            if (hasSpeakerFile)
            {
                db._speakers = SpeakerRegistry.Parse(speakers.Text, speakers.Path, localDiagnostics);
                db.FileCount++;
            }

            if (dialogue != null)
            {
                for (int i = 0; i < dialogue.Count; i++)
                {
                    StoryContentFile file = dialogue[i];
                    if (file == null)
                    {
                        continue;
                    }

                    db.Library.AddText(file.Text, file.Path);
                    db.FileCount++;
                }
            }

            if (db.Library.Sequences.Count > 0 && !hasSpeakerFile)
            {
                localDiagnostics.Add(new ScriptDiagnostic
                {
                    Source = "Content/speakers.tsv", Line = 0, IsError = true,
                    Message = "Speaker register missing: dialogue speakers cannot be validated or named."
                });
            }

            db.Library.Validate(hasSpeakerFile ? db._speakers.Keys : null);

            var documentSources = new Dictionary<string, string>(StringComparer.Ordinal);
            if (documents != null)
            {
                for (int i = 0; i < documents.Count; i++)
                {
                    StoryContentFile file = documents[i];
                    if (file == null)
                    {
                        continue;
                    }

                    db.FileCount++;
                    NarrativeDocument document = NarrativeDocumentParser.Parse(file.Text, file.Path, localDiagnostics);
                    if (string.IsNullOrEmpty(document.Id) || !HollowScriptParser.IsId(document.Id, "doc"))
                    {
                        continue; // Parser already reported the problem.
                    }

                    if (documentSources.TryGetValue(document.Id, out string firstSource))
                    {
                        localDiagnostics.Add(new ScriptDiagnostic
                        {
                            Source = file.Path, Line = 1, IsError = true,
                            Message = "Duplicate document id '" + document.Id + "' (first in " + firstSource + ")."
                        });
                        continue;
                    }

                    documentSources.Add(document.Id, file.Path);
                    db._documents.Add(document.Id, document);
                }
            }

            if (localization != null)
            {
                for (int i = 0; i < localization.Count; i++)
                {
                    StoryContentFile file = localization[i];
                    if (file == null)
                    {
                        continue;
                    }

                    db.Localization.AddTsv(file.Text, file.Path);
                    db.FileCount++;
                }
            }

            if (terminals != null)
            {
                for (int i = 0; i < terminals.Count; i++)
                {
                    StoryContentFile file = terminals[i];
                    if (file == null)
                    {
                        continue;
                    }

                    db.FileCount++;
                    try
                    {
                        TerminalDefinition terminal = TerminalDefinition.FromJson(file.Text);
                        if (db._terminals.ContainsKey(terminal.Id))
                        {
                            localDiagnostics.Add(new ScriptDiagnostic { Source = file.Path, Line = 1, IsError = true, Message = "Duplicate terminal id '" + terminal.Id + "'." });
                            continue;
                        }

                        db._terminals.Add(terminal.Id, terminal);
                    }
                    catch (Exception exception)
                    {
                        localDiagnostics.Add(new ScriptDiagnostic { Source = file.Path, Line = 1, IsError = true, Message = "Invalid terminal: " + exception.Message });
                    }
                }
            }

            db.Localization.AddScripts(db.Library);
            foreach (KeyValuePair<string, NarrativeDocument> pair in db._documents)
            {
                db.Localization.AddDocument(pair.Value, documentSources[pair.Key]);
            }

            db._diagnostics.AddRange(db.Library.Diagnostics);
            db._diagnostics.AddRange(localDiagnostics);
            db._diagnostics.AddRange(db.Localization.Diagnostics);
            for (int i = 0; i < db._diagnostics.Count; i++)
            {
                if (db._diagnostics[i].IsError)
                {
                    db.ErrorCount++;
                }
            }

            return db;
        }

        public bool TryGetSequence(string sequenceId, out DialogueSequence sequence)
        {
            sequence = null;
            return sequenceId != null && Library.TryGetSequence(sequenceId, out sequence);
        }

        public bool TryGetTerminal(string terminalId, out TerminalDefinition terminal)
        {
            terminal = null;
            return terminalId != null && _terminals.TryGetValue(terminalId, out terminal);
        }

        public bool TryGetDocument(string documentId, out NarrativeDocument document)
        {
            document = null;
            return documentId != null && _documents.TryGetValue(documentId, out document);
        }

        public bool TryGetSpeaker(string speakerId, out SpeakerInfo speaker)
        {
            speaker = null;
            return speakerId != null && _speakers.TryGetValue(speakerId, out speaker);
        }
    }
}
