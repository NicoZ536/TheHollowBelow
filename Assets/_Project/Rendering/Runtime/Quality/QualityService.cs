using System;
using HollowBelow.Contracts.Performance;
using HollowBelow.Contracts.Rendering;
using HollowBelow.Contracts.Settings;
using HollowBelow.Core.Events;
using HollowBelow.Core.Flow;
using HollowBelow.Core.Logging;
using HollowBelow.Core.Services;
using HollowBelow.Core.Settings;
using HollowBelow.Core.Ticking;
using HollowBelow.Rendering.Domain;
using UnityEngine;

namespace HollowBelow.Rendering
{
    /// <summary>
    /// Implements <see cref="IQualityService"/> (docs/systems/rendering.md). Owns the graphics state:
    /// <list type="bullet">
    /// <item>resolves the contract tier (gfx.quality_tier) and the hardware into a built-in profile – tier Medium on a
    ///   MacBook Neo is the dedicated "MacBook Neo Optimized" profile,</item>
    /// <item>composes it with the player's gfx.*/a11y.* settings and applies it to URP at runtime without restart,</item>
    /// <item>runs the adaptive quality controller on the GPU/CPU timings of <see cref="IPerformanceMonitor"/>,</item>
    /// <item>publishes <see cref="QualityTierChanged"/> and an honest "target unreachable" signal.</item>
    /// </list>
    /// Persistence exclusively through <see cref="ISettingsService"/> (ADR-028).
    /// </summary>
    public sealed class QualityService : IQualityService, IInitializable, ITickable, IDisposable
    {
        const string Channel = "Rendering";

        readonly IServiceRegistry m_Registry;
        readonly bool m_Headless;

        RenderingConfig m_Config;
        UrpSettingsApplier m_Applier;
        QualityVolumeController m_Volume;
        CameraConfigurator m_Cameras;
        LightBudget m_LightBudget;

        ISettingsService m_Settings;
        IEventBus m_Events;
        IPerformanceMonitor m_Monitor;
        IGameStateService m_GameState;
        IDisposable m_SettingSubscription, m_StateSubscription, m_TickRegistration, m_BudgetRegistration;

        HardwareInfo m_Hardware;
        HardwareClass m_HardwareClass;
        GraphicsProfileId m_Profile;
        int m_Tier = ProfileResolver.TierMedium;
        bool m_AutoQuality = true;
        bool m_Custom;
        GraphicsSettingsData m_Baseline;
        GraphicsSettingsData m_Effective;
        GraphicsSettingsData m_Override;
        GraphicsProfileId m_OverrideProfile;
        AdaptiveQualityController m_Controller;
        bool m_SamplingActive = true;
        bool m_Initialized;

        public QualityService(IServiceRegistry registry, bool headless)
        {
            m_Registry = registry ?? throw new ArgumentNullException(nameof(registry));
            m_Headless = headless;
        }

        // ================================================================== IQualityService

        public QualityTier CurrentTier => (QualityTier)m_Tier;

        public bool AutoQualityEnabled => m_AutoQuality;

        public float CurrentRenderScale => m_Effective != null ? m_Effective.renderScale : 1f;

        public void SetTier(QualityTier tier) => m_Settings?.SetInt(SettingKeys.QualityTier, (int)tier);

        public void SetAutoQuality(bool enabled) => m_Settings?.SetBool(SettingKeys.AutoQuality, enabled);

        // ================================================================== extended API (rendering-performance internal)

        public RenderingConfig Config => m_Config;
        public HardwareInfo Hardware => m_Hardware;
        public HardwareClass HardwareClass => m_HardwareClass;

        /// <summary>Profile the current tier resolves to on this hardware, or <see cref="GraphicsProfileId.Custom"/> when gfx.custom_enabled is set.</summary>
        public GraphicsProfileId ActiveProfile => m_Custom ? GraphicsProfileId.Custom : m_Profile;

        /// <summary>Profile + player options, before adaptive adjustments. Copy.</summary>
        public GraphicsSettingsData BaselineSettings => m_Baseline?.Clone();

        /// <summary>Settings currently applied. Copy.</summary>
        public GraphicsSettingsData EffectiveSettings => m_Effective?.Clone();

        /// <summary>Adaptive controller (read-only use: level, last decision, bound, timings).</summary>
        public AdaptiveQualityController Adaptive => m_Controller;

