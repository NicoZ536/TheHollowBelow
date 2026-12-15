using System;
using System.Collections.Generic;
using System.Globalization;

namespace HollowBelow.UI.Domain
{
    public enum OptionPage
    {
        Graphics = 0,
        Audio = 1,
        Controls = 2,
        Gameplay = 3,
        Accessibility = 4,
        Language = 5
    }

    public enum OptionControl
    {
        /// <summary>On/off.</summary>
        Toggle = 0,
        /// <summary>Continuous or stepped number between Min and Max.</summary>
        Slider = 1,
        /// <summary>One of <see cref="OptionDescriptor.Choices"/> (numbers or strings).</summary>
        Choice = 2,
        /// <summary>Button that writes <see cref="OptionDescriptor.ActionValue"/> (e.g. reset bindings, recalibrate).</summary>
        Action = 3
    }

    public enum OptionFormat
    {
        Plain = 0,
        Percent = 1,
        Degrees = 2,
        Multiplier = 3
    }

    /// <summary>Engine-free mirror of <c>Contracts.Settings.SettingDefinition</c> (the UI domain may only reference Core).</summary>
    public struct SettingInput
    {
        public string key;
        /// <summary>0 Bool, 1 Int, 2 Float, 3 String (values of <c>Contracts.Settings.SettingKind</c>).</summary>
        public int kind;
        public float defaultNumber;
        public float min;
        public float max;
        public string defaultString;

        public const int KindBool = 0, KindInt = 1, KindFloat = 2, KindString = 3;
    }

    public readonly struct OptionChoice
    {
        public OptionChoice(string labelKey, float number, string text = null)
        {
            LabelKey = labelKey;
            Number = number;
            Text = text;
        }

        public string LabelKey { get; }
        /// <summary>Value for Int/Float settings.</summary>
        public float Number { get; }
        /// <summary>Value for String settings (null for numeric choices).</summary>
        public string Text { get; }
    }

    /// <summary>One generated row of the options screen.</summary>
    public sealed class OptionDescriptor
    {
        public string Key;
        public int Kind;
        public OptionPage Page;
        public OptionControl Control;
        public OptionFormat Format;
        public float Min, Max, Step;
        public float DefaultNumber;
        public string DefaultString;
        public OptionChoice[] Choices = Array.Empty<OptionChoice>();
        /// <summary>For <see cref="OptionControl.Action"/>: the value written when the button is pressed (bool/number settings write 0).</summary>
        public string ActionValue;
        public int Order;
        /// <summary>Row is shown only when the bool setting <see cref="VisibleWhenKey"/> equals <see cref="VisibleWhenValue"/>.</summary>
        public string VisibleWhenKey;
        public bool VisibleWhenValue = true;

        public string LabelKey => "ui.option." + Key;
        public string HintKey => "ui.option." + Key + ".hint";
        public string ActionLabelKey => "ui.option." + Key + ".action";

        public bool IsVisible(Func<string, bool> readBool) =>
            VisibleWhenKey == null || readBool == null || readBool(VisibleWhenKey) == VisibleWhenValue;

        /// <summary>Snaps and clamps a numeric value to the control's range and step.</summary>
        public float Normalize(float value)
        {
            if (float.IsNaN(value)) return DefaultNumber;
            if (Control == OptionControl.Choice && Choices.Length > 0 && Choices[0].Text == null)
            {
                int best = 0;
                for (int i = 1; i < Choices.Length; i++)
                    if (Math.Abs(Choices[i].Number - value) < Math.Abs(Choices[best].Number - value)) best = i;
                return Choices[best].Number;
            }
            float v = value < Min ? Min : (value > Max ? Max : value);
            if (Step > 0f) v = Min + (float)Math.Round((v - Min) / Step) * Step;
            if (Kind == SettingInput.KindInt) v = (float)Math.Round(v);
            return v < Min ? Min : (v > Max ? Max : v);
        }

        /// <summary>Index of the choice matching a value (numbers: nearest; strings: exact, else default/0).</summary>
        public int ChoiceIndex(float number, string text)
        {
            if (Choices.Length == 0) return -1;
            if (Choices[0].Text != null)
            {
                for (int i = 0; i < Choices.Length; i++)
                    if (string.Equals(Choices[i].Text, text, StringComparison.Ordinal)) return i;
                for (int i = 0; i < Choices.Length; i++)
                    if (string.Equals(Choices[i].Text, DefaultString, StringComparison.Ordinal)) return i;
                return 0;
            }
            float n = Normalize(number);
            for (int i = 0; i < Choices.Length; i++)
                if (Math.Abs(Choices[i].Number - n) < 1e-4f) return i;
            return 0;
        }

