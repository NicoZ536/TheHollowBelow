using System;

namespace HollowBelow.Rendering.Domain
{
    /// <summary>Engine-independent snapshot of the relevant hardware facts (filled from UnityEngine.SystemInfo at runtime).</summary>
    [Serializable]
    public sealed class HardwareInfo
    {
        public string deviceModel = "";
        public string processorType = "";
        public int processorCount;
        public string graphicsDeviceName = "";
        public string graphicsDeviceVendor = "";
        public string graphicsDeviceType = "";
        public int graphicsMemoryMB;
        public int systemMemoryMB;
        public string operatingSystem = "";
        public int screenWidth;
        public int screenHeight;
        public double refreshRateHz;
        public bool supportsComputeShaders = true;

        public bool IsMac => operatingSystem.IndexOf("Mac", StringComparison.OrdinalIgnoreCase) >= 0;
        public bool IsAppleGpu => graphicsDeviceName.IndexOf("Apple", StringComparison.OrdinalIgnoreCase) >= 0
                                  || graphicsDeviceVendor.IndexOf("Apple", StringComparison.OrdinalIgnoreCase) >= 0;
        /// <summary>Apple Silicon shares one memory pool between CPU and GPU.</summary>
        public bool HasUnifiedMemory => IsAppleGpu;
    }

    /// <summary>
    /// Heuristic first-launch classification. It is only used to pick a sensible starting
    /// profile before the benchmark has run – the benchmark result always wins.
    ///
    /// MacBook Neo detection deliberately relies on the chip name ("A18 Pro") reported by the
    /// OS, not on a guessed Mac model identifier.
    /// </summary>
    public static class HardwareClassifier
    {
        public static HardwareClass Classify(HardwareInfo hw)
        {
            if (hw == null) return HardwareClass.Unknown;
            string gpu = hw.graphicsDeviceName ?? "";
            string cpu = hw.processorType ?? "";

            if (IsMacBookNeo(hw)) return HardwareClass.MacBookNeo;

            if (hw.IsAppleGpu)
            {
                if (Contains(gpu, " Pro") || Contains(gpu, " Max") || Contains(gpu, " Ultra") ||
                    Contains(cpu, " Pro") || Contains(cpu, " Max") || Contains(cpu, " Ultra"))
                    return HardwareClass.AppleSiliconHigh;
                return HardwareClass.AppleSiliconBase;
            }

            // PC: integrated graphics or very small VRAM → low.
            bool integrated = Contains(gpu, "Intel(R) UHD") || Contains(gpu, "Intel(R) HD") || Contains(gpu, "Iris")
                              || (Contains(gpu, "Radeon(TM) Graphics") || Contains(gpu, "Radeon Graphics"))
                              || Contains(gpu, "Vega 8") || Contains(gpu, "Vega 11");
            if (integrated || (hw.graphicsMemoryMB > 0 && hw.graphicsMemoryMB < 3500))
                return HardwareClass.PcLow;
            if (hw.graphicsMemoryMB >= 10000)
                return HardwareClass.PcHigh;
            if (hw.graphicsMemoryMB > 0)
                return HardwareClass.PcMid;
            return HardwareClass.Unknown;
        }

        public static bool IsMacBookNeo(HardwareInfo hw)
        {
            if (hw == null) return false;
            bool a18Pro = Contains(hw.processorType, "A18 Pro") || Contains(hw.graphicsDeviceName, "A18 Pro");
            return a18Pro && hw.IsMac;
        }

        /// <summary>Passively cooled devices throttle under sustained load: the benchmark keeps extra headroom.</summary>
        public static bool IsLikelyPassivelyCooled(HardwareInfo hw)
        {
            if (hw == null) return false;
            return IsMacBookNeo(hw) || Contains(hw.deviceModel, "MacBookAir");
        }

