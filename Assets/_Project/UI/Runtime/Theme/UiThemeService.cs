using System;
using System.Collections.Generic;
using HollowBelow.Contracts.Settings;
using HollowBelow.Core.Events;
using HollowBelow.Core.Services;
using HollowBelow.Core.Settings;
using HollowBelow.UI.Domain;
using UnityEngine;
using UnityEngine.UIElements;

namespace HollowBelow.UI
{
    /// <summary>
    /// Applies the UI theme's accessibility state to every <see cref="ThemedDocument"/> (R-08, docs/systems/ui.md):
    /// a11y.ui_scale → panel scale, a11y.high_contrast_prompts → high-contrast tokens, a11y.color_blind_mode →
    /// colour-vision tokens, a11y.reduce_motion → no transitions. Reacts to <see cref="SettingChanged"/>; no per-frame work.
    /// Each distinct PanelSettings asset gets one runtime copy, so scaling never dirties the asset on disk.
    /// </summary>
    public sealed class UiThemeService : IInitializable, IDisposable
    {
        readonly IServiceRegistry m_Registry;
        readonly List<ThemedDocument> m_Documents = new List<ThemedDocument>(16);
        readonly Dictionary<PanelSettings, PanelSettings> m_RuntimePanels = new Dictionary<PanelSettings, PanelSettings>();
        ISettingsService m_Settings;
        IDisposable m_Subscription;

        public UiThemeService(IServiceRegistry registry)
        {
            m_Registry = registry ?? throw new ArgumentNullException(nameof(registry));
        }

        public float UiScale { get; private set; } = 1f;
        public bool HighContrast { get; private set; }
        public ColorVisionMode ColorVision { get; private set; }
        public bool ReduceMotion { get; private set; }

        /// <summary>Raised after the theme state changed and was applied.</summary>
        public event Action Changed;

        public void Initialize()
        {
            m_Settings = m_Registry.Resolve<ISettingsService>();
            m_Subscription = m_Registry.Resolve<IEventBus>().Subscribe<SettingChanged>(OnSettingChanged);
            Read();
        }

        public void Dispose()
        {
            m_Subscription?.Dispose();
            foreach (var p in m_RuntimePanels.Values)
                if (p != null) UnityEngine.Object.Destroy(p);
            m_RuntimePanels.Clear();
        }

        internal void Register(ThemedDocument doc)
        {
            if (doc == null || m_Documents.Contains(doc)) return;
            m_Documents.Add(doc);
            Apply(doc);
        }

        internal void Unregister(ThemedDocument doc) => m_Documents.Remove(doc);

        void OnSettingChanged(SettingChanged e)
        {
            switch (e.Key)
            {
                case SettingKeys.UiScale:
                case SettingKeys.HighContrastPrompts:
                case SettingKeys.ColorBlindMode:
                case SettingKeys.ReduceMotion:
                    Read();
                    break;
            }
        }

        void Read()
        {
            UiScale = UiThemeRules.ClampUiScale(m_Settings.GetFloat(SettingKeys.UiScale, Default(SettingKeys.UiScale)));
            HighContrast = m_Settings.GetBool(SettingKeys.HighContrastPrompts, Default(SettingKeys.HighContrastPrompts) > 0.5f);
            ColorVision = UiThemeRules.ColorVision(m_Settings.GetInt(SettingKeys.ColorBlindMode, (int)Default(SettingKeys.ColorBlindMode)));
            ReduceMotion = m_Settings.GetBool(SettingKeys.ReduceMotion, Default(SettingKeys.ReduceMotion) > 0.5f);
            foreach (var p in m_RuntimePanels.Values)
                if (p != null) p.scale = UiScale;
            for (int i = m_Documents.Count - 1; i >= 0; i--)
            {
                if (m_Documents[i] == null) { m_Documents.RemoveAt(i); continue; }
                ApplyClasses(m_Documents[i].Root);
            }
            Changed?.Invoke();
        }

        static float Default(string key) => SettingKeys.TryGet(key, out var d) ? d.DefaultNumber : 0f;

        void Apply(ThemedDocument doc)
        {
            var document = doc.Document;
            if (document == null) return;
            var source = document.panelSettings;
            if (source != null && doc.scaleWithUiSetting)
            {
                if (!m_RuntimePanels.TryGetValue(source, out var runtime) || runtime == null)
                {
                    runtime = UnityEngine.Object.Instantiate(source);
                    runtime.name = source.name + " (Runtime)";
                    runtime.hideFlags = HideFlags.DontSave;
                    m_RuntimePanels[source] = runtime;
                    // Runtime copies are keys too, so documents that already use a copy are found again.
                    m_RuntimePanels[runtime] = runtime;
                }
                runtime.scale = UiScale;
                if (document.panelSettings != runtime) document.panelSettings = runtime;
            }
            ApplyClasses(doc.Root);
        }

        /// <summary>Applies the managed classes to any root (also usable for elements created after registration).</summary>
        public void ApplyClasses(VisualElement root)
        {
            if (root == null) return;
            var classes = UiThemeRules.ManagedClasses;
            for (int i = 0; i < classes.Length; i++)
                root.EnableInClassList(classes[i], UiThemeRules.ClassEnabled(classes[i], HighContrast, ColorVision, ReduceMotion));
        }
    }
}
