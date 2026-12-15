using HollowBelow.Rendering.Domain;
using UnityEngine;

namespace HollowBelow.Rendering
{
    /// <summary>Fills the engine-independent <see cref="HardwareInfo"/> from <see cref="SystemInfo"/>.</summary>
    public static class HardwareProbe
    {
        public static HardwareInfo Capture()
        {
            var resolution = Screen.currentResolution;
            return new HardwareInfo
            {
                deviceModel = SystemInfo.deviceModel ?? "",
                processorType = SystemInfo.processorType ?? "",
                processorCount = SystemInfo.processorCount,
                graphicsDeviceName = SystemInfo.graphicsDeviceName ?? "",
                graphicsDeviceVendor = SystemInfo.graphicsDeviceVendor ?? "",
                graphicsDeviceType = SystemInfo.graphicsDeviceType.ToString(),
                graphicsMemoryMB = SystemInfo.graphicsMemorySize,
                systemMemoryMB = SystemInfo.systemMemorySize,
                operatingSystem = SystemInfo.operatingSystem ?? "",
                screenWidth = resolution.width,
                screenHeight = resolution.height,
                refreshRateHz = resolution.refreshRateRatio.value,
                supportsComputeShaders = SystemInfo.supportsComputeShaders,
            };
        }
    }
}