        /// <summary>Text for slider values (language independent).</summary>
        public string FormatValue(float value)
        {
            switch (Format)
            {
                case OptionFormat.Percent: return Math.Round(value * 100f).ToString(CultureInfo.InvariantCulture) + " %";
                case OptionFormat.Degrees: return Math.Round(value).ToString(CultureInfo.InvariantCulture) + "°";
                case OptionFormat.Multiplier: return value.ToString("0.0#", CultureInfo.InvariantCulture) + "×";
                default:
                    return Kind == SettingInput.KindInt
                        ? Math.Round(value).ToString(CultureInfo.InvariantCulture)
                        : value.ToString("0.##", CultureInfo.InvariantCulture);
            }
        }
    }

    /// <summary>
    /// Generates the options screen from the settings registry (issue #18: "options are generated from SettingKeys.All").
    /// Known keys get curated controls (choices, steps, formats, dependencies); keys added later fall back to a generic
    /// control derived from type and range on a page chosen by prefix, so every setting stays operable without UI code.
    /// </summary>
    public static class OptionsCatalog
    {
        sealed class Rule
        {
            public OptionPage? page;
            public OptionControl? control;
            public OptionFormat format;
            public float step;
            public OptionChoice[] choices;
            public string actionValue;
            public string visibleWhenKey;
            public bool visibleWhenValue = true;
            public int order;
        }

        static readonly Dictionary<string, Rule> s_Rules = BuildRules();

        static OptionChoice[] Numbered(string key, params float[] values)
        {
            var c = new OptionChoice[values.Length];
            for (int i = 0; i < values.Length; i++)
                c[i] = new OptionChoice("ui.option." + key + "." + values[i].ToString(CultureInfo.InvariantCulture), values[i]);
            return c;
        }

        static Dictionary<string, Rule> BuildRules()
        {
            var r = new Dictionary<string, Rule>(StringComparer.Ordinal);
            int o = 0;
            void Add(string key, Rule rule)
            {
                rule.order = o++;
                r[key] = rule;
            }

            // Graphics
            Add("gfx.quality_tier", new Rule { control = OptionControl.Choice, choices = Numbered("gfx.quality_tier", 0, 1, 2, 3) });
            Add("gfx.auto_quality", new Rule());
            Add("gfx.render_scale", new Rule { format = OptionFormat.Percent, step = 0.05f, visibleWhenKey = "gfx.auto_quality", visibleWhenValue = false });
            Add("gfx.upscaler", new Rule { control = OptionControl.Choice, choices = Numbered("gfx.upscaler", 0, 1, 2) });
            Add("gfx.frame_rate_cap", new Rule { control = OptionControl.Choice, choices = Numbered("gfx.frame_rate_cap", 0, 30, 40, 60) });
            Add("gfx.vsync", new Rule());
            Add("gfx.brightness", new Rule { format = OptionFormat.Percent, step = 0.05f });
            Add("gfx.film_grain", new Rule());
            Add("gfx.motion_blur", new Rule());
            Add("gfx.custom_enabled", new Rule());
            Add("gfx.shadow_quality", new Rule { control = OptionControl.Choice, choices = Numbered("gfx.shadow_quality", 0, 1, 2, 3), visibleWhenKey = "gfx.custom_enabled" });
            Add("gfx.ssao", new Rule { control = OptionControl.Choice, choices = Numbered("gfx.ssao", 0, 1, 2, 3), visibleWhenKey = "gfx.custom_enabled" });
            Add("gfx.volumetrics", new Rule { control = OptionControl.Choice, choices = Numbered("gfx.volumetrics", 0, 1, 2, 3), visibleWhenKey = "gfx.custom_enabled" });
            Add("gfx.contact_shadows", new Rule { visibleWhenKey = "gfx.custom_enabled" });
            Add("gfx.texture_quality", new Rule { control = OptionControl.Choice, choices = Numbered("gfx.texture_quality", 0, 1, 2), visibleWhenKey = "gfx.custom_enabled" });
            Add("gfx.particles", new Rule { control = OptionControl.Choice, choices = Numbered("gfx.particles", 0, 1, 2), visibleWhenKey = "gfx.custom_enabled" });
            // Recalibration: clearing the fingerprint makes QualityService report NeedsCalibration.
            Add("gfx.calibration_fingerprint", new Rule { control = OptionControl.Action, actionValue = string.Empty });

            // Gameplay
            Add("gfx.field_of_view", new Rule { page = OptionPage.Gameplay, format = OptionFormat.Degrees, step = 1f });
            Add("game.difficulty", new Rule { page = OptionPage.Gameplay, control = OptionControl.Choice, choices = Numbered("game.difficulty", 0, 1, 2) });

            // Audio
            foreach (var k in new[] { "audio.master_volume", "audio.music_volume", "audio.sfx_volume", "audio.voice_volume", "audio.ambience_volume" })
                Add(k, new Rule { format = OptionFormat.Percent, step = 0.05f });
            Add("audio.dynamic_range", new Rule { control = OptionControl.Choice, choices = Numbered("audio.dynamic_range", 0, 1) });
            Add("audio.mono", new Rule());

            // Controls
            Add("ctrl.look_sensitivity", new Rule { format = OptionFormat.Multiplier, step = 0.05f });
            foreach (var k in new[] { "ctrl.invert_y", "ctrl.crouch_toggle", "ctrl.sprint_toggle", "ctrl.hold_to_press", "ctrl.gamepad_vibration" })
                Add(k, new Rule());
            // Rebinding needs gameplay's InputActionAsset; the shell offers the reset (empty override JSON).
            Add("ctrl.binding_overrides", new Rule { control = OptionControl.Action, actionValue = string.Empty });

            // Language
            Add("loc.language", new Rule { page = OptionPage.Language, control = OptionControl.Choice,
                choices = new[] { new OptionChoice("ui.option.loc.language.de", 0, "de"), new OptionChoice("ui.option.loc.language.en", 0, "en") } });

            // Accessibility
            Add("a11y.subtitles_enabled", new Rule());
            Add("a11y.subtitle_scale", new Rule { format = OptionFormat.Percent, step = 0.05f, visibleWhenKey = "a11y.subtitles_enabled" });
            Add("a11y.subtitle_background", new Rule { format = OptionFormat.Percent, step = 0.05f, visibleWhenKey = "a11y.subtitles_enabled" });
            Add("a11y.speaker_names", new Rule { visibleWhenKey = "a11y.subtitles_enabled" });
            Add("a11y.sound_captions", new Rule());
            Add("a11y.reduce_flashing", new Rule());
            Add("a11y.reduce_motion", new Rule());
            Add("a11y.distortion_intensity", new Rule { format = OptionFormat.Percent, step = 0.05f });
            Add("a11y.camera_shake_scale", new Rule { format = OptionFormat.Percent, step = 0.05f });
            Add("a11y.head_bob", new Rule());
            Add("a11y.color_blind_mode", new Rule { control = OptionControl.Choice, choices = Numbered("a11y.color_blind_mode", 0, 1, 2, 3) });
            Add("a11y.ui_scale", new Rule { format = OptionFormat.Percent, step = 0.05f });
            Add("a11y.high_contrast_prompts", new Rule());
            Add("a11y.screen_reader_menus", new Rule());
            // Bool app state (#134): the action clears it, so the content/photosensitivity warning shows again next start.
            Add("app.content_warning_acknowledged", new Rule { page = OptionPage.Accessibility, control = OptionControl.Action, actionValue = string.Empty });
            return r;
        }

