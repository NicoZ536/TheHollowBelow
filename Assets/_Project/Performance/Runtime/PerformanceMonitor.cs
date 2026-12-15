using System;
using HollowBelow.Contracts.Performance;
using HollowBelow.Core.Services;
using HollowBelow.Core.Ticking;
using HollowBelow.Rendering.Domain;
using Unity.Profiling;
using UnityEngine;

namespace HollowBelow.Performance
{
    /// <summary>
    /// Implements <see cref="IPerformanceMonitor"/> (ARCHITECTURE §10.15): FrameTimingManager (CPU/GPU) and
    /// ProfilerRecorders (GC alloc, draw/SetPass calls, memory), 120-frame window with average and P95.
    /// Allocation-free per frame: fixed ring buffer, preallocated sort scratch, cached snapshot struct.
    /// Values the platform/build cannot provide are -1 (contract).
    /// </summary>
    public sealed class PerformanceMonitor : IPerformanceMonitor, IInitializable, ITickable, IDisposable
    {
        public const int WindowFrames = 120;

        readonly IServiceRegistry m_Registry;
        readonly FrameTimingSampler m_Sampler = new FrameTimingSampler();
        // TODO(ADR-028): switch the window statistics to HollowBelow.Core.Diagnostics.FrameTimeStatistics once it is on main.
        readonly RollingWindow m_Window = new RollingWindow(WindowFrames);
        ProfilerRecorder m_GcAlloc, m_DrawCalls, m_SetPass, m_TotalUsed, m_GfxUsed;
        PerformanceSnapshot m_Snapshot = new PerformanceSnapshot(-1f, -1f, -1f, -1f, -1f, -1, -1, -1, -1, -1);
        IDisposable m_Tick;
        double m_Clock;

        public PerformanceMonitor(IServiceRegistry registry)
        {
            m_Registry = registry ?? throw new ArgumentNullException(nameof(registry));
        }

        /// <summary>Render-thread time of the last frame (ms, -1 if unknown) – not part of the contract snapshot.</summary>
        public float CpuRenderThreadMs => m_Sampler.CpuRenderThreadMs;

        public PerformanceSnapshot GetSnapshot() => m_Snapshot;

        public void ResetWindow() => m_Window.Clear();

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
            m_Clock += frameMs / 1000.0;
            m_Window.Add(m_Clock, frameMs);

            m_Snapshot = new PerformanceSnapshot(
                frameMs,
                (float)m_Window.Mean(),
                (float)m_Window.Percentile(0.95),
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
