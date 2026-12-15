namespace HollowBelow.Contracts.Performance
{
    /// <summary>
    /// Point-in-time performance metrics. Fields that the platform cannot provide are -1.
    /// Times in milliseconds, memory in bytes.
    /// </summary>
    public readonly struct PerformanceSnapshot
    {
        public PerformanceSnapshot(
            float frameTimeMs,
            float averageFrameTimeMs,
            float p95FrameTimeMs,
            float cpuMainThreadMs,
            float gpuFrameMs,
            long gcAllocatedInFrameBytes,
            long totalUsedMemoryBytes,
            long gpuMemoryBytes,
            int drawCalls,
            int setPassCalls)
        {
            FrameTimeMs = frameTimeMs;
            AverageFrameTimeMs = averageFrameTimeMs;
            P95FrameTimeMs = p95FrameTimeMs;
            CpuMainThreadMs = cpuMainThreadMs;
            GpuFrameMs = gpuFrameMs;
            GcAllocatedInFrameBytes = gcAllocatedInFrameBytes;
            TotalUsedMemoryBytes = totalUsedMemoryBytes;
            GpuMemoryBytes = gpuMemoryBytes;
            DrawCalls = drawCalls;
            SetPassCalls = setPassCalls;
        }

        public float FrameTimeMs { get; }

        /// <summary>Rolling average over the monitor window (default 120 frames).</summary>
        public float AverageFrameTimeMs { get; }

        public float P95FrameTimeMs { get; }

        public float CpuMainThreadMs { get; }

        public float GpuFrameMs { get; }

        public long GcAllocatedInFrameBytes { get; }

        public long TotalUsedMemoryBytes { get; }

        public long GpuMemoryBytes { get; }

        public int DrawCalls { get; }

        public int SetPassCalls { get; }
    }

    /// <summary>Implemented by rendering-performance. Consumed by the benchmark (qa-integration), auto-quality and debug overlay.</summary>
    public interface IPerformanceMonitor
    {
        PerformanceSnapshot GetSnapshot();

        /// <summary>Clears rolling windows (e.g. after a loading screen).</summary>
        void ResetWindow();
    }

    /// <summary>Frame budget constants shared by all systems (docs/PERFORMANCE_REQUIREMENTS.md).</summary>
    public static class FrameBudget
    {
        /// <summary>Hard target: 30 FPS on the MacBook Neo.</summary>
        public const float HardLimitMs = 33.3f;

        /// <summary>Internal planning target (≈40 FPS) to keep headroom.</summary>
        public const float PlanningTargetMs = 25.0f;

        public const float GameplayScriptsMs = 2.5f;
        public const float AiMs = 2.0f;
        public const float PhysicsMs = 1.5f;
        public const float AnimationMs = 1.5f;
        public const float AudioMainThreadMs = 0.5f;
        public const float UiMs = 0.7f;
        public const float StreamingMainThreadMs = 1.0f;
    }
}
