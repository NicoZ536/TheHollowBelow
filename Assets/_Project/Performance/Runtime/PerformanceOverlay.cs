#if DEVELOPMENT_BUILD || UNITY_EDITOR
using System.Globalization;
using HollowBelow.Contracts.Performance;
using HollowBelow.Core.Services;
using HollowBelow.Rendering;
using HollowBelow.Rendering.Domain;
using UnityEngine;

namespace HollowBelow.Performance
{
    /// <summary>
    /// Debug overlay (F3), development builds and editor only – compiled out of release builds (ARCHITECTURE §10.15).
    /// IMGUI on purpose: no dependency on the game's UI Toolkit screens. Shows the <see cref="IPerformanceMonitor"/>
    /// snapshot against the budget plus the adaptive-quality state of <see cref="QualityService"/>.
    /// The text is rebuilt 4× per second (allocates – acceptable for a development-only tool).
    /// </summary>
    public sealed class PerformanceOverlay : MonoBehaviour
    {
        static PerformanceOverlay s_Instance;

        PerformanceMonitor m_Monitor;
        QualityService m_Quality;
        GUIStyle m_Style;
        string m_Text = string.Empty;
        float m_NextRefresh;
        bool m_Visible;

        public static bool Visible
        {
            get => s_Instance != null && s_Instance.m_Visible;
            set { if (s_Instance != null) s_Instance.m_Visible = value; }
        }

        internal static void Install(PerformanceMonitor monitor, IServiceRegistry registry)
        {
            if (s_Instance != null) return;
            var go = new GameObject("[HollowBelow] Performance Overlay") { hideFlags = HideFlags.DontSave };
            DontDestroyOnLoad(go);
            s_Instance = go.AddComponent<PerformanceOverlay>();
            s_Instance.m_Monitor = monitor;
            registry.TryResolve(out s_Instance.m_Quality);
        }

        void Update()
        {
            if (TogglePressed()) m_Visible = !m_Visible;
            if (!m_Visible || Time.unscaledTime < m_NextRefresh) return;
            m_NextRefresh = Time.unscaledTime + 0.25f;
            m_Text = BuildText();
        }

        static bool TogglePressed()
        {
#if ENABLE_INPUT_SYSTEM
            var keyboard = UnityEngine.InputSystem.Keyboard.current;
            return keyboard != null && keyboard.f3Key.wasPressedThisFrame;
#elif ENABLE_LEGACY_INPUT_MANAGER
            return Input.GetKeyDown(KeyCode.F3);
#else
            return false;
#endif
        }

        string BuildText()
        {
            var ci = CultureInfo.InvariantCulture;
            var p = m_Monitor.GetSnapshot();
            string text = string.Format(ci,
                "{0:F1} FPS  avg {1:F2} ms  p95 {2:F2} ms\nCPU main {3} ms  render {4} ms  GPU {5} ms\nGC {6} B/frame  draws {7}  setpass {8}  mem {9} MB",
                p.AverageFrameTimeMs > 0 ? 1000f / p.AverageFrameTimeMs : 0f, p.AverageFrameTimeMs, p.P95FrameTimeMs,
                Ms(p.CpuMainThreadMs), Ms(m_Monitor.CpuRenderThreadMs), Ms(p.GpuFrameMs),
                p.GcAllocatedInFrameBytes, p.DrawCalls, p.SetPassCalls, p.TotalUsedMemoryBytes > 0 ? p.TotalUsedMemoryBytes / (1024 * 1024) : -1);

            if (m_Quality == null) return text;
            var s = m_Quality.EffectiveSettings;
            var c = m_Quality.Adaptive;
            if (s == null || c == null) return text;
            text += string.Format(ci,
                "\n{0} (tier {1})  budget {2:F1} ms  scale {3:F2} {4}  AO {5}  Vol {6}\nAdaptive {7}: level {8}/{9} (base {10}) {11}  {12}",
                BuiltInProfiles.DisplayName(m_Quality.ActiveProfile), m_Quality.CurrentTier, s.FrameBudgetMs, s.renderScale, s.upscaler,
                s.ambientOcclusion, s.volumetrics, m_Quality.AutoQualityEnabled ? "on" : "off", c.Level, c.Ladder.MaxLevel, c.Ladder.BaselineLevel,
                c.Bound, c.LastDecision);
            if (m_Quality.TargetUnreachable) text += "\nTARGET UNREACHABLE: " + m_Quality.TargetUnreachableReason;
            return text;
        }

        static string Ms(float v) => v < 0f ? "n/a" : v.ToString("F1", CultureInfo.InvariantCulture);

        void OnGUI()
        {
            if (!m_Visible) return;
            if (m_Style == null)
            {
                m_Style = new GUIStyle(GUI.skin.box) { alignment = TextAnchor.UpperLeft, fontSize = 13 };
                m_Style.normal.textColor = Color.white;
            }
            GUI.Box(new Rect(10, 10, 640, m_Quality != null && m_Quality.TargetUnreachable ? 132 : 112), m_Text, m_Style);
        }
    }
}
#endif
