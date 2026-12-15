using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace HollowBelow.UI.Domain
{
    /// <summary>
    /// English/German texts of the UI shell. The localization service (story-audio) is asked first; these are the
    /// fallbacks and the source of <c>UI/Localization/ui_shell.tsv</c> (generated, same format as story-audio's tables).
    /// The content warning text was confirmed by story-audio (canon owner, #135).
    /// </summary>
    public static class UiShellStrings
    {
        static readonly Dictionary<string, (string en, string de)> s_Texts = Build();

        static Dictionary<string, (string en, string de)> Build()
        {
            var t = new Dictionary<string, (string en, string de)>(StringComparer.Ordinal);
            void A(string key, string en, string de) => t.Add(key, (en, de));

            // ---- warning
            A("ui.shell.warning.title", "Before you begin", "Bevor du beginnst");
            A("ui.shell.warning.content", "The Hollow Below is a psychological horror game. It contains death and dead bodies, violence (mostly heard, not shown), self-harm, a fatal house fire, unethical human experiments, themes of loss and guilt, sudden loud sounds, and sustained ringing and low humming tones.",
              "The Hollow Below ist ein psychologisches Horrorspiel. Es enthält Tod und Leichen, Gewalt (überwiegend hörbar, nicht gezeigt), Selbstverletzung, einen tödlichen Wohnungsbrand, unethische Menschenversuche, Themen wie Verlust und Schuld, plötzliche laute Geräusche sowie anhaltende Pfeif- und Brummtöne.");
            A("ui.shell.warning.photosensitivity", "Photosensitivity warning: some scenes contain flickering lights and flashes. You can reduce them in Options › Accessibility › Reduce flashing.",
              "Photosensitivitätswarnung: Einige Szenen enthalten flackerndes Licht und Blitze. Du kannst sie unter Optionen › Barrierefreiheit › Blitze reduzieren abschwächen.");
            A("ui.shell.warning.continue", "Continue", "Weiter");
            A("ui.shell.warning.accessibility", "Accessibility options", "Barrierefreiheit");

            // ---- main menu
            A("ui.shell.main.continue", "Continue", "Fortsetzen");
            A("ui.shell.main.new_game", "New game", "Neues Spiel");
            A("ui.shell.main.load", "Load game", "Spiel laden");
            A("ui.shell.main.options", "Options", "Optionen");
            A("ui.shell.main.quit", "Quit", "Beenden");

            // ---- pause
            A("ui.shell.pause.title", "Paused", "Pause");
            A("ui.shell.pause.resume", "Resume", "Weiterspielen");
            A("ui.shell.pause.load", "Load game", "Spiel laden");
            A("ui.shell.pause.options", "Options", "Optionen");
            A("ui.shell.pause.main_menu", "Main menu", "Hauptmenü");
            A("ui.shell.pause.quit", "Quit game", "Spiel beenden");

            // ---- load
            A("ui.shell.load.title", "Load game", "Spiel laden");
            A("ui.shell.load.empty", "No saved games yet.", "Noch keine Spielstände.");
            A("ui.shell.load.slot.autosave", "Autosave", "Automatisch gespeichert");
            A("ui.shell.load.slot.checkpoint", "Checkpoint", "Checkpoint");
            A("ui.shell.load.slot.manual", "Save {0}", "Spielstand {0}");
            A("ui.shell.load.playtime", "Playtime {0}", "Spielzeit {0}");
            A("ui.shell.load.unreadable", "Damaged save", "Beschädigter Spielstand");

            // ---- confirmation
            A("ui.shell.confirm.yes", "Yes", "Ja");
            A("ui.shell.confirm.no", "No", "Nein");
            A("ui.shell.confirm.new_game", "Start a new game? Your automatic saves will be replaced as you play.",
              "Neues Spiel beginnen? Die automatischen Spielstände werden beim Spielen überschrieben.");
            A("ui.shell.confirm.main_menu", "Return to the main menu? Progress since the last save will be lost.",
              "Zurück zum Hauptmenü? Fortschritt seit dem letzten Speichern geht verloren.");
            A("ui.shell.confirm.quit", "Quit the game? Progress since the last save will be lost.",
              "Spiel beenden? Fortschritt seit dem letzten Speichern geht verloren.");
            A("ui.shell.confirm.load", "Load this save? Progress since the last save will be lost.",
              "Diesen Spielstand laden? Fortschritt seit dem letzten Speichern geht verloren.");

            // ---- misc
            A("ui.shell.back", "Back", "Zurück");
            A("ui.shell.busy", "Loading…", "Lädt …");
            A("ui.shell.error.flow_failed", "The game could not be loaded. You are back in the main menu.",
              "Das Spiel konnte nicht geladen werden. Du bist wieder im Hauptmenü.");
            A("ui.shell.on", "On", "An");
            A("ui.shell.off", "Off", "Aus");
            A("ui.shell.options.title", "Options", "Optionen");
            A("ui.shell.options.reset_page", "Reset page", "Seite zurücksetzen");
            A("ui.shell.options.page.graphics", "Graphics", "Grafik");
            A("ui.shell.options.page.audio", "Audio", "Audio");
            A("ui.shell.options.page.controls", "Controls", "Steuerung");
            A("ui.shell.options.page.gameplay", "Gameplay", "Spiel");
            A("ui.shell.options.page.accessibility", "Accessibility", "Barrierefreiheit");
            A("ui.shell.options.page.language", "Language", "Sprache");

            // ---- option labels (ui.option.<key>) and choices (ui.option.<key>.<value>)
            A("ui.option.gfx.quality_tier", "Quality", "Qualität");
            A("ui.option.gfx.quality_tier.0", "Low", "Niedrig");
            A("ui.option.gfx.quality_tier.1", "Medium", "Mittel");
            A("ui.option.gfx.quality_tier.2", "High", "Hoch");
            A("ui.option.gfx.quality_tier.3", "Ultra", "Ultra");
            A("ui.option.gfx.auto_quality", "Automatic quality", "Automatische Qualität");
            A("ui.option.gfx.auto_quality.hint", "Keeps the frame rate stable by lowering resolution and effects when needed.",
              "Hält die Bildrate stabil, indem bei Bedarf Auflösung und Effekte reduziert werden.");
            A("ui.option.gfx.render_scale", "Render resolution", "Renderauflösung");
            A("ui.option.gfx.upscaler", "Upscaling", "Hochskalierung");
            A("ui.option.gfx.upscaler.0", "Bilinear", "Bilinear");
            A("ui.option.gfx.upscaler.1", "FSR 1", "FSR 1");
            A("ui.option.gfx.upscaler.2", "STP", "STP");
            A("ui.option.gfx.frame_rate_cap", "Frame rate limit", "Bildratenlimit");
            A("ui.option.gfx.frame_rate_cap.0", "Display", "Bildschirm");
            A("ui.option.gfx.frame_rate_cap.30", "30 FPS", "30 FPS");
            A("ui.option.gfx.frame_rate_cap.40", "40 FPS", "40 FPS");
            A("ui.option.gfx.frame_rate_cap.60", "60 FPS", "60 FPS");
            A("ui.option.gfx.vsync", "VSync", "VSync");
            A("ui.option.gfx.brightness", "Brightness", "Helligkeit");
            A("ui.option.gfx.brightness.hint", "Dark areas should be dark, but shapes in them should still be recognisable.", "Dunkle Bereiche sollen dunkel sein, Formen darin aber noch erkennbar.");
            A("ui.option.gfx.film_grain", "Film grain", "Filmkorn");
            A("ui.option.gfx.motion_blur", "Motion blur", "Bewegungsunschärfe");
            A("ui.option.gfx.custom_enabled", "Custom settings", "Benutzerdefiniert");
            A("ui.option.gfx.shadow_quality", "Shadows", "Schatten");
            A("ui.option.gfx.shadow_quality.0", "Low", "Niedrig");
            A("ui.option.gfx.shadow_quality.1", "Medium", "Mittel");
            A("ui.option.gfx.shadow_quality.2", "High", "Hoch");
            A("ui.option.gfx.shadow_quality.3", "Ultra", "Ultra");
            foreach (var k in new[] { "gfx.ssao", "gfx.volumetrics" })
            {
                A("ui.option." + k + ".0", "Off", "Aus");
                A("ui.option." + k + ".1", "Low", "Niedrig");
                A("ui.option." + k + ".2", "Medium", "Mittel");
                A("ui.option." + k + ".3", "High", "Hoch");
            }
            A("ui.option.gfx.ssao", "Ambient occlusion", "Umgebungsverdeckung");
            A("ui.option.gfx.volumetrics", "Volumetric fog", "Volumetrischer Nebel");
            A("ui.option.gfx.contact_shadows", "Contact shadows", "Kontaktschatten");
            A("ui.option.gfx.texture_quality", "Textures", "Texturen");
            A("ui.option.gfx.texture_quality.0", "Low", "Niedrig");
            A("ui.option.gfx.texture_quality.1", "Medium", "Mittel");
            A("ui.option.gfx.texture_quality.2", "High", "Hoch");
            A("ui.option.gfx.particles", "Particles", "Partikel");
            A("ui.option.gfx.particles.0", "Low", "Niedrig");
            A("ui.option.gfx.particles.1", "Medium", "Mittel");
            A("ui.option.gfx.particles.2", "High", "Hoch");
            A("ui.option.gfx.calibration_fingerprint", "Performance calibration", "Leistungskalibrierung");
            A("ui.option.gfx.calibration_fingerprint.action", "Recalibrate on next start", "Beim nächsten Start neu kalibrieren");
            A("ui.option.gfx.field_of_view", "Field of view", "Sichtfeld");
            A("ui.option.game.difficulty", "Difficulty", "Schwierigkeit");
            A("ui.option.game.difficulty.0", "Story", "Story");
            A("ui.option.game.difficulty.1", "Standard", "Standard");
            A("ui.option.game.difficulty.2", "Hard", "Schwer");

            A("ui.option.audio.master_volume", "Master volume", "Gesamtlautstärke");
            A("ui.option.audio.music_volume", "Music", "Musik");
            A("ui.option.audio.sfx_volume", "Effects", "Effekte");
            A("ui.option.audio.voice_volume", "Voices", "Stimmen");
            A("ui.option.audio.ambience_volume", "Ambience", "Atmosphäre");
            A("ui.option.audio.dynamic_range", "Dynamic range", "Dynamikumfang");
            A("ui.option.audio.dynamic_range.0", "Full (headphones)", "Voll (Kopfhörer)");
            A("ui.option.audio.dynamic_range.1", "Reduced (speakers)", "Reduziert (Lautsprecher)");
            A("ui.option.audio.mono", "Mono audio", "Mono-Audio");

            A("ui.option.ctrl.look_sensitivity", "Look sensitivity", "Blickempfindlichkeit");
            A("ui.option.ctrl.invert_y", "Invert vertical look", "Vertikal invertieren");
            A("ui.option.ctrl.crouch_toggle", "Crouch: toggle", "Ducken umschalten");
            A("ui.option.ctrl.sprint_toggle", "Sprint: toggle", "Sprinten umschalten");
            A("ui.option.ctrl.hold_to_press", "Hold actions as presses", "Halten durch Drücken ersetzen");
            A("ui.option.ctrl.gamepad_vibration", "Controller vibration", "Controller-Vibration");
            A("ui.option.ctrl.binding_overrides", "Key bindings", "Tastenbelegung");
            A("ui.option.ctrl.binding_overrides.action", "Reset to defaults", "Auf Standard zurücksetzen");

            A("ui.option.loc.language", "Language", "Sprache");
            A("ui.option.loc.language.de", "Deutsch", "Deutsch");
            A("ui.option.loc.language.en", "English", "English");

            A("ui.option.a11y.subtitles_enabled", "Subtitles", "Untertitel");
            A("ui.option.a11y.subtitle_scale", "Subtitle size", "Untertitelgröße");
            A("ui.option.a11y.subtitle_background", "Subtitle background", "Untertitelhintergrund");
            A("ui.option.a11y.speaker_names", "Speaker names", "Sprechernamen");
            A("ui.option.a11y.sound_captions", "Sound captions", "Geräuschuntertitel");
            A("ui.option.a11y.reduce_flashing", "Reduce flashing", "Blitze reduzieren");
            A("ui.option.a11y.reduce_motion", "Reduce motion", "Bewegung reduzieren");
            A("ui.option.a11y.distortion_intensity", "Perception effects", "Wahrnehmungseffekte");
            A("ui.option.a11y.camera_shake_scale", "Camera shake", "Kamerawackeln");
            A("ui.option.a11y.head_bob", "Head bob", "Kopfbewegung");
            A("ui.option.a11y.color_blind_mode", "Colour vision", "Farbsehen");
            A("ui.option.a11y.color_blind_mode.0", "Standard", "Standard");
            A("ui.option.a11y.color_blind_mode.1", "Protanopia", "Protanopie");
            A("ui.option.a11y.color_blind_mode.2", "Deuteranopia", "Deuteranopie");
            A("ui.option.a11y.color_blind_mode.3", "Tritanopia", "Tritanopie");
            A("ui.option.a11y.ui_scale", "Interface size", "Oberflächengröße");
            A("ui.option.a11y.high_contrast_prompts", "High-contrast interface", "Kontrastreiche Oberfläche");
            A("ui.option.a11y.screen_reader_menus", "Screen reader (menus)", "Bildschirmleser (Menüs)");
            A("ui.option.app.content_warning_acknowledged", "Content warning", "Inhaltswarnung");
            A("ui.option.app.content_warning_acknowledged.action", "Show again at next start", "Beim nächsten Start erneut zeigen");
            return t;
        }

        public static IEnumerable<string> Keys => s_Texts.Keys;

        public static bool Has(string key) => key != null && s_Texts.ContainsKey(key);

        /// <summary>Fallback text for a language code ("de" → German, everything else English); null if unknown.</summary>
        public static string Fallback(string key, string language)
        {
            if (key == null || !s_Texts.TryGetValue(key, out var t)) return null;
            return string.Equals(language, "de", StringComparison.OrdinalIgnoreCase) ? t.de : t.en;
        }

        /// <summary>Readable last resort for keys nobody translated yet ("ui.option.foo.bar_baz" → "Bar baz").</summary>
        public static string Humanize(string key)
        {
            if (string.IsNullOrEmpty(key)) return string.Empty;
            int dot = key.LastIndexOf('.');
            string last = (dot >= 0 ? key.Substring(dot + 1) : key).Replace('_', ' ');
            return last.Length == 0 ? key : char.ToUpperInvariant(last[0]) + last.Substring(1);
        }

        /// <summary>Content of <c>UI/Localization/ui_shell.tsv</c> (story-audio format: key, en, de; sorted).</summary>
        public static string BuildTsv()
        {
            var keys = new List<string>(s_Texts.Keys);
            keys.Sort(StringComparer.Ordinal);
            var sb = new StringBuilder();
            sb.Append("key\ten\tde\n");
            sb.Append("# UI shell strings (rendering-performance, generated by UiShellStrings.BuildTsv). Keys: ui.shell.*, ui.option.*\n");
            foreach (var k in keys)
            {
                var t = s_Texts[k];
                sb.Append(k).Append('\t').Append(t.en).Append('\t').Append(t.de).Append('\n');
            }
            return sb.ToString();
        }

        // ------------------------------------------------------------ save slot rows

        /// <summary>Title key and argument of a save slot ("slot_3" → manual 3).</summary>
        public static (string key, string arg) SlotTitle(string slotId)
        {
            if (slotId == "autosave") return ("ui.shell.load.slot.autosave", null);
            if (slotId == "checkpoint") return ("ui.shell.load.slot.checkpoint", null);
            if (slotId != null && slotId.StartsWith("slot_", StringComparison.Ordinal)) return ("ui.shell.load.slot.manual", slotId.Substring(5));
            return ("ui.shell.load.slot.manual", slotId);
        }

        /// <summary>"h:mm" (or "m min" below one hour) for a playtime in seconds.</summary>
        public static string FormatPlaytime(double seconds)
        {
            if (double.IsNaN(seconds) || seconds < 0) seconds = 0;
            int total = (int)(seconds / 60.0);
            int h = total / 60, m = total % 60;
            return h > 0 ? h.ToString(CultureInfo.InvariantCulture) + ":" + m.ToString("00", CultureInfo.InvariantCulture)
                         : m.ToString(CultureInfo.InvariantCulture) + " min";
        }

        /// <summary>Local date/time of an ISO-8601 UTC save time ("" if unparsable).</summary>
        public static string FormatSavedAt(string savedAtUtc, TimeZoneInfo zone, string language)
        {
            if (!DateTime.TryParse(savedAtUtc, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out var utc))
                return string.Empty;
            var local = TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), zone ?? TimeZoneInfo.Utc);
            return string.Equals(language, "de", StringComparison.OrdinalIgnoreCase)
                ? local.ToString("dd.MM.yyyy HH:mm", CultureInfo.InvariantCulture)
                : local.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);
        }
    }
}
