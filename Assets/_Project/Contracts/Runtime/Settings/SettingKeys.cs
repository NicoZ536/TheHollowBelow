using System.Collections.Generic;

namespace HollowBelow.Contracts.Settings
{
    public enum SettingKind
    {
        Bool = 0,
        Int = 1,
        Float = 2,
        String = 3
    }

    /// <summary>Declaration of one user setting: key, type, default and valid range (for UI generation and clamping).</summary>
    public sealed class SettingDefinition
    {
        public SettingDefinition(string key, SettingKind kind, float defaultNumber, float min, float max, string defaultString, string ownerSession)
        {
            Key = key;
            Kind = kind;
            DefaultNumber = defaultNumber;
            Min = min;
            Max = max;
            DefaultString = defaultString ?? string.Empty;
            OwnerSession = ownerSession;
        }

        public string Key { get; }

        public SettingKind Kind { get; }

        /// <summary>Default for Bool (0/1), Int and Float settings.</summary>
        public float DefaultNumber { get; }

        public float Min { get; }

        public float Max { get; }

        public string DefaultString { get; }

        /// <summary>Session that implements the behaviour behind the setting (AGENT_PROTOCOL.md §2).</summary>
        public string OwnerSession { get; }

        public bool DefaultBool => DefaultNumber > 0.5f;

        public int DefaultInt => (int)DefaultNumber;

        public float Clamp(float value) => value < Min ? Min : (value > Max ? Max : value);

        public int Clamp(int value) => value < (int)Min ? (int)Min : (value > (int)Max ? (int)Max : value);
    }

    /// <summary>
    /// Central registry of all user setting keys (written by the options UI of rendering-performance, read by the owning systems).
    /// Only lead-architecture edits this file; request new keys via an "interface-change" issue.
    /// </summary>
    public static class SettingKeys
    {
        // ---- Graphics (owner: rendering-performance) ----
        public const string QualityTier = "gfx.quality_tier";               // int, Contracts.Rendering.QualityTier
        public const string AutoQuality = "gfx.auto_quality";               // bool
        public const string RenderScale = "gfx.render_scale";               // float 0.5..1 (manual when auto is off)
        public const string Upscaler = "gfx.upscaler";                      // int 0=bilinear,1=FSR1,2=STP
        public const string FrameRateCap = "gfx.frame_rate_cap";            // int 0=unlimited,30,40,60
        public const string VSync = "gfx.vsync";                            // bool
        public const string Brightness = "gfx.brightness";                  // float 0.5..1.5 (display calibration)
        public const string FilmGrain = "gfx.film_grain";                   // bool
        public const string FieldOfView = "gfx.field_of_view";              // float 60..100 (owner of behaviour: gameplay-ai camera)
        public const string MotionBlur = "gfx.motion_blur";                 // bool (also forced off by a11y.reduce_motion)
        public const string CustomEnabled = "gfx.custom_enabled";           // bool: per-feature values below override the tier
        public const string ShadowQuality = "gfx.shadow_quality";           // int 0..3 Low..Ultra
        public const string Ssao = "gfx.ssao";                              // int 0..3 Off, Low, Medium, High
        public const string Volumetrics = "gfx.volumetrics";                // int 0..3 Off, Low, Medium, High
        public const string ContactShadows = "gfx.contact_shadows";         // bool
        public const string TextureQuality = "gfx.texture_quality";         // int 0..2 (mip limit / streaming budget)
        public const string Particles = "gfx.particles";                    // int 0..2 (50/100/150 %)
        public const string CalibrationFingerprint = "gfx.calibration_fingerprint"; // string: hardware fingerprint of last calibration

        // ---- Audio (owner: story-audio) ----
        public const string MasterVolume = "audio.master_volume";
        public const string MusicVolume = "audio.music_volume";
        public const string SfxVolume = "audio.sfx_volume";
        public const string VoiceVolume = "audio.voice_volume";
        public const string AmbienceVolume = "audio.ambience_volume";
        public const string DynamicRange = "audio.dynamic_range";           // int 0=full (headphones),1=reduced (speakers/night)
        public const string MonoAudio = "audio.mono";                       // bool (accessibility)

        // ---- Controls (owner: gameplay-ai) ----
        public const string LookSensitivity = "ctrl.look_sensitivity";     // float 0.1..3
        public const string InvertY = "ctrl.invert_y";
        public const string CrouchToggle = "ctrl.crouch_toggle";            // bool: toggle instead of hold
        public const string SprintToggle = "ctrl.sprint_toggle";
        public const string HoldToPress = "ctrl.hold_to_press";             // bool: hold interactions become presses
        public const string GamepadVibration = "ctrl.gamepad_vibration";
        public const string BindingOverrides = "ctrl.binding_overrides";    // string, InputSystem JSON overrides

        // ---- Language (owner: story-audio) ----
        public const string Language = "loc.language";                      // string "de" | "en"

        // ---- Accessibility (owner noted per key) ----
        public const string SubtitlesEnabled = "a11y.subtitles_enabled";    // story-audio
        public const string SubtitleScale = "a11y.subtitle_scale";          // story-audio, float 0.75..2
        public const string SubtitleBackground = "a11y.subtitle_background";// story-audio, float opacity 0..1
        public const string SpeakerNames = "a11y.speaker_names";            // story-audio
        public const string SoundCaptions = "a11y.sound_captions";          // story-audio: captions for important SFX
        public const string CameraShakeScale = "a11y.camera_shake_scale";   // gameplay-ai, float 0..1
        public const string HeadBob = "a11y.head_bob";                      // gameplay-ai
        public const string ReduceMotion = "a11y.reduce_motion";            // rendering + gameplay: no motion blur, reduced sway
        public const string ReduceFlashing = "a11y.reduce_flashing";        // rendering + world lights + story: photosensitivity
        public const string ColorBlindMode = "a11y.color_blind_mode";       // rendering/UI: 0 none,1 protan,2 deutan,3 tritan
        public const string UiScale = "a11y.ui_scale";                      // UI, float 0.8..1.5
        public const string HighContrastPrompts = "a11y.high_contrast_prompts"; // UI
        public const string DistortionIntensity = "a11y.distortion_intensity";  // rendering, float 0..1 (perception effects)
        public const string ScreenReaderMenus = "a11y.screen_reader_menus"; // UI (Unity accessibility module)

