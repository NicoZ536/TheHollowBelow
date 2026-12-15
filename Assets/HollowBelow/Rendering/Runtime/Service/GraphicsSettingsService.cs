using System;
using System.Collections.Generic;
using HollowBelow.Rendering.Core;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace HollowBelow.Rendering
{
    /// <summary>
    /// Public entry point of the rendering system (see Docs/Rendering/RENDERING_API.md).
    ///
    /// Created automatically before the first scene loads and kept alive across scenes.
    /// Responsibilities:
    /// <list type="bullet">
    /// <item>select and persist the graphics profile (MacBook Neo Optimized, Low … Ultra, Custom),</item>
    /// <item>apply settings to URP / QualitySettings / volumes at runtime without restart,</item>
    /// <item>run the adaptive performance controller every frame,</item>
    /// <item>expose state for UI, benchmark and other systems.</item>
    /// </list>
    /// </summary>
    [DefaultExecutionOrder(-900)]
    [DisallowMultipleComponent]
    public sealed class GraphicsSettingsService : MonoBehaviour
    {
        static GraphicsSettingsService s_Instance;
        static bool s_Quitting;

        RenderingConfig m_Config;
        UrpSettingsApplier m_Applier;
        QualityVolumeController m_Volume;
        AdaptiveQualityController m_Controller;
        readonly FrameTimingSampler m_Sampler = new FrameTimingSampler();

        HardwareInfo m_Hardware;
        HardwareClass m_HardwareClass;
        GraphicsProfileId m_Profile;
        GraphicsSettingsData m_ProfileSettings;   // profile (or custom) clamped to hardware, incl. player prefs
        GraphicsSettingsData m_Effective;         // what is currently applied
        GraphicsSettingsData m_Override;          // benchmark override (adaptive suspended)
        bool m_AdaptiveEnabled;
        bool m_MotionBlur;
        int m_LoadingDepth;
        Camera m_LastMainCamera;
        readonly List<Camera> m_Cameras = new List<Camera>();
        readonly List<string> m_LastWarnings = new List<string>();

        // ================================================================== lifetime

        /// <summary>The service instance; created on first access if it does not exist yet.</summary>
        public static GraphicsSettingsService Instance
        {
            get
            {
                if (s_Instance == null && !s_Quitting) Create();
                return s_Instance;
            }
        }

        public static bool Exists => s_Instance != null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            // Supports "Enter Play Mode Options" with domain reload disabled.
            s_Instance = null;
            s_Quitting = false;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Bootstrap()
        {
            if (s_Instance == null) Create();
        }

        static void Create()
        {
            var go = new GameObject("[HollowBelow] Graphics Settings Service");
            DontDestroyOnLoad(go);
            go.AddComponent<GraphicsSettingsService>(); // Awake assigns s_Instance
            go.AddComponent<LightBudgetManager>();
        }

        void Awake()
        {
            if (s_Instance != null && s_Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            s_Instance = this;

            m_Config = RenderingConfig.Load();
            m_Hardware = HardwareProbe.Capture();
            m_HardwareClass = HardwareClassifier.Classify(m_Hardware);

            m_Applier = new UrpSettingsApplier(m_Config);
            m_Applier.Install();
            m_Volume = new QualityVolumeController();
            m_Volume.Create();

            m_AdaptiveEnabled = SettingsPersistence.LoadAdaptive(m_Config.adaptiveEnabledByDefault);
            m_MotionBlur = SettingsPersistence.LoadMotionBlur();
            m_Profile = SettingsPersistence.HasProfile
                ? SettingsPersistence.LoadProfile(HardwareClassifier.DefaultProfile(m_HardwareClass))
                : HardwareClassifier.DefaultProfile(m_HardwareClass);

            RebuildProfileSettings();
            EnsureWeatheringGlobals();
            SceneManager.sceneLoaded += OnSceneLoaded;

            Debug.Log("[HollowBelow.Rendering] Hardware: " + m_Hardware.graphicsDeviceName + " (" + m_Hardware.graphicsDeviceType +
                      "), class " + m_HardwareClass + ", profile " + BuiltInProfiles.DisplayName(m_Profile));
        }

        void OnDestroy()
        {
            if (s_Instance != this) return;
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SettingsPersistence.Save();
            m_Applier?.Uninstall();
            m_Volume?.Destroy();
            s_Instance = null;
        }

        void OnApplicationQuit() => s_Quitting = true;

        void OnApplicationFocus(bool focus)
        {
            // Background throttling and window switches produce unrepresentative frames.
            if (m_Controller != null) m_Controller.ClearWindows();
        }

        static void EnsureWeatheringGlobals()
        {
            // WeatheredLit materials need valid globals even in levels without a WeatheringController.
            if (FindAnyObjectByType<WeatheringController>() == null)
                WeatheringController.PublishDefaults();
        }

        void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            EnsureWeatheringGlobals();
            DecalDistanceScaler.Reapply();
            m_Controller?.ClearWindows();
            m_LastMainCamera = null; // force camera re-apply
        }

        // ================================================================== public API

        public RenderingConfig Config => m_Config;
        public HardwareInfo Hardware => m_Hardware;
        public HardwareClass HardwareClass => m_HardwareClass;
        public GraphicsProfileId ActiveProfile => m_Profile;

        /// <summary>The selected profile's settings (before adaptive changes). Returns a copy.</summary>
        public GraphicsSettingsData ProfileSettings => m_ProfileSettings.Clone();

        /// <summary>The settings currently applied (profile + adaptive adjustments). Returns a copy.</summary>
        public GraphicsSettingsData EffectiveSettings => m_Effective.Clone();

        /// <summary>Corrections made by the validator when the last Custom settings were applied.</summary>
        public IReadOnlyList<string> LastValidationWarnings => m_LastWarnings;

        /// <summary>Adaptive controller (read-only use: level, decisions, timings).</summary>
        public AdaptiveQualityController Adaptive => m_Controller;

        public FrameSample LastSample { get; private set; }
        public bool GpuTimingAvailable => m_Sampler.GpuTimingAvailable;

        /// <summary>True on first launch on this hardware when the config asks for an automatic benchmark.</summary>
        public bool NeedsFirstLaunchBenchmark => m_Config.benchmarkOnFirstLaunch && !SettingsPersistence.BenchmarkDoneFor(m_Hardware);

        /// <summary>Raised after any settings application (profile change, adaptive step, option change).</summary>
        public event Action<GraphicsSettingsData> SettingsApplied;

        /// <summary>Raised when the player-selected profile changes.</summary>
        public event Action<GraphicsProfileId> ProfileChanged;

        /// <summary>Selects a built-in profile (or Custom, using the stored custom settings). Takes effect immediately.</summary>
        public void SetProfile(GraphicsProfileId id)
        {
            m_Profile = id;
            SettingsPersistence.SaveProfile(id);
            RebuildProfileSettings();
            ProfileChanged?.Invoke(id);
        }

        /// <summary>
        /// Stores and activates Custom settings. Invalid combinations are corrected; the returned
        /// list (also <see cref="LastValidationWarnings"/>) explains every correction.
        /// </summary>
        public IReadOnlyList<string> SetCustomSettings(GraphicsSettingsData settings)
        {
            if (settings == null) throw new ArgumentNullException(nameof(settings));
            m_LastWarnings.Clear();
            var sanitized = SettingsValidator.Sanitize(settings, m_LastWarnings);
            SettingsPersistence.SaveCustom(sanitized);
            SetProfile(GraphicsProfileId.Custom);
            return m_LastWarnings;
        }

        /// <summary>Returns the stored Custom settings, or a copy of the active profile if none exist yet.</summary>
        public GraphicsSettingsData GetCustomSettingsOrSeed()
        {
            return SettingsPersistence.LoadCustom() ?? m_ProfileSettings.Clone();
        }

        /// <summary>Player option: automatic quality adjustment. When off, the profile is applied exactly.</summary>
        public bool AdaptiveEnabled
        {
            get => m_AdaptiveEnabled;
            set
            {
                if (m_AdaptiveEnabled == value) return;
                m_AdaptiveEnabled = value;
                SettingsPersistence.SaveAdaptive(value);
                if (m_Controller != null)
                {
                    m_Controller.Enabled = value && m_Override == null;
                    // While the benchmark owns the settings, only remember the choice.
                    if (m_Override == null) ApplyEffective(m_Controller.CurrentSettings);
                }
            }
        }

        /// <summary>Player option (accessibility): camera/object motion blur.</summary>
        public bool MotionBlurEnabled
        {
            get => m_MotionBlur;
            set
            {
                if (m_MotionBlur == value) return;
                m_MotionBlur = value;
                SettingsPersistence.SaveMotionBlur(value);
                RebuildProfileSettings();
            }
        }

        /// <summary>
        /// Call around loading screens, streaming bursts and cutscene cuts. The adaptive controller
        /// ignores frames while loading, so load hitches never lower the quality. Calls nest.
        /// </summary>
        public void BeginLoading()
        {
            m_LoadingDepth++;
            m_Controller?.ClearWindows();
        }

        public void EndLoading()
        {
            m_LoadingDepth = Mathf.Max(0, m_LoadingDepth - 1);
            m_Controller?.ClearWindows();
        }

        /// <summary>Registers an additional base camera (e.g. a cutscene camera that is not tagged MainCamera).</summary>
        public void RegisterCamera(Camera camera)
        {
            if (camera == null || m_Cameras.Contains(camera)) return;
            m_Cameras.Add(camera);
            m_Applier.ApplyCamera(camera, m_Effective);
        }

        public void UnregisterCamera(Camera camera) => m_Cameras.Remove(camera);

        // ------------------------------------------------------------------ benchmark support

        /// <summary>True while the benchmark controls the settings.</summary>
        public bool HasOverride => m_Override != null;

        /// <summary>
        /// Applies settings exactly as given (no adaptive changes) until <see cref="EndOverride"/>.
        /// Used by the benchmark; not intended for gameplay code.
        /// </summary>
        public void BeginOverride(GraphicsSettingsData settings)
        {
            if (settings == null) throw new ArgumentNullException(nameof(settings));
            m_Override = SettingsValidator.Sanitize(settings);
            if (m_Controller != null) m_Controller.Enabled = false;
            ApplyEffective(m_Override);
        }

        public void EndOverride()
        {
            m_Override = null;
            RebuildProfileSettings();
        }

        // ================================================================== internals

        void RebuildProfileSettings()
        {
            GraphicsSettingsData baseSettings;
            if (m_Profile == GraphicsProfileId.Custom)
                baseSettings = SettingsPersistence.LoadCustom() ?? BuiltInProfiles.Create(HardwareClassifier.DefaultProfile(m_HardwareClass));
            else
                baseSettings = BuiltInProfiles.Create(m_Profile);

            baseSettings.motionBlur = m_MotionBlur;
            baseSettings = MemoryBudgetPlanner.ClampToHardware(baseSettings, m_Hardware);
            if (!m_Hardware.supportsComputeShaders && baseSettings.upscaler == UpscalerMode.Stp)
            {
                // STP needs compute; URP would silently fall back – make it explicit.
                baseSettings.upscaler = UpscalerMode.Fsr1;
            }
            m_ProfileSettings = SettingsValidator.Sanitize(baseSettings);

            var ladder = new QualityLadder(m_ProfileSettings);
            if (m_Controller == null)
                m_Controller = new AdaptiveQualityController(ladder, m_ProfileSettings.FrameBudgetMs, m_Config.adaptive);
            else
                m_Controller.Reset(ladder, m_ProfileSettings.FrameBudgetMs);
            m_Controller.Enabled = m_AdaptiveEnabled && m_Override == null;

            ApplyEffective(m_Override ?? m_Controller.CurrentSettings);
        }

        void ApplyEffective(GraphicsSettingsData settings)
        {
            m_Effective = settings.Clone();
            m_Applier.Apply(m_Effective);
            m_Volume.Apply(m_Effective);
            RenderingQualityState.Set(m_Effective);
            ParticleQualityScaler.ApplyAll(m_Effective.particles);

            if (m_LastMainCamera != null) m_Applier.ApplyCamera(m_LastMainCamera, m_Effective);
            for (int i = m_Cameras.Count - 1; i >= 0; i--)
            {
                if (m_Cameras[i] == null) { m_Cameras.RemoveAt(i); continue; }
                m_Applier.ApplyCamera(m_Cameras[i], m_Effective);
            }
            SettingsApplied?.Invoke(m_Effective);
        }

        void LateUpdate()
        {
            var sample = m_Sampler.Sample();
            LastSample = sample;

            var main = Camera.main;
            if (main != m_LastMainCamera)
            {
                m_LastMainCamera = main;
                if (main != null) m_Applier.ApplyCamera(main, m_Effective);
            }

            if (m_Controller == null || !m_Controller.Enabled || m_Override != null) return;
            if (m_LoadingDepth > 0 || !Application.isFocused) return;

            if (m_Controller.AddSample(sample))
                ApplyEffective(m_Controller.CurrentSettings);
        }
    }
}