        public FrameSample LastSample { get; private set; }

        /// <summary>True when the frame budget cannot be met by quality reduction (issue #57). See <see cref="TargetUnreachableReason"/>.</summary>
        public bool TargetUnreachable => m_Controller != null && m_Controller.TargetUnreachable;
        public string TargetUnreachableReason => m_Controller != null ? m_Controller.TargetUnreachableReason : string.Empty;

        /// <summary>Lower tier the UI may suggest while the target is unreachable on the GPU (null when none).</summary>
        public QualityTier? SuggestedLowerTier =>
            TargetUnreachable && m_Controller.Bound != PerformanceBound.Cpu && m_Tier > ProfileResolver.TierLow ? (QualityTier?)(m_Tier - 1) : null;

        /// <summary>Calibration has not run on this hardware yet (gfx.calibration_fingerprint differs from the current machine).</summary>
        public bool NeedsCalibration => m_Settings != null &&
            HardwareFingerprint.NeedsCalibration(m_Settings.GetString(SettingKeys.CalibrationFingerprint, string.Empty), m_Hardware);

        /// <summary>Calibration finished: remembers this hardware so the first-launch calibration does not repeat.</summary>
        public void MarkCalibrated() => m_Settings?.SetString(SettingKeys.CalibrationFingerprint, HardwareFingerprint.Of(m_Hardware));

        public event Action<GraphicsSettingsData> SettingsApplied;
        public event Action<bool, string> TargetUnreachableChanged;

        public bool HasOverride => m_Override != null;

        /// <summary>
        /// Calibration only: applies <paramref name="settings"/> exactly (adaptive suspended), using the pipeline
        /// template of <paramref name="profile"/>, until <see cref="EndOverride"/>.
        /// </summary>
        public void BeginOverride(GraphicsProfileId profile, GraphicsSettingsData settings)
        {
            if (settings == null) throw new ArgumentNullException(nameof(settings));
            m_Override = SettingsValidator.Sanitize(settings);
            m_OverrideProfile = profile;
            if (m_Controller != null) m_Controller.Enabled = false;
            m_Applier?.UseTemplate(m_Config.TemplateFor(profile));
            ApplyEffective(m_Override);
        }

        /// <summary>
        /// Evaluation only (R-02): forces a renderer of the active template on all base cameras, e.g.
        /// <see cref="RenderingConfig.evaluationRendererDeferredPlus"/>. -1 restores the quality-driven choice.
        /// Returns false if the template has no renderer at that index.
        /// </summary>
        public bool SetRendererOverride(int index)
        {
            if (m_Applier == null) return false;
            if (index >= 0 && !m_Applier.HasRenderer(index)) return false;
            m_Applier.RendererOverride = index;
            m_Cameras?.Invalidate();
            return true;
        }

        public void EndOverride()
        {
            m_Override = null;
            if (m_Applier != null) m_Applier.RendererOverride = -1;
            Rebuild();
        }

        // ================================================================== lifetime

        public void Initialize()
        {
            m_Settings = m_Registry.Resolve<ISettingsService>();
            m_Events = m_Registry.Resolve<IEventBus>();
            var ticks = m_Registry.Resolve<ITickScheduler>();
            m_Registry.TryResolve(out m_Monitor);
            m_Registry.TryResolve(out m_GameState);

            m_Config = RenderingConfig.Load();
            m_Hardware = HardwareProbe.Capture();
            m_HardwareClass = HardwareClassifier.Classify(m_Hardware);

            if (!m_Headless)
            {
                m_Applier = new UrpSettingsApplier(m_Config);
                m_Volume = new QualityVolumeController();
                m_Volume.Create();
                m_Cameras = new CameraConfigurator(m_Applier);
                m_Cameras.Enable();
                m_LightBudget = new LightBudget(m_Cameras);
                m_BudgetRegistration = ticks.Register(m_LightBudget, TickPhase.LateUpdate, 10, LightBudget.UpdateInterval);
                VolumetricBeam.DefaultMaterial = m_Config.volumetricBeamMaterial;
                WeatheringController.SetDefaultNoise(m_Config.weatheringNoiseMap);
                WeatheringController.PublishDefaults();
            }

            m_SettingSubscription = m_Events.Subscribe<SettingChanged>(OnSettingChanged);
            m_StateSubscription = m_Events.Subscribe<GameStateChanged>(OnGameStateChanged);
            if (m_GameState != null) m_SamplingActive = IsSamplingState(m_GameState.Current);
            m_TickRegistration = ticks.Register(this, TickPhase.LateUpdate, 100);

            m_Initialized = true;
            Rebuild();
            Log.Info(Channel, "Hardware " + m_Hardware.graphicsDeviceName + " (" + m_HardwareClass + "), tier " + CurrentTier +
                              ", profile " + BuiltInProfiles.DisplayName(m_Profile));
        }