        // ---- App/UI state, not localization keys (owner: rendering-performance) ----
        public const string ContentWarningAcknowledged = "app.content_warning_acknowledged"; // bool: first-start content/photosensitivity warning confirmed

        // ---- Gameplay (owner: gameplay-ai) ----
        public const string Difficulty = "game.difficulty";                 // int 0=story,1=standard,2=hard

        private static readonly SettingDefinition[] Definitions =
        {
            Int(QualityTier, 1, 0, 3, "rendering-performance"),
            Bool(AutoQuality, true, "rendering-performance"),
            Float(RenderScale, 0.75f, 0.5f, 1f, "rendering-performance"),
            Int(Upscaler, 1, 0, 2, "rendering-performance"),
            Int(FrameRateCap, 0, 0, 60, "rendering-performance"),
            Bool(VSync, true, "rendering-performance"),
            Float(Brightness, 1f, 0.5f, 1.5f, "rendering-performance"),
            Bool(FilmGrain, true, "rendering-performance"),
            Float(FieldOfView, 70f, 60f, 100f, "gameplay-ai"),
            Bool(MotionBlur, false, "rendering-performance"),
            Bool(CustomEnabled, false, "rendering-performance"),
            Int(ShadowQuality, 1, 0, 3, "rendering-performance"),
            Int(Ssao, 1, 0, 3, "rendering-performance"),
            Int(Volumetrics, 1, 0, 3, "rendering-performance"),
            Bool(ContactShadows, true, "rendering-performance"),
            Int(TextureQuality, 1, 0, 2, "rendering-performance"),
            Int(Particles, 1, 0, 2, "rendering-performance"),
            Str(CalibrationFingerprint, string.Empty, "rendering-performance"),

            Float(MasterVolume, 1f, 0f, 1f, "story-audio"),
            Float(MusicVolume, 0.8f, 0f, 1f, "story-audio"),
            Float(SfxVolume, 1f, 0f, 1f, "story-audio"),
            Float(VoiceVolume, 1f, 0f, 1f, "story-audio"),
            Float(AmbienceVolume, 1f, 0f, 1f, "story-audio"),
            Int(DynamicRange, 0, 0, 1, "story-audio"),
            Bool(MonoAudio, false, "story-audio"),

            Float(LookSensitivity, 1f, 0.1f, 3f, "gameplay-ai"),
            Bool(InvertY, false, "gameplay-ai"),
            Bool(CrouchToggle, true, "gameplay-ai"),
            Bool(SprintToggle, false, "gameplay-ai"),
            Bool(HoldToPress, false, "gameplay-ai"),
            Bool(GamepadVibration, true, "gameplay-ai"),
            Str(BindingOverrides, string.Empty, "gameplay-ai"),

            Str(Language, "de", "story-audio"),

            Bool(SubtitlesEnabled, true, "story-audio"),
            Float(SubtitleScale, 1f, 0.75f, 2f, "story-audio"),
            Float(SubtitleBackground, 0.6f, 0f, 1f, "story-audio"),
            Bool(SpeakerNames, true, "story-audio"),
            Bool(SoundCaptions, false, "story-audio"),
            Float(CameraShakeScale, 1f, 0f, 1f, "gameplay-ai"),
            Bool(HeadBob, true, "gameplay-ai"),
            Bool(ReduceMotion, false, "rendering-performance"),
            Bool(ReduceFlashing, false, "rendering-performance"),
            Int(ColorBlindMode, 0, 0, 3, "rendering-performance"),
            Float(UiScale, 1f, 0.8f, 1.5f, "rendering-performance"),
            Bool(HighContrastPrompts, false, "rendering-performance"),
            Float(DistortionIntensity, 1f, 0f, 1f, "rendering-performance"),
            Bool(ScreenReaderMenus, false, "rendering-performance"),

            Bool(ContentWarningAcknowledged, false, "rendering-performance"),

            Int(Difficulty, 1, 0, 2, "gameplay-ai")
        };

        private static Dictionary<string, SettingDefinition> _byKey;

        public static IReadOnlyList<SettingDefinition> All => Definitions;

        public static bool TryGet(string key, out SettingDefinition definition)
        {
            if (_byKey == null)
            {
                var map = new Dictionary<string, SettingDefinition>(Definitions.Length);
                foreach (SettingDefinition d in Definitions)
                {
                    map.Add(d.Key, d);
                }

                _byKey = map;
            }

            if (key == null)
            {
                definition = null;
                return false;
            }

            return _byKey.TryGetValue(key, out definition);
        }

        private static SettingDefinition Bool(string key, bool value, string owner) => new SettingDefinition(key, SettingKind.Bool, value ? 1f : 0f, 0f, 1f, null, owner);

        private static SettingDefinition Int(string key, int value, int min, int max, string owner) => new SettingDefinition(key, SettingKind.Int, value, min, max, null, owner);

        private static SettingDefinition Float(string key, float value, float min, float max, string owner) => new SettingDefinition(key, SettingKind.Float, value, min, max, null, owner);

        private static SettingDefinition Str(string key, string value, string owner) => new SettingDefinition(key, SettingKind.String, 0f, 0f, 0f, value, owner);
    }
}
