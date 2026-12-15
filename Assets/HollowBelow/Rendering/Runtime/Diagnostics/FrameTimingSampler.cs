using HollowBelow.Rendering.Core;
using UnityEngine;

namespace HollowBelow.Rendering
{
    /// <summary>
    /// Reads per-frame CPU/GPU timings from <see cref="FrameTimingManager"/>.
    ///
    /// Requirements: Player Settings ▸ "Frame Timing Stats" enabled (the setup wizard does
    /// this). GPU timings are supported on Metal, D3D12, D3D11 and Vulkan desktop players;
    /// when unavailable the GPU value is NaN and consumers fall back to wall-clock frame time.
    /// The timings arrive with a latency of a few frames – irrelevant for windowed statistics.
    /// </summary>
    public sealed class FrameTimingSampler
    {
        readonly FrameTiming[] m_Timings = new FrameTiming[1];

        public bool GpuTimingAvailable { get; private set; }
        public bool CpuTimingAvailable { get; private set; }

        /// <summary>Call once per frame (e.g. from LateUpdate). Returns the newest sample.</summary>
        public FrameSample Sample()
        {
            double frameMs = Time.unscaledDeltaTime * 1000.0;
            double cpuMs = double.NaN, gpuMs = double.NaN;

            FrameTimingManager.CaptureFrameTimings();
            if (FrameTimingManager.GetLatestTimings(1, m_Timings) > 0)
            {
                var t = m_Timings[0];
                // Main-thread work without the time spent blocked in Present (GPU back-pressure)
                // and render-thread work; whichever is longer limits the CPU side.
                double main = t.cpuMainThreadFrameTime - t.cpuMainThreadPresentWaitTime;
                double render = t.cpuRenderThreadFrameTime;
                double cpu = System.Math.Max(main, render);
                if (cpu > 0.01) cpuMs = cpu;
                if (t.gpuFrameTime > 0.01) gpuMs = t.gpuFrameTime;
            }

            CpuTimingAvailable = !double.IsNaN(cpuMs);
            GpuTimingAvailable = !double.IsNaN(gpuMs);
            return new FrameSample(Time.realtimeSinceStartupAsDouble, frameMs, cpuMs, gpuMs);
        }
    }
}
