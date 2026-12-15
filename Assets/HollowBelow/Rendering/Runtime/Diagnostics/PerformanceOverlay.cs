using System.Globalization;
using HollowBelow.Rendering.Core;
using UnityEngine;

namespace HollowBelow.Rendering
{
    /// <summary>
    /// Minimal on-screen performance HUD (IMGUI, no dependencies on the project's UI stack).
    /// Shows FPS, CPU/GPU work time against the budget, the adaptive level and its last decision.
    /// Toggle with <see cref="Visible"/> (e.g. from a debug menu) or F3 in development builds
    /// when the legacy input manager is active.
    /// </summary>
    public sealed class PerformanceOverlay : MonoBehaviour
    {
        static PerformanceOverlay s_Instance;

        public static bool Visible
        {
            get => s_Instance != null && s_Instance.enabled;
            set
            {
                if (value && s_Instance == null)
                {
                    var go = new GameObject("[HollowBelow] Performance Overlay");
                    DontDestroyOnLoad(go);
                    s_Instance = go.AddComponent<PerformanceOverlay>();
                }
                if (s_Instance != null) s_Instance.enabled = value;
            }
        }

        readonly RollingWindow m_Frame = new RollingWindow(240);
        GUIStyle m_Style;
        string m_Text = "";
        float m_NextRefresh;

#if (DEVELOPMENT_BUILD || UNITY_EDITOR) && ENABLE_LEGACY_INPUT_MANAGER
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void InstallHotkey()
        {
            var go = new GameObject("[HollowBelow] Overlay Hotkey");
            go.hideFlags = HideFlags.HideAndDontSave;
            DontDestroyOnLoad(go);
            go.AddComponent<Hotkey>();
        }

        sealed class Hotkey : MonoBehaviour
        {
            void Update()
            {
                if (Input.GetKeyDown(KeyCode.F3)) Visible = !Visible;
            }
        }
#endif

        void Update()
        {
            m_Frame.Add(Time.realtimeSinceStartupAsDouble, Time.unscaledDeltaTime * 1000.0);
            m_Frame.Trim(Time.realtimeSinceStartupAsDouble, 2.0);
            if (Time.unscaledTime < m_NextRefresh) return;
            m_NextRefresh = Time.unscaledTime + 0.25f;
            m_Text = BuildText();
        }

        string BuildText()
        {
            if (!GraphicsSettingsService.Exists) return "Graphics service not running";
            var svc = GraphicsSettingsService.Instance;
            var s = svc.EffectiveSettings;
            var c = svc.Adaptive;
            var ci = CultureInfo.InvariantCulture;
            double mean = m_Frame.Mean();
            string gpu = double.IsNaN(svc.LastSample.GpuMs) ? "n/a" : svc.LastSample.GpuMs.ToString("F1", ci);
            string cpu = double.IsNaN(svc.LastSample.CpuMs) ? "n/a" : svc.LastSample.CpuMs.ToString("F1", ci);
            return string.Format(ci,
                "{0}  |  {1:F1} FPS (p95 {2:F1} ms)\nCPU {3} ms  GPU {4} ms  budget {5:F1} ms\nscale {6:F2} ({7})  AO {8}  Vol {9}  Shadows {10}/{11}\nAdaptive {12}: level {13}/{14} (base {15}) {16}\n{17}",
                BuiltInProfiles.DisplayName(svc.ActiveProfile), mean > 0 ? 1000.0 / mean : 0, m_Frame.Percentile(0.95),
                cpu, gpu, s.FrameBudgetMs,
                s.renderScale, s.upscaler, s.ambientOcclusion, s.volumetrics, s.mainLightShadowResolution, s.additionalShadowAtlasResolution,
                svc.AdaptiveEnabled ? "on" : "off", c != null ? c.Level : 0, c != null ? c.Ladder.MaxLevel : 0, c != null ? c.Ladder.BaselineLevel : 0,
                c != null ? c.Bound.ToString() : "", c != null ? c.LastDecision : "");
        }

        void OnGUI()
        {
            if (m_Style == null)
            {
                m_Style = new GUIStyle(GUI.skin.box) { alignment = TextAnchor.UpperLeft, fontSize = 13, richText = false };
                m_Style.normal.textColor = Color.white;
            }
            GUI.Box(new Rect(10, 10, 560, 96), m_Text, m_Style);
        }
    }
}
