using System;
using HollowBelow.Contracts.Coupling;
using HollowBelow.Contracts.Health;
using HollowBelow.Contracts.Rendering;
using HollowBelow.Contracts.Settings;
using HollowBelow.Core.Events;
using HollowBelow.Core.Flow;
using HollowBelow.Core.Services;
using HollowBelow.Core.Settings;
using HollowBelow.Core.Ticking;
using HollowBelow.Rendering.Domain;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace HollowBelow.Rendering
{
    /// <summary>
    /// Receiver of <see cref="PerceptionDistortionRequested"/>, <see cref="CouplingChanged"/> and <see cref="PlayerVitalsChanged"/> (docs/systems/rendering.md
    /// §Perception). The engine-free <see cref="PerceptionEffectMixer"/> decides strengths and applies the accessibility
    /// rules; this class only maps its output to three global URP volumes (weights) and the full-screen
    /// <see cref="PerceptionFeature"/>. Effects show in Playing/Cutscene only; Paused hides them and freezes their timers,
    /// MainMenu/Loading/GameOver clear all requests.
    /// </summary>
    public sealed class PerceptionEffectsService : IInitializable, ITickable, IDisposable
    {
        /// <summary>Above <see cref="QualityVolumeController.Priority"/>, so quality switches never hide story effects.</summary>
        public const float Priority = 1100f;

        readonly IServiceRegistry m_Registry;
        readonly bool m_Headless;
        readonly PerceptionEffectMixer m_Mixer = new PerceptionEffectMixer();
        ISettingsService m_Settings;
        IDisposable m_RequestSub, m_CouplingSub, m_VitalsSub, m_SettingSub, m_StateSub, m_TickReg;
        bool m_Visible = true;

        GameObject m_Root;
        VolumeProfile m_TunnelProfile, m_ResonanceProfile, m_FlashbackProfile;
        Volume m_Tunnel, m_Resonance, m_Flashback;
        LensDistortion m_Lens;

        public PerceptionEffectsService(IServiceRegistry registry, bool headless)
        {
            m_Registry = registry;
            m_Headless = headless;
        }

        /// <summary>Last mixed output (debug overlay, tests in PlayMode).</summary>
        public PerceptionOutput Output => m_Mixer.Output;

        public PerceptionEffectMixer Mixer => m_Mixer;

        public void Initialize()
        {
            m_Settings = m_Registry.Resolve<ISettingsService>();
            var events = m_Registry.Resolve<IEventBus>();
            ReadAccessibility();
            if (m_Registry.TryResolve(out ICouplingState coupling)) m_Mixer.SetCoupling(coupling.Coupling01);
            if (m_Registry.TryResolve(out IGameStateService state)) m_Visible = IsVisibleState(state.Current);

            m_RequestSub = events.Subscribe<PerceptionDistortionRequested>(OnRequest);
            m_CouplingSub = events.Subscribe<CouplingChanged>(OnCoupling);
            m_VitalsSub = events.Subscribe<PlayerVitalsChanged>(OnVitals);
            m_SettingSub = events.Subscribe<SettingChanged>(OnSetting);
            m_StateSub = events.Subscribe<GameStateChanged>(OnState);

            if (!m_Headless) CreateVolumes();
            m_TickReg = m_Registry.Resolve<ITickScheduler>().Register(this, TickPhase.LateUpdate, 110);
        }

        public void Dispose()
        {
            m_RequestSub?.Dispose();
            m_CouplingSub?.Dispose();
            m_VitalsSub?.Dispose();
            m_SettingSub?.Dispose();
            m_StateSub?.Dispose();
            m_TickReg?.Dispose();
            PerceptionFeature.s_Output = default;
            if (m_Root != null) UnityEngine.Object.Destroy(m_Root);
            DestroyProfile(m_TunnelProfile);
            DestroyProfile(m_ResonanceProfile);
            DestroyProfile(m_FlashbackProfile);
            m_Root = null;
        }

        public void Tick(float deltaTime)
        {
            var o = m_Mixer.Tick(m_Visible ? deltaTime : 0f);
            if (!m_Visible) o = default;
            PerceptionFeature.s_Output = o;
            if (m_Root == null) return;
            SetWeight(m_Tunnel, o.tunnelWeight);
            SetWeight(m_Resonance, o.resonanceWeight);
            SetWeight(m_Flashback, o.flashbackWeight);
            if (m_Lens != null) m_Lens.intensity.value = o.lensDistortion;
        }

        // ---------------------------------------------------------------- events

        void OnRequest(PerceptionDistortionRequested e) => m_Mixer.Request((PerceptionChannel)(int)e.Kind, e.Intensity01, e.DurationSeconds);

        void OnCoupling(CouplingChanged e) => m_Mixer.SetCoupling(e.Coupling01);

        void OnVitals(PlayerVitalsChanged e) => m_Mixer.SetVitals(e.Health01, e.Stress01);

        void OnSetting(SettingChanged e)
        {
            if (e.Key == SettingKeys.DistortionIntensity || e.Key == SettingKeys.ReduceFlashing || e.Key == SettingKeys.ReduceMotion)
                ReadAccessibility();
        }

        void OnState(GameStateChanged e)
        {
            m_Visible = IsVisibleState(e.Current);
            if (e.Current == GameState.MainMenu || e.Current == GameState.Loading || e.Current == GameState.GameOver)
                m_Mixer.Reset();
        }

        static bool IsVisibleState(GameState s) => s == GameState.Playing || s == GameState.Cutscene;

        void ReadAccessibility()
        {
            m_Mixer.SetAccessibility(new PerceptionAccessibility
            {
                intensity = m_Settings.GetFloat(SettingKeys.DistortionIntensity, DefaultNumber(SettingKeys.DistortionIntensity, 1f)),
                reduceFlashing = m_Settings.GetBool(SettingKeys.ReduceFlashing, DefaultNumber(SettingKeys.ReduceFlashing, 0f) > 0.5f),
                reduceMotion = m_Settings.GetBool(SettingKeys.ReduceMotion, DefaultNumber(SettingKeys.ReduceMotion, 0f) > 0.5f),
            });
        }

        static float DefaultNumber(string key, float fallback) => SettingKeys.TryGet(key, out var d) ? d.DefaultNumber : fallback;

        // ---------------------------------------------------------------- volumes

        void CreateVolumes()
        {
            m_Root = new GameObject("[HollowBelow] Perception Volumes");
            m_Root.hideFlags = HideFlags.DontSave | HideFlags.NotEditable;
            UnityEngine.Object.DontDestroyOnLoad(m_Root);

            // Tunnel vision: strong, soft, nearly black vignette (no colour: darkness reads as stress, not damage UI).
            m_TunnelProfile = NewProfile("HB Perception TunnelVision");
            var vignette = m_TunnelProfile.Add<Vignette>();
            vignette.intensity.Override(0.55f);
            vignette.smoothness.Override(0.5f);
            vignette.color.Override(new Color(0.02f, 0.005f, 0.005f));
            m_Tunnel = NewVolume(m_TunnelProfile, Priority);

            // Resonance shift (Choir): chromatic split + lens breathing; lens intensity set per frame (0 with reduce motion).
            m_ResonanceProfile = NewProfile("HB Perception ResonanceShift");
            var ca = m_ResonanceProfile.Add<ChromaticAberration>();
            ca.intensity.Override(0.65f);
            m_Lens = m_ResonanceProfile.Add<LensDistortion>();
            m_Lens.intensity.Override(0f);
            m_Lens.scale.Override(1.03f); // hides the stretched border of the barrel distortion
            m_Resonance = NewVolume(m_ResonanceProfile, Priority + 1f);

            // Flashback: desaturated, warm, slightly lifted memory grade.
            m_FlashbackProfile = NewProfile("HB Perception Flashback");
            var color = m_FlashbackProfile.Add<ColorAdjustments>();
            color.saturation.Override(-65f);
            color.contrast.Override(-12f);
            color.colorFilter.Override(new Color(1f, 0.93f, 0.82f));
            var flashVignette = m_FlashbackProfile.Add<Vignette>();
            flashVignette.intensity.Override(0.35f);
            flashVignette.smoothness.Override(0.8f);
            m_Flashback = NewVolume(m_FlashbackProfile, Priority + 2f);
        }

        static VolumeProfile NewProfile(string name)
        {
            var p = ScriptableObject.CreateInstance<VolumeProfile>();
            p.name = name;
            p.hideFlags = HideFlags.DontSave;
            return p;
        }

        Volume NewVolume(VolumeProfile profile, float priority)
        {
            var v = m_Root.AddComponent<Volume>();
            v.isGlobal = true;
            v.priority = priority;
            v.weight = 0f;
            v.sharedProfile = profile;
            v.enabled = false;
            return v;
        }

        static void SetWeight(Volume v, float weight)
        {
            bool on = weight > 0.001f;
            if (v.enabled != on) v.enabled = on; // disabled volumes are skipped by the VolumeManager
            if (on) v.weight = weight;
        }

        static void DestroyProfile(VolumeProfile p)
        {
            if (p != null) UnityEngine.Object.Destroy(p);
        }
    }
}
