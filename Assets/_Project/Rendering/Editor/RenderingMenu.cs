using HollowBelow.Rendering.Calibration;
using UnityEditor;
using UnityEngine;

namespace HollowBelow.Rendering.Editor
{
    static class RenderingMenu
    {
        [MenuItem("Hollow Below/Rendering/Run Calibration (Quick)", priority = 20)]
        static void RunQuick() => RunBenchmark(BenchmarkOptions.Quick());

        [MenuItem("Hollow Below/Rendering/Run Calibration (Full)", priority = 21)]
        static void RunFull() => RunBenchmark(BenchmarkOptions.Full());

        [MenuItem("Hollow Below/Rendering/Run Calibration (MacBook Neo profile only)", priority = 22)]
        static void RunNeo()
        {
            var options = BenchmarkOptions.Quick();
            options.profiles = new System.Collections.Generic.List<Domain.GraphicsProfileId> { Domain.GraphicsProfileId.MacBookNeoOptimized };
            options.applyRecommendation = false;
            RunBenchmark(options);
        }

        static void RunBenchmark(BenchmarkOptions options)
        {
            if (!Application.isPlaying)
            {
                EditorUtility.DisplayDialog("Hollow Below – Calibration",
                    "Enter Play Mode first. Editor measurements include editor overhead and are only useful for smoke tests – " +
                    "meaningful numbers require a release build on the target machine.", "OK");
                return;
            }
            options.applyRecommendation = false; // never change the developer's settings implicitly
            BenchmarkRunner.Run(options, r => Debug.Log("[HollowBelow.Calibration] Report: " + r.reportDirectory));
        }

        [MenuItem("Hollow Below/Rendering/Toggle Performance Overlay", priority = 40)]
        static void ToggleOverlay()
        {
            if (!Application.isPlaying) { Debug.Log("Performance overlay is available in Play Mode."); return; }
            HollowBelow.Performance.PerformanceOverlay.Visible = !HollowBelow.Performance.PerformanceOverlay.Visible;
        }

        [MenuItem("Hollow Below/Rendering/Open Calibration Reports Folder", priority = 41)]
        static void OpenReports()
        {
            string dir = System.IO.Path.Combine(Application.persistentDataPath, "calibration");
            System.IO.Directory.CreateDirectory(dir);
            EditorUtility.RevealInFinder(dir);
        }
    }
}
