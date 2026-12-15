using System;
using System.Collections.Generic;

namespace HollowBelow.Contracts.Ids
{
    // Canonical stable ids shared by several sessions (ADR-020). Story canon: docs/narrative/STORY_BIBLE.md.
    // Only lead-architecture edits this file; additions via interface-change issue. Ids are save data: never rename.

    /// <summary>Streaming zones (owner: world-environment). Chapter mapping: ARCHITECTURE §5.5.</summary>
    public static class ZoneIds
    {
        public const string Studio = "zone.z0_studio";
        public const string Headframe = "zone.z1_headframe";
        public const string Level1 = "zone.z2_level1";
        public const string Clinical = "zone.z3_clinical";
        public const string SignalLab = "zone.z4_signal_lab";
        public const string Memory = "zone.z5_memory";
        public const string Galleries = "zone.z6_galleries";
        public const string Choir = "zone.z7_choir";

        public static readonly IReadOnlyList<string> All = new[] { Studio, Headframe, Level1, Clinical, SignalLab, Memory, Galleries, Choir };
    }

    /// <summary>Story chapters (owner: story-audio). Published via <c>Story.ChapterChanged</c>.</summary>
    public static class ChapterIds
    {
        public const string Playback = "chapter.ch00_playback";
        public const string Descent = "chapter.ch01_descent";
        public const string RoomTone = "chapter.ch02_room_tone";
        public const string QuietRooms = "chapter.ch03_quiet_rooms";
        public const string Corpus = "chapter.ch04_corpus";
        public const string EngramK7 = "chapter.ch05_engram_k7";
        public const string Galleries = "chapter.ch06_galleries";
        public const string Choir = "chapter.ch07_choir";
        public const string Epilogue = "chapter.ep_epilogue";

        public static readonly IReadOnlyList<string> All = new[] { Playback, Descent, RoomTone, QuietRooms, Corpus, EngramK7, Galleries, Choir, Epilogue };
    }

    /// <summary>Enemy archetypes (owner: gameplay-ai). Behaviour canon: STORY_BIBLE §5.2–5.4.</summary>
    public static class EnemyIds
    {
        /// <summary>Teo Brask – blind, hunts by sound only.</summary>
        public const string Listener = "enemy.listener";

        /// <summary>Ines Wahl – knows the player's position when looked at; moves where no attention is.</summary>
        public const string Watcher = "enemy.watcher";

        /// <summary>Rasmus Tell – loud patrol/hunt, checks doors and hiding spots.</summary>
        public const string Hunter = "enemy.hunter";

        public static readonly IReadOnlyList<string> All = new[] { Listener, Watcher, Hunter };
    }

    /// <summary>
    /// Surface ids for footsteps (gameplay noise + audio cue "sfx.footstep.&lt;surface&gt;") and acoustic occlusion (audio).
    /// world-environment assigns physics materials named "PM_&lt;Surface&gt;" (e.g. PM_Metal_Grate) to every collider.
    /// </summary>
    public static class SurfaceIds
    {
        public const string Concrete = "surface.concrete";
        public const string Tile = "surface.tile";
        public const string MetalSolid = "surface.metal_solid";
        public const string MetalGrate = "surface.metal_grate";
        public const string Wood = "surface.wood";
        public const string Carpet = "surface.carpet";
        public const string Gravel = "surface.gravel";
        public const string Dirt = "surface.dirt";
        public const string WaterShallow = "surface.water_shallow";
        public const string GlassDebris = "surface.glass_debris";
        public const string Snow = "surface.snow";
        public const string Salt = "surface.salt";
        public const string Drywall = "surface.drywall";
        public const string Glass = "surface.glass";
        public const string ShieldedWall = "surface.shielded_wall";
        public const string Door = "surface.door";

        /// <summary>Used when a collider has no or an unknown physics material.</summary>
        public const string Default = Concrete;

        public static readonly IReadOnlyList<string> All = new[]
        {
            Concrete, Tile, MetalSolid, MetalGrate, Wood, Carpet, Gravel, Dirt, WaterShallow, GlassDebris, Snow,
            Salt, Drywall, Glass, ShieldedWall, Door
        };

        private static readonly HashSet<string> Known = new HashSet<string>(All, StringComparer.Ordinal);

        /// <summary>
        /// "PM_Metal_Grate" → "surface.metal_grate". Unknown or null names return <see cref="Default"/>.
        /// Unity appends " (Instance)" to runtime material copies; that suffix is ignored.
        /// Allocates – cache the result per physics material, never call per frame.
        /// </summary>
        public static string FromPhysicsMaterialName(string materialName)
        {
            if (string.IsNullOrEmpty(materialName))
            {
                return Default;
            }

            string name = materialName;
            int instance = name.IndexOf(" (Instance)", StringComparison.Ordinal);
            if (instance >= 0)
            {
                name = name.Substring(0, instance);
            }

            if (!name.StartsWith("PM_", StringComparison.Ordinal))
            {
                return Default;
            }

            string id = "surface." + name.Substring(3).ToLowerInvariant();
            return Known.Contains(id) ? id : Default;
        }
    }

    /// <summary>
    /// Physics/render layers (ARCHITECTURE §11.1). Set up by the lead ProjectSettingsGuard. Always use these constants
    /// instead of string literals with LayerMask.NameToLayer.
    /// </summary>
    public static class GameLayers
    {
        public const int Player = 8;
        public const int Enemy = 9;
        public const int Interactable = 10;
        public const int WorldStatic = 11;
        public const int WorldDynamic = 12;
        public const int Trigger = 13;
        public const int FirstPersonView = 14;

        public const string PlayerName = "Player";
        public const string EnemyName = "Enemy";
        public const string InteractableName = "Interactable";
        public const string WorldStaticName = "WorldStatic";
        public const string WorldDynamicName = "WorldDynamic";
        public const string TriggerName = "Trigger";
        public const string FirstPersonViewName = "FirstPersonView";

        /// <summary>(layer index, name) of every project-defined layer.</summary>
        public static readonly IReadOnlyList<KeyValuePair<int, string>> All = new[]
        {
            new KeyValuePair<int, string>(Player, PlayerName),
            new KeyValuePair<int, string>(Enemy, EnemyName),
            new KeyValuePair<int, string>(Interactable, InteractableName),
            new KeyValuePair<int, string>(WorldStatic, WorldStaticName),
            new KeyValuePair<int, string>(WorldDynamic, WorldDynamicName),
            new KeyValuePair<int, string>(Trigger, TriggerName),
            new KeyValuePair<int, string>(FirstPersonView, FirstPersonViewName)
        };

        /// <summary>
        /// Collision matrix rule (ARCHITECTURE §11.2): Trigger collides only with Player and Enemy;
        /// FirstPersonView collides with nothing; all other pairs collide.
        /// </summary>
        public static bool ShouldCollide(int layerA, int layerB)
        {
            if (layerA == FirstPersonView || layerB == FirstPersonView)
            {
                return false;
            }

            if (layerA == Trigger || layerB == Trigger)
            {
                int other = layerA == Trigger ? layerB : layerA;
                return other == Player || other == Enemy;
            }

            return true;
        }
    }
}
