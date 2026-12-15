using HollowBelow.Rendering.Core;
using UnityEngine;

namespace HollowBelow.Rendering
{
    /// <summary>
    /// PlayerPrefs storage of the player's graphics choices. Keys are versioned so a future
    /// format change can migrate or reset cleanly.
    /// </summary>
    public static class SettingsPersistence
    {
        const string Prefix = "HB.Graphics.v1.";
        const string KeyProfile = Prefix + "Profile";
        const string KeyCustom = Prefix + "Custom";
        const string KeyAdaptive = Prefix + "Adaptive";
        const string KeyMotionBlur = Prefix + "MotionBlur";
        const string KeyBenchmarkDone = Prefix + "BenchmarkDone";
        const string KeyBenchmarkHardware = Prefix + "BenchmarkHardware";

        public static bool HasProfile => PlayerPrefs.HasKey(KeyProfile);

        public static GraphicsProfileId LoadProfile(GraphicsProfileId fallback)
        {
            int v = PlayerPrefs.GetInt(KeyProfile, (int)fallback);
            return System.Enum.IsDefined(typeof(GraphicsProfileId), v) ? (GraphicsProfileId)v : fallback;
        }

        public static void SaveProfile(GraphicsProfileId id) => PlayerPrefs.SetInt(KeyProfile, (int)id);

        public static GraphicsSettingsData LoadCustom()
        {
            var json = PlayerPrefs.GetString(KeyCustom, "");
            if (string.IsNullOrEmpty(json)) return null;
            try
            {
                var s = new GraphicsSettingsData();
                JsonUtility.FromJsonOverwrite(json, s); // missing fields keep their defaults
                return SettingsValidator.Sanitize(s);
            }
            catch (System.Exception e)
            {
                Debug.LogWarning("[HollowBelow.Rendering] Custom graphics settings could not be read and were reset: " + e.Message);
                return null;
            }
        }

        public static void SaveCustom(GraphicsSettingsData s) => PlayerPrefs.SetString(KeyCustom, JsonUtility.ToJson(s));

        public static bool LoadAdaptive(bool fallback) => PlayerPrefs.GetInt(KeyAdaptive, fallback ? 1 : 0) != 0;
        public static void SaveAdaptive(bool enabled) => PlayerPrefs.SetInt(KeyAdaptive, enabled ? 1 : 0);

        public static bool LoadMotionBlur() => PlayerPrefs.GetInt(KeyMotionBlur, 0) != 0;
        public static void SaveMotionBlur(bool enabled) => PlayerPrefs.SetInt(KeyMotionBlur, enabled ? 1 : 0);

        /// <summary>True when the benchmark already ran on this hardware (GPU name + memory form the fingerprint).</summary>
        public static bool BenchmarkDoneFor(HardwareInfo hw) =>
            PlayerPrefs.GetInt(KeyBenchmarkDone, 0) != 0 && PlayerPrefs.GetString(KeyBenchmarkHardware, "") == Fingerprint(hw);

        public static void MarkBenchmarkDone(HardwareInfo hw)
        {
            PlayerPrefs.SetInt(KeyBenchmarkDone, 1);
            PlayerPrefs.SetString(KeyBenchmarkHardware, Fingerprint(hw));
            PlayerPrefs.Save();
        }

        public static void Save() => PlayerPrefs.Save();

        static string Fingerprint(HardwareInfo hw) =>
            hw == null ? "" : hw.graphicsDeviceName + "|" + hw.graphicsDeviceType + "|" + hw.systemMemoryMB + "|" + hw.screenWidth + "x" + hw.screenHeight;
    }
}
