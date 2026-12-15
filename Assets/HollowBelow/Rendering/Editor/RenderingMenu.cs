using HollowBelow.Rendering.Benchmark;
using UnityEditor;
using UnityEngine;

namespace HollowBelow.Rendering.Editor
{
    static class RenderingMenu
    {
        [MenuItem("Tools/Hollow Below/Rendering/Run Benchmark (Quick)", priority = 20)]
        static void RunQuick() => RunBenchmark(BenchmarkOptions.Quick());

        [MenuItem("Tools/Hollow Below/Rendering/Run Benchmark (Full)", priority = 21)]
        static void RunFull() => RunBenchmark(BenchmarkOptions.Full());

        [MenuItem("Tools/Hollow Below/Rendering/Run Benchmark (MacBook Neo profile only)", priority = 22)]
        static void RunNeo()
        {
            var options = BenchmarkOptions.Quick();
            options.profiles = new System.Collections.Generic.List<Core.GraphicsProfileId> { Core.GraphicsProfileId.MacBookNeoOptimized };
            options.applyRecommendation = false;
            RunBenchmark(options);
        }

        static void RunBenchmark(BenchmarkOptions options)
        {
            if (!Application.isPlaying)
            {
                EditorUtility.DisplayDialog("Hollow Below – Benchmark",
                    "Enter Play Mode first. Editor measurements include editor overhead and are only useful for smoke tests – " +
                    "meaningful numbers require a release build on the target machine.", "OK");
                return;
            }
            options.applyRecommendation = false; // never change the developer's settings implicitly
            BenchmarkRunner.Run(options, r => Debug.Log("[HollowBelow.Benchmark] Report: " + r.reportDirectory));
        }

        [MenuItem("Tools/Hollow Below/Rendering/Toggle Performance Overlay", priority = 40)]
        static void ToggleOverlay()
        {
            if (!Application.isPlaying) { Debug.Log("Performance overlay is available in Play Mode."); return; }
            PerformanceOverlay.Visible = !PerformanceOverlay.Visible;
        }

        [MenuItem("Tools/Hollow Below/Rendering/Open Benchmark Reports Folder", priority = 41)]
        static void OpenReports()
        {
            string dir = System.IO.Path.Combine(Application.persistentDataPath, "Benchmarks");
            System.IO.Directory.CreateDirectory(dir);
            EditorUtility.RevealInFinder(dir);
        }
    }
}