        /// <summary>Profile used on first launch before any benchmark result exists.</summary>
        public static GraphicsProfileId DefaultProfile(HardwareClass c)
        {
            switch (c)
            {
                case HardwareClass.MacBookNeo: return GraphicsProfileId.MacBookNeoOptimized;
                case HardwareClass.AppleSiliconBase: return GraphicsProfileId.Medium;
                case HardwareClass.AppleSiliconHigh: return GraphicsProfileId.High;
                case HardwareClass.PcLow: return GraphicsProfileId.Low;
                case HardwareClass.PcMid: return GraphicsProfileId.Medium;
                case HardwareClass.PcHigh: return GraphicsProfileId.High;
                default: return GraphicsProfileId.Medium;
            }
        }

        static bool Contains(string haystack, string needle) =>
            !string.IsNullOrEmpty(haystack) && haystack.IndexOf(needle, StringComparison.OrdinalIgnoreCase) >= 0;
    }

    /// <summary>
    /// Identity of a machine for "calibration already done" (gfx.calibration_fingerprint): GPU, graphics API, system
    /// memory and display. A GPU or display change requests a new calibration.
    /// </summary>
    public static class HardwareFingerprint
    {
        public static string Of(HardwareInfo hw)
        {
            if (hw == null) return string.Empty;
            return hw.graphicsDeviceName + "|" + hw.graphicsDeviceType + "|" + hw.systemMemoryMB + "|" + hw.screenWidth + "x" + hw.screenHeight;
        }

        public static bool NeedsCalibration(string storedFingerprint, HardwareInfo hw) =>
            string.IsNullOrEmpty(storedFingerprint) || storedFingerprint != Of(hw);
    }

    /// <summary>
    /// Derives memory budgets from installed memory. On 8 GB unified-memory machines the GPU and CPU share one pool
    /// with macOS; the process footprint must stay ≤ 3.0 GB (PERFORMANCE_REQUIREMENTS §5), so texture memory is
    /// bounded explicitly.
    /// </summary>
    public static class MemoryBudgetPlanner
    {
        /// <summary>Process footprint limit on 8 GB devices (PERFORMANCE_REQUIREMENTS §2/§5: ≤ 3.0 GB).</summary>
        public const int FootprintLimit8GbMB = 3000;
        /// <summary>Share of system memory the game may use on larger unified-memory devices.</summary>
        public const double UnifiedMemoryGameShare = 0.40;
        /// <summary>Share of the game budget reserved for streamed textures on unified-memory devices.</summary>
        public const double UnifiedTextureShare = 0.30;
        /// <summary>Share of dedicated VRAM used for streamed textures (rest: render targets, meshes, shadow maps, driver).</summary>
        public const double DedicatedVramTextureShare = 0.5;

        /// <summary>Total memory the game should stay below (MB). Used by the benchmark's pass criteria.</summary>
        public static int GameMemoryBudgetMB(HardwareInfo hw)
        {
            if (hw == null || hw.systemMemoryMB <= 0) return 4096;
            if (hw.HasUnifiedMemory)
                return hw.systemMemoryMB <= 8192 ? FootprintLimit8GbMB : (int)(hw.systemMemoryMB * UnifiedMemoryGameShare);
            return (int)Math.Min(hw.systemMemoryMB * 0.6, 12288);
        }

        /// <summary>Upper limit for the texture streaming budget on this machine.</summary>
        public static int MaxTextureStreamingBudgetMB(HardwareInfo hw)
        {
            if (hw == null) return 1024;
            if (hw.HasUnifiedMemory)
            {
                int unified = (int)(GameMemoryBudgetMB(hw) * UnifiedTextureShare);
                return Math.Max(256, unified);
            }
            if (hw.graphicsMemoryMB > 0)
                return Math.Max(256, (int)(hw.graphicsMemoryMB * DedicatedVramTextureShare));
            return 1024;
        }

        /// <summary>Returns a copy whose texture budget does not exceed what the machine can afford.</summary>
        public static GraphicsSettingsData ClampToHardware(GraphicsSettingsData settings, HardwareInfo hw)
        {
            if (settings == null) throw new ArgumentNullException(nameof(settings));
            var s = settings.Clone();
            int max = MaxTextureStreamingBudgetMB(hw);
            if (s.textureStreamingBudgetMB > max) s.textureStreamingBudgetMB = max;
            return s;
        }
    }
}
