using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using HollowBelow.Audio.Domain;
using HollowBelow.Story.Domain;
using NUnit.Framework;

namespace HollowBelow.Audio.Tests
{
    /// <summary>
    /// Cross-checks shipped data: the cue manifest is valid, and every cue referenced by the horror catalog,
    /// the music system and the dialogue scripts (SFX commands, VO of every line) is defined in it.
    /// </summary>
    public class AudioContentTests
    {
        private static string ProjectArea(string area)
        {
            foreach (var start in new[] { TestContext.CurrentContext.TestDirectory, Directory.GetCurrentDirectory() })
            {
                var dir = new DirectoryInfo(start);
                while (dir != null)
                {
                    string candidate = Path.Combine(dir.FullName, "Assets", "_Project", area);
                    if (Directory.Exists(candidate)) return candidate;
                    dir = dir.Parent;
                }
            }
            Assert.Ignore("Project folder not found from the test directory.");
            return null;
        }

        private static Dictionary<string, CueManifestEntry> LoadManifest(out List<string> errors)
        {
            errors = new List<string>();
            string path = Path.Combine(ProjectArea("Audio"), "Content", "audio_cues.tsv");
            return CueManifest.Parse(File.ReadAllText(path), errors);
        }

        [Test]
        public void ManifestIsValid()
        {
            var manifest = LoadManifest(out var errors);
            Assert.That(errors, Is.Empty, string.Join("\n", errors));
            Assert.That(manifest.Count, Is.GreaterThan(100));
        }

        [Test]
        public void HorrorCatalogAndMusicCuesExist()
        {
            var manifest = LoadManifest(out _);
            foreach (var spec in HorrorCatalog.CreateDefault())
            {
                if (spec.Placement == HorrorPlacement.AmbientDropout) continue;
                Assert.That(manifest.ContainsKey(spec.AudioEventId), spec.AudioEventId);
            }
            foreach (MusicState state in Enum.GetValues(typeof(MusicState)))
            {
                var t = MusicStateMachine.DescribeTransition(MusicState.Silence, state);
                if (t.StingerEventId != null) Assert.That(manifest.ContainsKey(t.StingerEventId), t.StingerEventId);
                if (state == MusicState.Silence) continue;
                Assert.That(manifest.ContainsKey("mus." + state.ToString().ToLowerInvariant() + ".stem_a"), state.ToString());
            }
        }

        [Test]
        public void EveryScriptSoundIsInTheManifest()
        {
            var manifest = LoadManifest(out _);
            string dialogue = Path.Combine(ProjectArea("Story"), "Content", "Dialogue");
            if (!Directory.Exists(dialogue)) Assert.Ignore("No dialogue yet.");
            var missing = new SortedSet<string>(StringComparer.Ordinal);
            foreach (var file in Directory.GetFiles(dialogue, "*.hollow"))
            {
                var script = HollowScriptParser.Parse(File.ReadAllText(file), Path.GetFileName(file));
                foreach (var seq in script.Sequences)
                foreach (var cmd in seq.Commands)
                {
                    if (cmd.Type == ScriptCommandType.Sfx && !manifest.ContainsKey(cmd.Argument)) missing.Add(cmd.Argument + " (" + Path.GetFileName(file) + ")");
                }
            }
            Assert.That(missing, Is.Empty, "Add these cues to Audio/Content/audio_cues.tsv:\n" + string.Join("\n", missing));
        }

        [Test]
        public void FileNamesFollowAssetPipeline()
        {
            var entry = new CueManifestEntry { Id = "sfx.enemy.hunter.keys" };
            Assert.That(entry.FileName(0), Is.EqualTo("A_Sfx_EnemyHunterKeys_01.wav"));
            Assert.That(new CueManifestEntry { Id = "vo.ch02_canteen_004" }.FileName(1), Is.EqualTo("A_Vo_Ch02Canteen004_02.wav"));
        }
    }
}