        /// <summary>Page of a key without a curated rule, by prefix.</summary>
        public static OptionPage PageFor(string key)
        {
            if (key == null) return OptionPage.Gameplay;
            if (key.StartsWith("gfx.", StringComparison.Ordinal)) return OptionPage.Graphics;
            if (key.StartsWith("audio.", StringComparison.Ordinal)) return OptionPage.Audio;
            if (key.StartsWith("ctrl.", StringComparison.Ordinal)) return OptionPage.Controls;
            if (key.StartsWith("a11y.", StringComparison.Ordinal)) return OptionPage.Accessibility;
            if (key.StartsWith("loc.", StringComparison.Ordinal)) return OptionPage.Language;
            return OptionPage.Gameplay;
        }

        public static bool HasRule(string key) => key != null && s_Rules.ContainsKey(key);

        public static List<OptionDescriptor> Build(IReadOnlyList<SettingInput> settings)
        {
            var list = new List<OptionDescriptor>();
            if (settings == null) return list;
            for (int i = 0; i < settings.Count; i++)
            {
                var s = settings[i];
                if (string.IsNullOrEmpty(s.key)) continue;
                s_Rules.TryGetValue(s.key, out var rule);
                var d = new OptionDescriptor
                {
                    Key = s.key,
                    Kind = s.kind,
                    Page = rule?.page ?? PageFor(s.key),
                    Min = s.min,
                    Max = s.max,
                    DefaultNumber = s.defaultNumber,
                    DefaultString = s.defaultString ?? string.Empty,
                    Format = rule?.format ?? OptionFormat.Plain,
                    Step = rule != null && rule.step > 0f ? rule.step : (s.kind == SettingInput.KindInt ? 1f : 0f),
                    Order = rule != null ? rule.order : 10000 + i,
                    VisibleWhenKey = rule?.visibleWhenKey,
                    VisibleWhenValue = rule?.visibleWhenValue ?? true,
                    ActionValue = rule?.actionValue,
                };
                if (rule?.choices != null) d.Choices = rule.choices;
                d.Control = rule?.control ?? GenericControl(s);
                if (d.Control == OptionControl.Action && d.ActionValue == null) d.ActionValue = s.defaultString ?? string.Empty;
                list.Add(d);
            }
            list.Sort((a, b) => a.Page != b.Page ? a.Page.CompareTo(b.Page) : a.Order.CompareTo(b.Order));
            return list;
        }

        static OptionControl GenericControl(SettingInput s)
        {
            switch (s.kind)
            {
                case SettingInput.KindBool: return OptionControl.Toggle;
                case SettingInput.KindInt: return OptionControl.Slider;
                case SettingInput.KindFloat: return OptionControl.Slider;
                default: return OptionControl.Action; // unknown strings: "reset to default"
            }
        }
    }
}
