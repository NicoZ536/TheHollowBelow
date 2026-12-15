using System.Collections.Generic;
using System.IO;
using HollowBelow.Audio.Domain;
using UnityEditor;
using UnityEngine;

namespace HollowBelow.Audio.Editor
{
    /// <summary>
    /// Builds/updates the AudioCueLibrary from Content/audio_cues.tsv (docs/systems/audio.md §3.2, §12).
    /// Clips are matched by file name (A_&lt;Group&gt;_&lt;Name&gt;_&lt;nn&gt;) anywhere under Assets/_Project/Audio/Art.
    /// Existing definition assets keep their GUIDs; manually tuned fields are overwritten only for manifest-owned values.
    /// </summary>
    public static class AudioManifestImporter
    {
        private const string ManifestPath = "Assets/_Project/Audio/Content/audio_cues.tsv";
        private const string ArtFolder = "Assets/_Project/Audio/Art";
        private const string CueFolder = "Assets/_Project/Audio/Data/Cues";
        private const string LibraryPath = "Assets/_Project/Audio/Resources/HollowBelow/AudioCueLibrary.asset";
        private const string ZonesSource = "Assets/_Project/Audio/Content/audio_zones.tsv";
        // Unity imports .txt (not .tsv) as TextAsset; AmbienceDirector loads Resources "HollowBelow/audio_zones".
        private const string ZonesResource = "Assets/_Project/Audio/Resources/HollowBelow/audio_zones.txt";

        [MenuItem("Hollow Below/Audio/Import Cue Manifest")]
        public static void Import()
        {
            var errors = new List<string>();
            var manifest = CueManifest.Parse(File.ReadAllText(ManifestPath), errors);
            foreach (var error in errors) Debug.LogError("[Audio] Manifest: " + error);

            var clipsByName = new Dictionary<string, AudioClip>();
            if (AssetDatabase.IsValidFolder(ArtFolder))
            {
                foreach (string guid in AssetDatabase.FindAssets("t:AudioClip", new[] { ArtFolder }))
                {
                    string path = AssetDatabase.GUIDToAssetPath(guid);
                    clipsByName[Path.GetFileName(path)] = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
                }
            }

            EnsureFolder(CueFolder);
            EnsureFolder(Path.GetDirectoryName(LibraryPath).Replace('\\', '/'));
            var definitions = new List<AudioCueDefinition>(manifest.Count);
            int withClips = 0;
            foreach (var entry in manifest.Values)
            {
                string assetPath = CueFolder + "/SO_Cue_" + entry.Id.Replace('.', '_') + ".asset";
                var definition = AssetDatabase.LoadAssetAtPath<AudioCueDefinition>(assetPath);
                if (definition == null)
                {
                    definition = ScriptableObject.CreateInstance<AudioCueDefinition>();
                    AssetDatabase.CreateAsset(definition, assetPath);
                }
                var clips = new List<AudioClip>();
                for (int v = 0; v < entry.Variants; v++)
                {
                    if (clipsByName.TryGetValue(entry.FileName(v), out var clip)) clips.Add(clip);
                }
                if (clips.Count > 0) withClips++;
                definition.ApplyManifest(entry, clips.ToArray());
                EditorUtility.SetDirty(definition);
                definitions.Add(definition);
            }

            var library = AssetDatabase.LoadAssetAtPath<AudioCueLibrary>(LibraryPath);
            if (library == null)
            {
                library = ScriptableObject.CreateInstance<AudioCueLibrary>();
                AssetDatabase.CreateAsset(library, LibraryPath);
            }
            library.SetCues(definitions);
            EditorUtility.SetDirty(library);
            AssetDatabase.SaveAssets();

            string zones = File.ReadAllText(ZonesSource);
            if (!File.Exists(ZonesResource) || File.ReadAllText(ZonesResource) != zones)
            {
                File.WriteAllText(ZonesResource, zones);
                AssetDatabase.ImportAsset(ZonesResource);
            }
            Debug.Log($"[Audio] Imported {definitions.Count} cues, {withClips} with clips, {definitions.Count - withClips} still without audio files.");
        }

        private static void EnsureFolder(string folder)
        {
            if (AssetDatabase.IsValidFolder(folder)) return;
            string parent = Path.GetDirectoryName(folder).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(folder));
        }
    }
}
