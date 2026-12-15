using System.Collections.Generic;

namespace HollowBelow.Audio.Domain
{
    /// <summary>
    /// Default psychological event catalog (docs/systems/audio.md, "Psychological sound design").
    /// Cue ids follow the Stable ID format (category "sfx"). Designers can override the catalog at runtime.
    /// </summary>
    public static class HorrorCatalog
    {
        // Story flags (IStoryState) that unlock enemy-specific phantoms – only after the player has heard the real thing.
        public const string FlagMetHollowed = "flag.met_hollowed";
        public const string FlagMetListener = "flag.met_listener";
        public const string FlagMetDaughter = "flag.met_daughter";
        public const string FlagMetEchoLena = "flag.met_echo_lena";
        public const string FlagHasRadio = "flag.has_radio";

        public static List<HorrorEventSpec> CreateDefault()
        {
            return new List<HorrorEventSpec>
            {
                // --- Level 1: subtle. The player is not sure anything happened. ---
                Spec("player_echo_steps", "sfx.hor.steps_echo_behind", HorrorEventKind.Phantom, HorrorPlacement.PlayerEcho, 1, minSus: 0.25f, weight: 1.2f, cooldown: 240f, moving: true),
                Spec("distant_metal", "sfx.hor.metal_clang_distant", HorrorEventKind.Ambiguous, HorrorPlacement.Distant, 1, weight: 1.5f, cooldown: 90f),
                Spec("floor_thud", "sfx.hor.thud_other_floor", HorrorEventKind.Ambiguous, HorrorPlacement.OtherFloor, 1, weight: 1.2f, cooldown: 150f),
                Spec("pipe_knock", "sfx.hor.pipe_knock_inside_wall", HorrorEventKind.Ambiguous, HorrorPlacement.InsideWall, 1, weight: 1f, cooldown: 200f),
                Spec("pump_start", "sfx.hor.pump_start_distant", HorrorEventKind.Ambiguous, HorrorPlacement.Distant, 1, weight: 0.6f, cooldown: 400f),
                Spec("rock_settle", "sfx.hor.rock_settle_crack", HorrorEventKind.Ambiguous, HorrorPlacement.Distant, 1, weight: 1f, cooldown: 120f),
                Spec("whisper_unintelligible", "sfx.hor.whisper_unintelligible", HorrorEventKind.Phantom, HorrorPlacement.NearEar, 1, minSus: 0.5f, weight: 0.8f, cooldown: 200f),

                // --- Level 2: noticeable. The player stops and listens. ---
                Spec("breath_near_ear", "sfx.hor.breath_near_ear", HorrorEventKind.Phantom, HorrorPlacement.NearEar, 2, minSus: 0.6f, weight: 0.7f, cooldown: 400f, still: true),
                Spec("wall_scratch", "sfx.hor.scratch_inside_wall", HorrorEventKind.Phantom, HorrorPlacement.InsideWall, 2, minSus: 0.4f, weight: 1f, cooldown: 300f),
                Spec("ambient_dropout", "", HorrorEventKind.Phantom, HorrorPlacement.AmbientDropout, 2, minTension: 0.1f, weight: 0.8f, cooldown: 360f),
                Spec("door_handle_adjacent", "sfx.hor.door_handle_adjacent", HorrorEventKind.Phantom, HorrorPlacement.AdjacentRoom, 2, minSus: 0.45f, weight: 0.8f, cooldown: 300f),
                Spec("pa_breath_unpowered", "sfx.hor.pa_breath_unpowered", HorrorEventKind.Phantom, HorrorPlacement.OffSpeaker, 2, minSus: 0.5f, weight: 0.6f, cooldown: 600f),
                Spec("radio_miriam_fragment", "sfx.hor.radio_miriam_fragment", HorrorEventKind.Phantom, HorrorPlacement.NearEar, 2, minSus: 0.55f, weight: 0.5f, cooldown: 600f, flag: FlagHasRadio),
                Spec("child_laugh_distant", "sfx.hor.child_laugh_distant", HorrorEventKind.Phantom, HorrorPlacement.AdjacentRoom, 2, minSus: 0.5f, weight: 0.5f, cooldown: 900f, flag: FlagMetEchoLena),
                Spec("ice_crack_under_floor", "sfx.hor.ice_crack_under_floor", HorrorEventKind.Phantom, HorrorPlacement.OtherFloor, 2, minSus: 0.6f, weight: 0.5f, cooldown: 900f),
                Spec("choir_swell", "sfx.hor.choir_swell_distant", HorrorEventKind.Phantom, HorrorPlacement.Distant, 2, minSus: 0.65f, weight: 0.7f, cooldown: 400f),
                // Enemy imitations: the most trust-eroding events, kept rare and only after the real enemy was heard.
                Spec("hollowed_murmur_phantom", "sfx.hor.hollowed_murmur_phantom", HorrorEventKind.Phantom, HorrorPlacement.AdjacentRoom, 2, minSus: 0.6f, weight: 0.35f, cooldown: 900f, flag: FlagMetHollowed),
                Spec("listener_click_phantom", "sfx.hor.listener_click_phantom", HorrorEventKind.Phantom, HorrorPlacement.InsideWall, 2, minSus: 0.65f, weight: 0.35f, cooldown: 900f, flag: FlagMetListener),
                Spec("lullaby_hum_phantom", "sfx.hor.lullaby_hum_phantom", HorrorEventKind.Phantom, HorrorPlacement.BehindPlayer, 2, minSus: 0.7f, weight: 0.35f, cooldown: 1200f, flag: FlagMetDaughter),

                // --- Level 3: shock. Followed by an enforced lull. ---
                Spec("name_whisper", "sfx.hor.whisper_adrian", HorrorEventKind.Phantom, HorrorPlacement.NearEar, 3, minSus: 0.75f, weight: 0.4f, cooldown: 1500f, still: true),
                Spec("heavy_slam", "sfx.hor.slam_heavy_far", HorrorEventKind.Ambiguous, HorrorPlacement.OtherFloor, 3, minTension: 0.15f, weight: 0.4f, cooldown: 1200f),
            };
        }

        private static HorrorEventSpec Spec(string id, string cueId, HorrorEventKind kind, HorrorPlacement placement, int escalation,
            float minTension = 0f, float maxTension = 0.7f, float minSus = 0f, float weight = 1f, float cooldown = 120f,
            string flag = "", bool moving = false, bool still = false)
        {
            return new HorrorEventSpec
            {
                Id = id,
                AudioEventId = cueId,
                Kind = kind,
                Placement = placement,
                Escalation = escalation,
                MinTension = minTension,
                MaxTension = maxTension,
                MinSusceptibility = minSus,
                Weight = weight,
                CooldownSeconds = cooldown,
                RequiresFlag = flag,
                RequiresPlayerMoving = moving,
                RequiresPlayerStill = still
            };
        }
    }
}
