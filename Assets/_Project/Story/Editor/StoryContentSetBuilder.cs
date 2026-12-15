using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace HollowBelow.Story.EditorTools
{
    /// <summary>
    /// Builds <c>Assets/_Project/Story/Resources/HollowBelow/StoryContentSet.asset</c> from the text files under
    /// <c>Assets/_Project/Story/Content</c> (Dialogue/**/*.hollow, Documents/**/*.md, Localization/*.tsv, speakers.tsv).
    /// The asset is only rewritten when content changed (stable diffs). Menu: Hollow Below/Story/Rebuild Content Set.
    /// </summary>
    public static class StoryContentSetBuilder
    {
        public const string ContentRoot = "Assets/_Project/Story/Content";

        /// <summary>
        /// Localization tables other sessions generate and maintain themselves (read-only here, never copied):
        /// rendering-performance's UI shell writes ui_shell.tsv (keys ui.shell.*, ui.option.*; #135).
        /// </summary>
        public const string SharedLocalizationRoot = "Assets/_Project/UI/Localization";
        public const string ResourcesFolder = "Assets/_Project/Story/Resources/HollowBelow";
        public const string ContentSetPath = ResourcesFolder + "/StoryContentSet.asset";
        public const string SpeakersPath = ContentRoot + "/speakers.tsv";

        [MenuItem("Hollow Below/Story/Rebuild Content Set", priority = 100)]
        private static void RebuildFromMenu()
        {
            Rebuild(true);
        }

        /// <summary>Reads all content files and writes the content set. Returns true when the asset changed.</summary>
        public static bool Rebuild(bool logSummary)
        {
            StoryContentFiles files = ReadContentFiles();
            EnsureFolder(ResourcesFolder);

            bool created = false;
            StoryContentSet set = AssetDatabase.LoadAssetAtPath<StoryContentSet>(ContentSetPath);
            if (set == null)
            {
                set = ScriptableObject.CreateInstance<StoryContentSet>();
                AssetDatabase.CreateAsset(set, ContentSetPath);
                created = true;
            }

            bool changed = set.SetContent(files.Dialogue.ToArray(), files.Documents.ToArray(), files.Localization.ToArray(), files.Speakers, files.Terminals.ToArray());
            if (changed || created)
            {
                EditorUtility.SetDirty(set);
                AssetDatabase.SaveAssetIfDirty(set);
            }

            if (logSummary)
            {
                Debug.Log("[Story] Content set " + (changed || created ? "rebuilt" : "unchanged") + ": " + files.Dialogue.Count + " script(s), " +
                    files.Documents.Count + " document(s), " + files.Localization.Count + " table(s), speakers " +
                    (files.Speakers.Text.Length > 0 ? "found" : "MISSING") + ". Run 'Hollow Below/Story/Validate Content' for diagnostics.", set);
            }

            return changed || created;
        }

        /// <summary>Reads the content files from disk (sorted, project-relative paths with '/').</summary>
        public static StoryContentFiles ReadContentFiles()
        {
            var result = new StoryContentFiles();
            Collect(ContentRoot + "/Dialogue", "*.hollow", SearchOption.AllDirectories, result.Dialogue);
            Collect(ContentRoot + "/Documents", "*.md", SearchOption.AllDirectories, result.Documents);
            Collect(ContentRoot + "/Localization", "*.tsv", SearchOption.TopDirectoryOnly, result.Localization);
            Collect(SharedLocalizationRoot, "*.tsv", SearchOption.TopDirectoryOnly, result.Localization);
            Collect(ContentRoot + "/Terminals", "*.json", SearchOption.TopDirectoryOnly, result.Terminals);
            result.Speakers = File.Exists(SpeakersPath)
                ? new StoryContentFile(SpeakersPath, File.ReadAllText(SpeakersPath, Encoding.UTF8))
                : new StoryContentFile(SpeakersPath, string.Empty);
            return result;
        }

        /// <summary>Creates every missing folder of a project-relative path through the AssetDatabase.</summary>
        public static void EnsureFolder(string folder)
        {
            if (AssetDatabase.IsValidFolder(folder))
            {
                return;
            }

            string[] parts = folder.Split('/');
            string current = parts[0];
            for (int i = 1; i < parts.Length; i++)
            {
                string next = current + "/" + parts[i];
                if (!AssetDatabase.IsValidFolder(next))
                {
                    AssetDatabase.CreateFolder(current, parts[i]);
                }

                current = next;
            }
        }

        private static void Collect(string folder, string pattern, SearchOption option, List<StoryContentFile> target)
        {
            if (!Directory.Exists(folder))
            {
                return;
            }

            string[] paths = Directory.GetFiles(folder, pattern, option);
            Array.Sort(paths, StringComparer.Ordinal);
            for (int i = 0; i < paths.Length; i++)
            {
                string path = paths[i].Replace('\\', '/');
                string fileName = Path.GetFileName(path);
                if (fileName.StartsWith(".", StringComparison.Ordinal) || string.Equals(fileName, "README.md", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                target.Add(new StoryContentFile(path, File.ReadAllText(path, Encoding.UTF8)));
            }
        }
    }
}
