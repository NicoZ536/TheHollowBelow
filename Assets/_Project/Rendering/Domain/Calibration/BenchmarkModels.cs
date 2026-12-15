using System;
using System.Collections.Generic;

namespace HollowBelow.Rendering.Domain
{
    /// <summary>Raw result of one benchmark pass of one profile.</summary>
    [Serializable]
    public sealed class BenchmarkRunResult
    {
        public GraphicsProfileId profile;
        public int runIndex;
        /// <summary>True for the first pass of a profile in this session (shader/PSO compilation not yet warmed).</summary>
        public bool coldRun;
        public double durationSeconds;
        public bool gpuTimingAvailable;
        public bool cpuTimingAvailable;
        /// <summary>Wall-clock frame times (uncapped run: vSync off, no frame cap).</summary>
        public FrameStatistics frame = FrameStatistics.Empty;
        public FrameStatistics gpu = FrameStatistics.Empty;
        public FrameStatistics cpu = FrameStatistics.Empty;
        /// <summary>Mean GPU time / mean frame time – an estimate of GPU busy share, not a hardware utilisation counter.</summary>
        public double estimatedGpuBusyRatio = double.NaN;
        public double peakAllocatedMemoryMB;
        public double peakGraphicsMemoryMB = double.NaN;
        public double peakSystemUsedMemoryMB = double.NaN;
        /// <summary>Spikes observed in a cold run that did not reappear in warm runs – likely shader/PSO compilation.</summary>
        public int suspectedShaderCompileHitches;
        /// <summary>Per-segment statistics (segment name → frame stats), e.g. "dark room / flashlight".</summary>
        public List<SegmentResult> segments = new List<SegmentResult>();
    }

    [Serializable]
    public sealed class SegmentResult
    {
        public string name;
        public FrameStatistics frame = FrameStatistics.Empty;
        public FrameStatistics gpu = FrameStatistics.Empty;
    }

    /// <summary>Pass/fail thresholds. All ratios are relative to the profile's frame budget.</summary>
    [Serializable]
    public sealed class RecommendationCriteria
    {
        /// <summary>p95 of the limiting work time must stay below budget × this (actively cooled).</summary>
        public double headroomActiveCooling = 0.85;
        /// <summary>
        /// Stricter limit for passively cooled devices – a short benchmark cannot see thermal throttling.
        /// 0.75 = 25 ms of a 33.3 ms frame (PERFORMANCE_REQUIREMENTS §9: GPU ≤ 25 ms at test start).
        /// </summary>
        public double headroomPassiveCooling = 0.75;
        /// <summary>1 % low FPS must reach target × this.</summary>
        public double minOnePercentLowRatio = 0.80;
        /// <summary>Warm-run spikes per minute tolerated.</summary>
        public double maxSpikesPerMinute = 6;
        /// <summary>Coefficient of variation of average FPS across runs above which extra headroom is required.</summary>
        public double maxRunVariation = 0.06;
        /// <summary>Extra headroom deducted when runs vary too much.</summary>
        public double unstablePenalty = 0.05;
        /// <summary>Memory budget (MB); 0 = not checked.</summary>
        public double memoryBudgetMB;
        /// <summary>Use the stricter passive-cooling headroom.</summary>
        public bool passivelyCooled;

        public double Headroom => passivelyCooled ? headroomPassiveCooling : headroomActiveCooling;
    }

    public enum RecommendationConfidence
    {
        Low = 0,
        Medium = 1,
        High = 2,
    }

    /// <summary>Aggregated result of all warm runs of one profile.</summary>
    [Serializable]
    public sealed class ProfileSummary
    {
        public GraphicsProfileId profile;
        public double targetFps;
        public double budgetMs;
        public int runCount;
        public double medianAverageFps;
        public double worstOnePercentLowFps;
        /// <summary>Median over runs of the p95 limiting work time (max of GPU/CPU p95 if available, else frame p95).</summary>
        public double workP95Ms;
        public double workP95Ratio;   // workP95Ms / budgetMs
        public double runVariation;   // coefficient of variation of average FPS
        public double maxSpikesPerMinute;
        public double peakMemoryMB;
        public int suspectedShaderCompileHitches;
        public bool passed;
        public List<string> reasons = new List<string>();
    }

    /// <summary>One configuration the validation phase tries: a profile, optionally pre-reduced along its quality ladder.</summary>
    [Serializable]
    public struct ValidationCandidate
    {
        public GraphicsProfileId profile;
        /// <summary>Quality-ladder level to start from (−1 = the profile's baseline level).</summary>
        public int ladderLevel;
        public string description;

        public ValidationCandidate(GraphicsProfileId profile, int ladderLevel, string description)
        {
            this.profile = profile;
            this.ladderLevel = ladderLevel;
            this.description = description;
        }

        public bool IsBaseline => ladderLevel < 0;
    }

    [Serializable]
    public sealed class Recommendation
    {
        public GraphicsProfileId profile;
        public RecommendationConfidence confidence;
        public bool anyProfilePassed;
        /// <summary>Profiles to try, in order, if the validation run of the recommendation fails.</summary>
        public List<GraphicsProfileId> fallbackOrder = new List<GraphicsProfileId>();
        public List<string> notes = new List<string>();
    }
}