        public void Dispose()
        {
            m_TickRegistration?.Dispose();
            m_BudgetRegistration?.Dispose();
            m_SettingSubscription?.Dispose();
            m_StateSubscription?.Dispose();
            m_Cameras?.Disable();
            m_LightBudget?.RestoreAuthoredShadows();
            m_Applier?.Uninstall();
            m_Volume?.Destroy();
            m_Initialized = false;
        }

        // ================================================================== per frame

        public void Tick(float deltaTime)
        {
            var sample = ReadSample();
            LastSample = sample;
            if (m_Controller == null || !m_Controller.Enabled || m_Override != null || !m_SamplingActive || !Application.isFocused)
                return;
            if (m_Controller.AddSample(sample))
                ApplyEffective(m_Controller.CurrentSettings);
        }

        FrameSample ReadSample()
        {
            double now = Time.realtimeSinceStartupAsDouble;
            if (m_Monitor == null)
                return new FrameSample(now, Time.unscaledDeltaTime * 1000.0, double.NaN, double.NaN);
            var s = m_Monitor.GetSnapshot();
            return new FrameSample(now,
                s.FrameTimeMs > 0f ? s.FrameTimeMs : Time.unscaledDeltaTime * 1000.0,
                s.CpuMainThreadMs > 0f ? s.CpuMainThreadMs : double.NaN,
                s.GpuFrameMs > 0f ? s.GpuFrameMs : double.NaN);
        }

        // ================================================================== events

        void OnSettingChanged(SettingChanged e)
        {
            string key = e.Key;
            if (key == null) return;
            if (key.StartsWith("gfx.", StringComparison.Ordinal) || key == SettingKeys.ReduceMotion)
                Rebuild();
        }

        void OnGameStateChanged(GameStateChanged e)
        {
            m_SamplingActive = IsSamplingState(e.Current);
            m_Controller?.ClearWindows(); // loading, menus and pauses are not representative
            m_Monitor?.ResetWindow();
        }

        static bool IsSamplingState(GameState state) => state == GameState.Playing || state == GameState.Cutscene;

        // ================================================================== composition

        void Rebuild()
        {
            if (!m_Initialized) return;
            int previousTier = m_Tier;
            var def = Definition(SettingKeys.QualityTier);
            m_Tier = m_Settings.HasValue(SettingKeys.QualityTier)
                ? def.Clamp(m_Settings.GetInt(SettingKeys.QualityTier, def.DefaultInt))
                : ProfileResolver.DefaultTier(m_HardwareClass);
            m_Profile = ProfileResolver.ForTier(m_Tier, m_HardwareClass);

            var options = ReadOptions();
            m_AutoQuality = options.autoQuality;
            m_Custom = options.customEnabled;

            var composed = GraphicsSettingsComposer.Compose(BuiltInProfiles.Create(m_Profile), options);
            if (!m_Hardware.supportsComputeShaders && composed.upscaler == UpscalerMode.Stp)
                composed.upscaler = UpscalerMode.Fsr1; // STP needs compute; make the fallback explicit
            // After composition, so custom texture choices are bounded by the machine's memory too.
            m_Baseline = SettingsValidator.Sanitize(MemoryBudgetPlanner.ClampToHardware(composed, m_Hardware));

            var ladder = new QualityLadder(m_Baseline);
            if (m_Controller == null)
            {
                m_Controller = new AdaptiveQualityController(ladder, m_Baseline.FrameBudgetMs, m_Config.adaptive);
                m_Controller.TargetUnreachableChanged += OnTargetUnreachableChanged;
            }
            else
            {
                m_Controller.Reset(ladder, m_Baseline.FrameBudgetMs);
            }
            m_Controller.Enabled = m_AutoQuality && m_Override == null;

            if (m_Override == null)
            {
                // Custom shadows come from the tier named by gfx.shadow_quality, whose template carries the matching shadow tiers.
                var templateProfile = m_Custom
                    ? ProfileResolver.ForTier(GraphicsSettingsComposer.CustomShadowTier(options), m_HardwareClass)
                    : m_Profile;
                m_Applier?.UseTemplate(m_Config.TemplateFor(templateProfile));
                ApplyEffective(m_Controller.CurrentSettings);
            }

            if (previousTier != m_Tier)
                m_Events.Publish(new QualityTierChanged((QualityTier)previousTier, (QualityTier)m_Tier));
        }

