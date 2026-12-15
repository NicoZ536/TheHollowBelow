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

        private static Dictionary<string, AudioZoneSettings> LoadZones(out List<string> errors)
        {
            var manifest = LoadManifest(out _);
            var presets = new HashSet<string> { "studio_treated", "outdoor_snow", "lift_cage", "shaft_vertical", "corridor_concrete", "office_small",
                "canteen_tiled", "clinical_room", "quiet_room_dead", "server_hall", "lab_hard", "archive_paper", "maintenance_tunnel",
                "salt_gallery", "salt_cavern_huge", "forest_snow", "memory_soft", "void_blind" };
            errors = new List<string>();
            string path = Path.Combine(ProjectArea("Audio"), "Content", "audio_zones.tsv");
            return AudioZoneTable.Parse(File.ReadAllText(path), presets, new HashSet<string>(manifest.Keys), errors);
        }

        [Test]
        public void AudioZonesReferenceKnownPresetsAndCues()
        {
            var zones = LoadZones(out var errors);
            Assert.That(errors, Is.Empty, string.Join("\n", errors));
            Assert.That(zones["audiozone.z3_quiet_room_2"].SafeRoom, Is.True);
            Assert.That(zones["audiozone.z3_quiet_room_2"].ReverbPreset, Is.EqualTo("quiet_room_dead"));
        }

        [Test]
        public void EveryCanonZoneHasABedAndRoomTone()
        {
            var zones = LoadZones(out _);
            foreach (var zone in new[] { "zone.z0_studio", "zone.z1_headframe", "zone.z2_level1", "zone.z3_clinical", "zone.z4_signal_lab", "zone.z5_memory", "zone.z6_galleries", "zone.z7_choir" })
            {
                Assert.That(zones.ContainsKey(zone), zone);
                Assert.That(zones[zone].Bed, Is.Not.Empty, zone);
                Assert.That(zones[zone].RoomTone, Is.Not.Empty, zone);
            }
        }

        /// <summary>Cross-check against world-environment's layout (read-only): every acoustic zone and ambience id is covered.</summary>
        [Test]
        public void CoversEveryAudioZoneAndAmbienceOfTheFacilityLayout()
        {
            string layoutPath = Path.Combine(ProjectArea("World"), "Resources", "World", "FacilityLayout.json");
            if (!File.Exists(layoutPath)) Assert.Ignore("FacilityLayout.json not present.");
            var layout = (Dictionary<string, object>)HollowBelow.Core.Serialization.MiniJson.Parse(File.ReadAllText(layoutPath));
            var zones = LoadZones(out _);
            var manifest = LoadManifest(out _);
            var missing = new List<string>();
            foreach (Dictionary<string, object> zone in (List<object>)layout["zones"])
            {
                if (!zones.ContainsKey((string)zone["id"])) missing.Add((string)zone["id"]);
                if (zone.TryGetValue("ambience", out var amb) && amb is string a && !manifest.ContainsKey(a)) missing.Add(a);
            }
            foreach (Dictionary<string, object> room in (List<object>)layout["rooms"])
            {
                string id = (string)room["id"];
                string audioZone = room.TryGetValue("audioZone", out var az) && az is string s2 && s2.Length > 0 ? s2 : "audiozone." + id.Substring(id.IndexOf('.') + 1);
                if (!zones.ContainsKey(audioZone)) missing.Add(audioZone);
                if (room.TryGetValue("ambience", out var amb) && amb is string a && !manifest.ContainsKey(a)) missing.Add(a);
            }
            Assert.That(missing, Is.Empty, string.Join("\n", missing));
        }

        [Test]
        public void CreatureCuesExistAndBarkPoolsAreWritten()
        {
            var manifest = LoadManifest(out _);
            var pools = new HashSet<string>();
            string barks = Path.Combine(ProjectArea("Story"), "Content", "Dialogue", "creature_barks.hollow");
            if (File.Exists(barks))
            {
                foreach (var seq in HollowScriptParser.Parse(File.ReadAllText(barks), "creature_barks.hollow").Sequences)
                {
                    if (seq.Get("pool") != null) pools.Add(seq.Get("pool"));
                }
            }
            foreach (CreatureArchetype archetype in new[] { CreatureArchetype.Listener, CreatureArchetype.Watcher, CreatureArchetype.Hunter })
            {
                foreach (CreatureState state in Enum.GetValues(typeof(CreatureState)))
                {
                    var s = CreatureVoiceRules.For(archetype, state);
                    foreach (var cue in new[] { s.LoopCue, s.EnterCue, CreatureVoiceRules.BreathInCue(archetype), CreatureVoiceRules.BreathOutCue(archetype), CreatureVoiceRules.BreathCatchCue(archetype), CreatureVoiceRules.HoldReleaseCue(archetype) })
                    {
                        if (!string.IsNullOrEmpty(cue)) Assert.That(manifest.ContainsKey(cue), cue);
                    }
                    if (!string.IsNullOrEmpty(s.BarkPool) && pools.Count > 0) Assert.That(pools, Does.Contain(s.BarkPool), archetype + " " + state);
                }
            }
        }

        [Test]
        public void EveryCaptionKeyIsLocalized()
        {
            var table = new LocalizationTable();
            table.AddTsv(File.ReadAllText(Path.Combine(ProjectArea("Story"), "Content", "Localization", "captions.tsv")), "captions.tsv");
            Assert.That(table.Diagnostics, Is.Empty);
            foreach (var spec in HorrorCatalog.CreateDefault())
            {
                if (spec.CaptionKey.Length > 0) Assert.That(table.Contains(spec.CaptionKey), spec.CaptionKey);
            }
            foreach (CreatureArchetype a in Enum.GetValues(typeof(CreatureArchetype)))
            foreach (CreatureState st in Enum.GetValues(typeof(CreatureState)))
            {
                string key = CreatureVoiceRules.CaptionFor(a, st);
                if (key.Length > 0) Assert.That(table.Contains(key), key);
            }
            foreach (var dir in new[] { "left", "right", "behind", "ahead", "above", "below" }) Assert.That(table.Contains("cap.dir." + dir), dir);
        }

        [TestCase("NaN", "1", "-10")]
        [TestCase("1", "Infinity", "-10")]
        [TestCase("1", "20", "NaN")]
        [TestCase("1", "20", "-Infinity")]
        public void NonFiniteNumbersAreRejected(string min, string max, string volume)
        {
            string text = string.Join("\t", CueManifest.Header) + "\n" +
                string.Join("\t", new[] { "sfx.test.x", "SFX/World", "3D", "no", "1", min, max, volume, "100", "p", "s", "missing" });
            var errors = new List<string>();
            var manifest = CueManifest.Parse(text, errors);
            Assert.That(manifest, Is.Empty);
            Assert.That(errors, Is.Not.Empty);
            Assert.That(new AudioCueSpec { Id = "sfx.x", VolumeDb = float.NaN }.Validate(), Is.Not.Null);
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
