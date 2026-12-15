using System.Collections.Generic;
using HollowBelow.Story.Domain;
using UnityEditor;
using UnityEngine;

namespace HollowBelow.Story.EditorTools
{
    /// <summary>
    /// Menu "Hollow Below/Story/Validate Content": parses all content files exactly like the runtime and prints every
    /// diagnostic (errors and warnings), missing translations and a summary to the console.
    /// </summary>
    public static class StoryContentValidator
    {
        [MenuItem("Hollow Below/Story/Validate Content", priority = 101)]
        private static void ValidateFromMenu()
        {
            Validate();
        }

        /// <summary>Returns the number of errors (diagnostics with IsError plus missing translations).</summary>
        public static int Validate()
        {
            StoryContentFiles files = StoryContentSetBuilder.ReadContentFiles();
            StoryContentDatabase database = files.BuildDatabase();

            int errors = 0;
            int warnings = 0;
            IReadOnlyList<ScriptDiagnostic> diagnostics = database.Diagnostics;
            for (int i = 0; i < diagnostics.Count; i++)
            {
                ScriptDiagnostic diagnostic = diagnostics[i];
                if (diagnostic.IsError)
                {
                    errors++;
                    Debug.LogError("[Story] " + diagnostic);
                }
                else
                {
                    warnings++;
                    Debug.LogWarning("[Story] " + diagnostic);
                }
            }

            List<string> missing = database.Localization.FindMissingTranslations();
            for (int i = 0; i < missing.Count; i++)
            {
                errors++;
                Debug.LogError("[Story] Missing translation: " + missing[i]);
            }

            string summary = "[Story] Validation: " + files.Count + " file(s), " + database.Library.Sequences.Count + " sequence(s), " +
                database.Documents.Count + " document(s), " + database.Speakers.Count + " speaker(s), " + database.Localization.Count +
                " string(s) – " + errors + " error(s), " + warnings + " warning(s).";
            if (errors > 0)
            {
                Debug.LogError(summary);
            }
            else
            {
                Debug.Log(summary);
            }

            return errors;
        }
    }
}
