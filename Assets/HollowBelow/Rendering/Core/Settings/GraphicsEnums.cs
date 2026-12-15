// THE HOLLOW BELOW – Rendering Core
// Engine-independent enums shared by profiles, adaptive controller and benchmark.
// This assembly deliberately has no UnityEngine reference so it can be unit-tested
// outside the editor (see Tools/RenderingCoreTests).

namespace HollowBelow.Rendering.Core
{
    /// <summary>Built-in graphics profiles. The numeric values are persisted – do not reorder.</summary>
    public enum GraphicsProfileId
    {
        MacBookNeoOptimized = 0,
        Low = 1,
        Medium = 2,
        High = 3,
        Ultra = 4,
        Custom = 5,
    }

    /// <summary>Upscaling filter used when the internal render scale is below 1.</summary>
    public enum UpscalerMode
    {
        /// <summary>Plain bilinear upscale. Cheapest, softest.</summary>
        Bilinear = 0,
        /// <summary>AMD FidelityFX Super Resolution 1.0 (spatial, built into URP).</summary>
        Fsr1 = 1,
        /// <summary>Unity Spatial-Temporal Post-processing (built into URP 17). Forces temporal AA.</summary>
        Stp = 2,
    }

    public enum AntiAliasingMode
    {
        None = 0,
        Fxaa = 1,
        Smaa = 2,
        Taa = 3,
    }

    /// <summary>Mirrors URP TemporalAAQuality; also used as STP/TAA quality.</summary>
    public enum TemporalQuality
    {
        VeryLow = 0,
        Low = 1,
        Medium = 2,
        High = 3,
        VeryHigh = 4,
    }

    /// <summary>Generic four-step quality used for GPU effects that can be switched off.</summary>
    public enum EffectQuality
    {
        Off = 0,
        Low = 1,
        Medium = 2,
        High = 3,
    }

    /// <summary>Mirrors URP SoftShadowQuality (without UsePipelineSettings).</summary>
    public enum SoftShadowLevel
    {
        Low = 0,
        Medium = 1,
        High = 2,
    }

    /// <summary>Coarse hardware classification used for first-launch defaults (the benchmark is authoritative).</summary>
    public enum HardwareClass
    {
        Unknown = 0,
        /// <summary>Apple A18 Pro based MacBook Neo (5-core GPU, 8 GB unified memory).</summary>
        MacBookNeo = 1,
        /// <summary>Apple Silicon base chips (M-series without Pro/Max/Ultra).</summary>
        AppleSiliconBase = 2,
        /// <summary>Apple Silicon Pro/Max/Ultra.</summary>
        AppleSiliconHigh = 3,
        /// <summary>Integrated or entry-level PC graphics.</summary>
        PcLow = 4,
        /// <summary>Mainstream discrete PC graphics.</summary>
        PcMid = 5,
        /// <summary>High-end discrete PC graphics.</summary>
        PcHigh = 6,
    }

    /// <summary>What limits the frame rate according to the last measurement window.</summary>
    public enum PerformanceBound
    {
        Unknown = 0,
        Gpu = 1,
        Cpu = 2,
        Balanced = 3,
    }
}