        UserGraphicsOptions ReadOptions()
        {
            var o = UserGraphicsOptions.Defaults;
            o.autoQuality = m_Settings.GetBool(SettingKeys.AutoQuality, Definition(SettingKeys.AutoQuality).DefaultBool);
            o.hasManualRenderScale = m_Settings.HasValue(SettingKeys.RenderScale);
            o.manualRenderScale = m_Settings.GetFloat(SettingKeys.RenderScale, Definition(SettingKeys.RenderScale).DefaultNumber);
            o.hasUpscaler = m_Settings.HasValue(SettingKeys.Upscaler);
            o.upscaler = m_Settings.GetInt(SettingKeys.Upscaler, Definition(SettingKeys.Upscaler).DefaultInt);
            o.hasFrameRateCap = m_Settings.HasValue(SettingKeys.FrameRateCap);
            o.frameRateCap = m_Settings.GetInt(SettingKeys.FrameRateCap, Definition(SettingKeys.FrameRateCap).DefaultInt);
            o.hasVSync = m_Settings.HasValue(SettingKeys.VSync);
            o.vSync = m_Settings.GetBool(SettingKeys.VSync, Definition(SettingKeys.VSync).DefaultBool);
            o.filmGrain = m_Settings.GetBool(SettingKeys.FilmGrain, Definition(SettingKeys.FilmGrain).DefaultBool);
            o.brightness = Definition(SettingKeys.Brightness).Clamp(m_Settings.GetFloat(SettingKeys.Brightness, Definition(SettingKeys.Brightness).DefaultNumber));
            o.reduceMotion = m_Settings.GetBool(SettingKeys.ReduceMotion, Definition(SettingKeys.ReduceMotion).DefaultBool);
            o.refreshRateHz = m_Hardware.refreshRateHz;
            o.motionBlur = m_Settings.GetBool(SettingKeys.MotionBlur, Definition(SettingKeys.MotionBlur).DefaultBool);
            o.customEnabled = m_Settings.GetBool(SettingKeys.CustomEnabled, Definition(SettingKeys.CustomEnabled).DefaultBool);
            o.shadowQuality = ReadInt(SettingKeys.ShadowQuality);
            o.ssao = ReadInt(SettingKeys.Ssao);
            o.volumetrics = ReadInt(SettingKeys.Volumetrics);
            o.contactShadows = m_Settings.GetBool(SettingKeys.ContactShadows, Definition(SettingKeys.ContactShadows).DefaultBool);
            o.textureQuality = ReadInt(SettingKeys.TextureQuality);
            o.particles = ReadInt(SettingKeys.Particles);
            return o;
        }

        int ReadInt(string key)
        {
            var d = Definition(key);
            return d.Clamp(m_Settings.GetInt(key, d.DefaultInt));
        }

        static SettingDefinition Definition(string key)
        {
            SettingKeys.TryGet(key, out var d);
            return d;
        }

        void ApplyEffective(GraphicsSettingsData settings)
        {
            m_Effective = settings.Clone();
            m_Applier?.Apply(m_Effective);
            m_Volume?.Apply(m_Effective);
            RenderingQualityState.Set(m_Effective);
            ParticleQualityScaler.ApplyAll(m_Effective.particles);
            DecalQualityScaler.ApplyAll(m_Effective.decalDistanceScale);
            m_Cameras?.Invalidate();
            SettingsApplied?.Invoke(m_Effective);
        }

        void OnTargetUnreachableChanged(bool unreachable, string reason)
        {
            if (unreachable) Log.Warning(Channel, "Frame budget unreachable: " + reason);
            else Log.Info(Channel, "Frame budget reachable again");
            TargetUnreachableChanged?.Invoke(unreachable, reason);
        }
    }
}
