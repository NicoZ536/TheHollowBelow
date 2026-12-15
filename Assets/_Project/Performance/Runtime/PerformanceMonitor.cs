using System;
using HollowBelow.Contracts.Performance;
using HollowBelow.Core.Diagnostics;
using HollowBelow.Core.Services;
using HollowBelow.Core.Ticking;
using Unity.Profiling;
using UnityEngine;

namespace HollowBelow.Performance
{
    /// <summary>
    /// Implements <see cref="IPerformanceMonitor"/> (ARCHITECTURE §10.15): FrameTimingManager (CPU/GPU) and
    /// ProfilerRecorders (GC alloc, draw/SetPass calls, memory), 120-frame window with average and P95 computed by the
    /// shared <see cref="FrameTimeStatistics"/> (ADR-028). Allocation-free per frame: fixed ring buffer, preallocated
    /// sort scratch, cached snapshot struct; the window summary is refreshed every <see cref="SummaryIntervalFrames"/> frames.
    /// Values the platform/build cannot provide are -1 (contract).
    /// </summary>
    public sealed class PerformanceMonitor : IPerformanceMonitor, IInitializable, ITickable, IDisposable
    {
        public const int WindowFrames = 120;
        public const int SummaryIntervalFrames = 10;

        readonly IServiceRegistry m_Registry;
        readonly FrameTimingSampler m_Sampler = new FrameTimingSampler();
        readonly FrameTimeStatistics m_Window = new FrameTimeStatistics(WindowFrames);
        float m_AverageMs = -1f, m_P95Ms = -1f;
        int m_FramesSinceSummary;
        ProfilerRecorder m_GcAlloc, m_DrawCalls, m_SetPass, m_TotalUsed, m_GfxUsed;
        PerformanceSnapshot m_Snapshot = new PerformanceSnapshot(-1f, -1f, -1f, -1f, -1f, -1, -1, -1, -1, -1);
        IDisposable m_Tick;

        public PerformanceMonitor(IServiceRegistry registry)
        {
            m_Registry = registry ?? throw new ArgumentNullException(nameof(registry));
        }

        /// <summary>Render-thread time of the last frame (ms, -1 if unknown) – not part of the contract snapshot.</summary>
        public float CpuRenderThreadMs => m_Sampler.CpuRenderThreadMs;

        public PerformanceSnapshot GetSnapshot() => m_Snapshot;

        public void ResetWindow()
        {
            m_Window.Clear();
            m_AverageMs = m_P95Ms = -1f;
            m_FramesSinceSummary = 0;
        }

        public void Initialize()
        {
            // First in LateUpdate so every consumer (adaptive quality, overlay, QA benchmark) sees this frame's sample.
            m_Tick = m_Registry.Resolve<ITickScheduler>().Register(this, TickPhase.LateUpdate, -1000);
            m_GcAlloc = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocated In Frame");
            m_DrawCalls = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Draw Calls Count");
            m_SetPass = ProfilerRecorder.StartNew(ProfilerCategory.Render, "SetPass Calls Count");
            m_TotalUsed = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "Total Used Memory");
            m_GfxUsed = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "Gfx Used Memory");
#if DEVELOPMENT_BUILD || UNITY_EDITOR
            PerformanceOverlay.Install(this, m_Registry);
#endif
        }

        public void Dispose()
        {
            m_Tick?.Dispose();
            Stop(ref m_GcAlloc);
            Stop(ref m_DrawCalls);
            Stop(ref m_SetPass);
            Stop(ref m_TotalUsed);
            Stop(ref m_GfxUsed);
        }

        public void Tick(float deltaTime)
        {
            m_Sampler.Sample();
            float frameMs = m_Sampler.FrameMs;
            m_Window.Add(frameMs);
            if (++m_FramesSinceSummary >= SummaryIntervalFrames || m_AverageMs < 0f)
            {
                m_FramesSinceSummary = 0;
                var summary = m_Window.Summarize();
                if (!summary.IsEmpty)
                {
                    m_AverageMs = (float)summary.AverageMs;
                    m_P95Ms = (float)summary.P95Ms;
                }
            }

            m_Snapshot = new PerformanceSnapshot(
                frameMs,
                m_AverageMs,
                m_P95Ms,
                m_Sampler.CpuMainThreadMs,
                m_Sampler.GpuMs,
                Last(m_GcAlloc),
                Last(m_TotalUsed),
                Last(m_GfxUsed),
                (int)Last(m_DrawCalls),
                (int)Last(m_SetPass));
        }

        static long Last(ProfilerRecorder r) => r.Valid ? r.LastValue : -1;

        static void Stop(ref ProfilerRecorder r)
        {
            if (r.Valid) r.Dispose();
        }
    }
}
