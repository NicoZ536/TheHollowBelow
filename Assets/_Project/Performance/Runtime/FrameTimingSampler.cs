using UnityEngine;

namespace HollowBelow.Performance
{
    /// <summary>
    /// Reads per-frame CPU/GPU timings from <see cref="FrameTimingManager"/> (allocation-free).
    /// Requires Player Settings ▸ "Frame Timing Stats" (lead-owned PlayerSettings; requested via issue).
    /// GPU timings exist on Metal players; when unavailable the values are -1 and consumers fall back to frame time.
    /// Timings arrive with a latency of a few frames – irrelevant for windowed statistics.
    /// </summary>
    public sealed class FrameTimingSampler
    {
        readonly FrameTiming[] m_Timings = new FrameTiming[1];

        /// <summary>Wall-clock time of the last frame (ms).</summary>
        public float FrameMs { get; private set; }
        /// <summary>Main-thread work without the time blocked in Present (ms), -1 if unavailable.</summary>
        public float CpuMainThreadMs { get; private set; } = -1f;
        /// <summary>Render-thread work (ms), -1 if unavailable.</summary>
        public float CpuRenderThreadMs { get; private set; } = -1f;
        /// <summary>GPU work (ms), -1 if unavailable.</summary>
        public float GpuMs { get; private set; } = -1f;

        /// <summary>Call exactly once per frame.</summary>
        public void Sample()
        {
            FrameMs = Time.unscaledDeltaTime * 1000f;
            CpuMainThreadMs = CpuRenderThreadMs = GpuMs = -1f;
            FrameTimingManager.CaptureFrameTimings();
            if (FrameTimingManager.GetLatestTimings(1, m_Timings) == 0) return;
            var t = m_Timings[0];
            double main = t.cpuMainThreadFrameTime - t.cpuMainThreadPresentWaitTime;
            if (main > 0.01) CpuMainThreadMs = (float)main;
            if (t.cpuRenderThreadFrameTime > 0.01) CpuRenderThreadMs = (float)t.cpuRenderThreadFrameTime;
            if (t.gpuFrameTime > 0.01) GpuMs = (float)t.gpuFrameTime;
        }
    }
}
