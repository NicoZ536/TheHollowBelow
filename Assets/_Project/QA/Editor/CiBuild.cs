// THE HOLLOW BELOW - CI build entry point (Owner: qa-integration, Session 6)
//
// Called by .github/workflows/unity-ci.yml through GameCI (buildMethod: HollowBelow.QA.Editor.CiBuild.Build)
// or locally:
//   Unity -batchmode -quit -projectPath . -buildTarget StandaloneOSX \
//         -executeMethod HollowBelow.QA.Editor.CiBuild.Build \
//         -customBuildTarget StandaloneOSX -customBuildPath Builds/macOS/TheHollowBelow.app [-thbQaBuild]
//
// -thbQaBuild produces a development build with the THB_QA define, which includes the QA perf
// recorder and the soak runner (Assets/_Project/QA/Runtime). Release builds do not contain them.
// The method exits the editor with code 1 on any failure, so CI cannot report a failed build as success.
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace HollowBelow.QA.Editor
{
    public static class CiBuild
    {
        public static void Build()
        {
            int exitCode = 1;
            try
            {
                exitCode = BuildFromCommandLine(Environment.GetCommandLineArgs()) ? 0 : 1;
            }
            catch (Exception ex)
            {
                Debug.LogError($"[CiBuild] Build failed with exception: {ex}");
            }
            EditorApplication.Exit(exitCode);
        }

        public static bool BuildFromCommandLine(string[] args)
        {
            string targetName = Arg(args, "-customBuildTarget") ?? EditorUserBuildSettings.activeBuildTarget.ToString();
            if (!Enum.TryParse(targetName, out BuildTarget target))
                throw new ArgumentException($"unknown build target '{targetName}'");
            string path = Arg(args, "-customBuildPath") ?? DefaultPath(target);
            bool qaBuild = args.Any(a => string.Equals(a, "-thbQaBuild", StringComparison.OrdinalIgnoreCase));

            var scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
            if (scenes.Length == 0)
            {
                Debug.LogError("[CiBuild] No enabled scenes in Build Settings - refusing to build an empty player.");
                return false;
            }

            if (target == BuildTarget.StandaloneOSX) SetMacArchitecture(Arg(args, "-thbMacArch") ?? "ARM64");

            var named = NamedBuildTarget.FromBuildTargetGroup(BuildPipeline.GetBuildTargetGroup(target));
            string originalDefines = PlayerSettings.GetScriptingDefineSymbols(named);
            try
            {
                if (qaBuild && !originalDefines.Split(';').Contains("THB_QA"))
                    PlayerSettings.SetScriptingDefineSymbols(named, string.IsNullOrEmpty(originalDefines) ? "THB_QA" : originalDefines + ";THB_QA");

                var options = new BuildPlayerOptions
                {
                    scenes = scenes,
                    target = target,
                    locationPathName = path,
                    options = qaBuild ? BuildOptions.Development : BuildOptions.None,
                };
                Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path)) ?? ".");
                Debug.Log($"[CiBuild] Building {target} ({(qaBuild ? "QA development" : "release")}) -> {path}; scenes: {string.Join(", ", scenes)}");
                BuildReport report = BuildPipeline.BuildPlayer(options);
                BuildSummary summary = report.summary;
                Debug.Log($"[CiBuild] Result {summary.result}, {summary.totalErrors} error(s), {summary.totalWarnings} warning(s), " +
                          $"size {summary.totalSize / (1024 * 1024)} MB, time {summary.totalTime}");
                return summary.result == BuildResult.Succeeded && summary.totalErrors == 0;
            }
            finally
            {
                PlayerSettings.SetScriptingDefineSymbols(named, originalDefines);
            }
        }

        /// <summary>
        /// Sets UnityEditor.OSXStandalone.UserBuildSettings.architecture via reflection, so this file compiles
        /// in editors without the macOS build module (e.g. the Windows build container).
        /// </summary>
        private static void SetMacArchitecture(string arch)
        {
            var type = AppDomain.CurrentDomain.GetAssemblies()
                .Select(a => a.GetType("UnityEditor.OSXStandalone.UserBuildSettings", false))
                .FirstOrDefault(t => t != null);
            var prop = type?.GetProperty("architecture", BindingFlags.Public | BindingFlags.Static);
            if (prop == null)
            {
                Debug.LogError("[CiBuild] macOS build module not found: cannot select the Apple Silicon architecture.");
                throw new InvalidOperationException("macOS build support missing");
            }
            prop.SetValue(null, Enum.Parse(prop.PropertyType, arch));
            Debug.Log($"[CiBuild] macOS architecture: {prop.GetValue(null)}");
        }

        private static string DefaultPath(BuildTarget target) => target switch
        {
            BuildTarget.StandaloneOSX => "Builds/macOS/TheHollowBelow.app",
            BuildTarget.StandaloneWindows64 => "Builds/Windows64/TheHollowBelow.exe",
            _ => $"Builds/{target}/TheHollowBelow",
        };

        private static string Arg(string[] args, string name)
        {
            for (int i = 0; i < args.Length - 1; i++)
                if (string.Equals(args[i], name, StringComparison.OrdinalIgnoreCase)) return args[i + 1];
            return null;
        }
    }
}
