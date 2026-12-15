using System.Collections.Generic;

namespace HollowBelow.Audio.Core
{
    /// <summary>
    /// Default psychological event catalog. Mirrors the table in Docs/Audio/PSYCHOLOGICAL_SOUND_DESIGN.md
    /// section 4; a test keeps the two consistent with the audio manifest. Designers can override it
    /// at runtime with a HorrorEventCatalog asset.
    /// </summary>
    public static class HorrorCatalog
    {
        // Story flags (set by NarrativeState / Session 3) that unlock creature-specific phantoms.
        public const string FlagListenerMet = "listener_met";
        public const string FlagWatcherMet = "watcher_met";
        public const string FlagHunterMet = "hunter_met";
        public const string FlagVoxHeard = "vox_heard";
        public const string FlagRadioObtained = "radio_obtained";

        public static List<HorrorEventSpec> CreateDefault()
        {
            return new List<HorrorEventSpec>
            {
                // --- Level 1: subtle. The player is not sure anything happened. ---
                Spec("player_echo_steps", "hor_steps_echo_behind", HorrorEventKind.Phantom, HorrorPlacement.PlayerEcho, 1, minCoupling: 0.15f, weight: 1.2f, cooldown: 240f, moving: true),
                Spec("distant_metal", "hor_metal_clang_distant", HorrorEventKind.Ambiguous, HorrorPlacement.Distant, 1, weight: 1.5f, cooldown: 90f),
                Spec("floor_thud", "hor_thud_other_floor", HorrorEventKind.Ambiguous, HorrorPlacement.OtherFloor, 1, weight: 1.2f, cooldown: 150f),
                Spec("pipe_knock_fifths", "hor_pipe_knock_fifths", HorrorEventKind.Ambiguous, HorrorPlacement.InsideWall, 1, weight: 0.8f, cooldown: 300f, flag: FlagListenerMet),
                Spec("vending_compressor", "hor_vending_compressor_start", HorrorEventKind.Ambiguous, HorrorPlacement.Distant, 1, weight: 0.6f, cooldown: 400f),
                Spec("salt_settle", "hor_salt_settle_crack", HorrorEventKind.Ambiguous, HorrorPlacement.Distant, 1, weight: 1f, cooldown: 120f),
                Spec("whisper_unintelligible", "hor_whisper_unintelligible", HorrorEventKind.Phantom, HorrorPlacement.NearEar, 1, minCoupling: 0.45f, weight: 0.8f, cooldown: 200f),

                // --- Level 2: noticeable. The player stops and listens. ---
                Spec("breath_near_ear", "hor_breath_near_ear", HorrorEventKind.Phantom, HorrorPlacement.NearEar, 2, minCoupling: 0.35f, weight: 0.7f, cooldown: 400f, still: true),
                Spec("wall_scratch", "hor_scratch_inside_wall", HorrorEventKind.Phantom, HorrorPlacement.InsideWall, 2, minCoupling: 0.2f, weight: 1f, cooldown: 300f),
                Spec("ambient_dropout", "", HorrorEventKind.Phantom, HorrorPlacement.AmbientDropout, 2, minTension: 0.1f, weight: 0.8f, cooldown: 360f),
                Spec("door_handle_adjacent", "hor_door_handle_adjacent", HorrorEventKind.Phantom, HorrorPlacement.AdjacentRoom, 2, minCoupling: 0.25f, weight: 0.8f, cooldown: 300f),
                Spec("vox_off_speaker_name", "hor_vox_off_speaker_ada", HorrorEventKind.Phantom, HorrorPlacement.OffSpeaker, 2, minCoupling: 0.3f, weight: 0.6f, cooldown: 600f, flag: FlagVoxHeard),
                Spec("radio_own_name", "hor_radio_whisper_ada", HorrorEventKind.Phantom, HorrorPlacement.NearEar, 2, minCoupling: 0.5f, weight: 0.5f, cooldown: 600f, flag: FlagRadioObtained),
                Spec("answering_machine_beep", "hor_answering_machine_beep", HorrorEventKind.Phantom, HorrorPlacement.Distant, 2, minCoupling: 0.4f, weight: 0.5f, cooldown: 900f),
                Spec("tv_laughter", "hor_tv_laughter_adjacent", HorrorEventKind.Phantom, HorrorPlacement.AdjacentRoom, 2, minCoupling: 0.5f, weight: 0.5f, cooldown: 900f),
                Spec("choir_swell", "hor_choir_hum_swell", HorrorEventKind.Phantom, HorrorPlacement.Distant, 2, minCoupling: 0.6f, weight: 0.7f, cooldown: 400f),
                // Creature imitations: the most trust-eroding events, kept rare.
                Spec("listener_breath_phantom", "hor_listener_breath_phantom", HorrorEventKind.Phantom, HorrorPlacement.AdjacentRoom, 2, minCoupling: 0.3f, weight: 0.35f, cooldown: 900f, flag: FlagListenerMet),
                Spec("watcher_click_phantom", "hor_watcher_click_phantom", HorrorEventKind.Phantom, HorrorPlacement.BehindPlayer, 2, minCoupling: 0.4f, weight: 0.35f, cooldown: 900f, flag: FlagWatcherMet),
                Spec("hunter_keys_phantom", "hor_hunter_keys_phantom", HorrorEventKind.Phantom, HorrorPlacement.OtherFloor, 2, minCoupling: 0.5f, weight: 0.35f, cooldown: 900f, flag: FlagHunterMet),

                // --- Level 3: shock. Followed by an enforced lull. ---
                Spec("not_this_one_whisper", "hor_whisper_not_this_one", HorrorEventKind.Phantom, HorrorPlacement.NearEar, 3, minCoupling: 0.6f, weight: 0.4f, cooldown: 1500f, still: true),
                Spec("heavy_slam", "hor_slam_heavy_far", HorrorEventKind.Ambiguous, HorrorPlacement.OtherFloor, 3, minTension: 0.15f, weight: 0.4f, cooldown: 1200f),
            };
        }

        private static HorrorEventSpec Spec(string id, string audioEvent, HorrorEventKind kind, HorrorPlacement placement, int escalation,
            float minTension = 0f, float maxTension = 0.7f, float minCoupling = 0f, float weight = 1f, float cooldown = 120f,
            string flag = "", bool moving = false, bool still = false)
        {
            return new HorrorEventSpec
            {
                Id = id,
                AudioEventId = audioEvent,
                Kind = kind,
                Placement = placement,
                Escalation = escalation,
                MinTension = minTension,
                MaxTension = maxTension,
                MinCoupling = minCoupling,
                Weight = weight,
                CooldownSeconds = cooldown,
                RequiresFlag = flag,
                RequiresPlayerMoving = moving,
                RequiresPlayerStill = still
            };
        }
    }
}
