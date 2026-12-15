// THE HOLLOW BELOW - build pipeline (Owner: qa-integration, Q-04). Not executed in a Unity editor yet.
//
// Batchmode (CI via GameCI buildMethod, or locally):
//   Unity -batchmode -quit -projectPath . -buildTarget StandaloneOSX \
//         -executeMethod HollowBelow.QA.Editor.CiBuild.Build \
//         -customBuildTarget StandaloneOSX -customBuildPath Builds/macOS/TheHollowBelow.app \
//         [-thbProfile development|release] [-thbBackend mono|il2cpp] [-thbMacArch ARM64|x64ARM64] \
//         [-buildVersion 0.1.0] [-thbQaBuild]
// Menu: Tools > Hollow Below > QA > Build … (same code path, output under Builds/).
//
// Profiles:  development = Development build + THB_QA define (perf recorder, soak and benchmark runner);
//            release     = no development flag, no THB_QA, QA assemblies excluded by their define constraints.
// Backend:   IL2CPP for macOS needs a macOS host with Xcode; Windows IL2CPP needs a Windows host. CI on Linux uses Mono.
// Version:   -buildVersion (GameCI passes it) or PlayerSettings.bundleVersion; build number from GITHUB_RUN_NUMBER.
// Output:    the player plus build_report.json next to it (target, profile, backend, arch, version, commit,
//            result, size, duration, errors, warnings, scenes).
// Player settings changed for the build (defines, backend, version, architecture) are restored afterwards, so a
// local build never leaves modified ProjectSettings behind. Any failure exits the editor with code 1.
using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace HollowBelow.QA.Editor
{
    public static class CiBuild
    {
        public enum Profile
        {
            Development,
            Release,
        }

        public enum Backend
        {
            Mono,
            Il2Cpp,
        }

        public sealed class Request
        {
            public BuildTarget Target;
            public string Path;
            public Profile Profile = Profile.Development;
            public Backend Backend = Backend.Mono;
            public string MacArchitecture = "ARM64";
            public string Version;
        }

        /// <summary>Entry point for -executeMethod.</summary>
        public static void Build()
        {
            int exitCode = 1;
            try
            {
                exitCode = Run(FromCommandLine(Environment.GetCommandLineArgs())) ? 0 : 1;
            }
            catch (Exception ex)
            {
                Debug.LogError($"[CiBuild] Build failed with exception: {ex}");
            }
            EditorApplication.Exit(exitCode);
        }

        [MenuItem("Tools/Hollow Below/QA/Build macOS Apple Silicon (Development)")]
        private static void MenuMacDevelopment() => RunFromMenu(BuildTarget.StandaloneOSX, Profile.Development);

        [MenuItem("Tools/Hollow Below/QA/Build macOS Apple Silicon (Release)")]
        private static void MenuMacRelease() => RunFromMenu(BuildTarget.StandaloneOSX, Profile.Release);

        [MenuItem("Tools/Hollow Below/QA/Build Windows x64 (Development)")]
        private static void MenuWinDevelopment() => RunFromMenu(BuildTarget.StandaloneWindows64, Profile.Development);

        [MenuItem("Tools/Hollow Below/QA/Build Windows x64 (Release)")]
        private static void MenuWinRelease() => RunFromMenu(BuildTarget.StandaloneWindows64, Profile.Release);

        private static void RunFromMenu(BuildTarget target, Profile profile)
        {
            // IL2CPP only when the host can build it (macOS player on macOS, Windows player on Windows).
            bool nativeHost = (target == BuildTarget.StandaloneOSX && Application.platform == RuntimePlatform.OSXEditor)
                              || (target == BuildTarget.StandaloneWindows64 && Application.platform == RuntimePlatform.WindowsEditor);
            var request = new Request
            {
                Target = target,
                Path = DefaultPath(target, profile),
                Profile = profile,
                Backend = profile == Profile.Release && nativeHost ? Backend.Il2Cpp : Backend.Mono,
            };
            bool ok = Run(request);
            EditorUtility.DisplayDialog("The Hollow Below – Build", ok
                ? $"Build succeeded:\n{request.Path}"
                : "Build FAILED – see the Console and build_report.json.", "OK");
        }

        public static Request FromCommandLine(string[] args)
        {
            string targetName = Arg(args, "-customBuildTarget") ?? EditorUserBuildSettings.activeBuildTarget.ToString();
            if (!Enum.TryParse(targetName, out BuildTarget target))
                throw new ArgumentException($"unknown build target '{targetName}'");
            var request = new Request { Target = target };
            bool qaFlag = args.Any(a => string.Equals(a, "-thbQaBuild", StringComparison.OrdinalIgnoreCase));
            string profile = Arg(args, "-thbProfile");
            request.Profile = profile != null
                ? (string.Equals(profile, "release", StringComparison.OrdinalIgnoreCase) ? Profile.Release : Profile.Development)
                : (qaFlag ? Profile.Development : Profile.Release);
            string backend = Arg(args, "-thbBackend");
            request.Backend = string.Equals(backend, "il2cpp", StringComparison.OrdinalIgnoreCase) ? Backend.Il2Cpp : Backend.Mono;
            request.MacArchitecture = Arg(args, "-thbMacArch") ?? "ARM64";
            request.Version = Arg(args, "-buildVersion");
            request.Path = Arg(args, "-customBuildPath") ?? DefaultPath(target, request.Profile);
            return request;
        }

        public static bool Run(Request request)
        {
            if (request == null) throw new ArgumentNullException(nameof(request));
            var scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
            if (scenes.Length == 0)
            {
                Debug.LogError("[CiBuild] No enabled scenes in Build Settings - refusing to build an empty player.");
                WriteReport(request, null, scenes, "no enabled scenes in Build Settings");
                return false;
            }

            var named = NamedBuildTarget.FromBuildTargetGroup(BuildPipeline.GetBuildTargetGroup(request.Target));
            string originalDefines = PlayerSettings.GetScriptingDefineSymbols(named);
            ScriptingImplementation originalBackend = PlayerSettings.GetScriptingBackend(named);
            string originalVersion = PlayerSettings.bundleVersion;
            string originalMacBuild = PlayerSettings.macOS.buildNumber;
            object originalArch = GetMacArchitecture();
            try
            {
                var defines = originalDefines.Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries).ToList();
                defines.Remove("THB_QA");
                if (request.Profile == Profile.Development) defines.Add("THB_QA");
                PlayerSettings.SetScriptingDefineSymbols(named, string.Join(";", defines));
                PlayerSettings.SetScriptingBackend(named,
                    request.Backend == Backend.Il2Cpp ? ScriptingImplementation.IL2CPP : ScriptingImplementation.Mono2x);

                string version = string.IsNullOrWhiteSpace(request.Version) ? originalVersion : request.Version.Trim();
                PlayerSettings.bundleVersion = version;
                string buildNumber = Environment.GetEnvironmentVariable("GITHUB_RUN_NUMBER");
                if (!string.IsNullOrEmpty(buildNumber)) PlayerSettings.macOS.buildNumber = buildNumber;

                if (request.Target == BuildTarget.StandaloneOSX) SetMacArchitecture(request.MacArchitecture);

                var options = new BuildPlayerOptions
                {
                    scenes = scenes,
                    target = request.Target,
                    locationPathName = request.Path,
                    options = request.Profile == Profile.Development ? BuildOptions.Development : BuildOptions.None,
                };
                Directory.CreateDirectory(System.IO.Path.GetDirectoryName(System.IO.Path.GetFullPath(request.Path)) ?? ".");
                Debug.Log($"[CiBuild] {request.Target} {request.Profile} {request.Backend} v{version} -> {request.Path}; scenes: {string.Join(", ", scenes)}");
                BuildReport report = BuildPipeline.BuildPlayer(options);
                BuildSummary summary = report.summary;
                bool ok = summary.result == BuildResult.Succeeded && summary.totalErrors == 0;
                Debug.Log($"[CiBuild] Result {summary.result}, {summary.totalErrors} error(s), {summary.totalWarnings} warning(s), " +
                          $"size {summary.totalSize / (1024 * 1024)} MB, time {summary.totalTime}");
                WriteReport(request, report, scenes, ok ? null : "build result " + summary.result);
                return ok;
            }
            finally
            {
                PlayerSettings.SetScriptingDefineSymbols(named, originalDefines);
                PlayerSettings.SetScriptingBackend(named, originalBackend);
                PlayerSettings.bundleVersion = originalVersion;
                PlayerSettings.macOS.buildNumber = originalMacBuild;
                if (originalArch != null) RestoreMacArchitecture(originalArch);
            }
        }

        private static void WriteReport(Request request, BuildReport report, string[] scenes, string failure)
        {
            try
            {
                string dir = System.IO.Path.GetDirectoryName(System.IO.Path.GetFullPath(request.Path)) ?? ".";
                Directory.CreateDirectory(dir);
                var sb = new StringBuilder(1024);
                sb.Append('{');
                Field(sb, "format", "THB-BUILD v1").Append(',');
                Field(sb, "target", request.Target.ToString()).Append(',');
                Field(sb, "profile", request.Profile.ToString()).Append(',');
                Field(sb, "backend", request.Backend.ToString()).Append(',');
                Field(sb, "mac_architecture", request.Target == BuildTarget.StandaloneOSX ? request.MacArchitecture : "").Append(',');
                Field(sb, "version", PlayerSettings.bundleVersion).Append(',');
                Field(sb, "commit", Environment.GetEnvironmentVariable("GITHUB_SHA") ?? "").Append(',');
                Field(sb, "unity_version", Application.unityVersion).Append(',');
                Field(sb, "built_utc", DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture)).Append(',');
                Field(sb, "path", request.Path).Append(',');
                if (report != null)
                {
                    BuildSummary s = report.summary;
                    Field(sb, "result", s.result.ToString()).Append(',');
                    sb.Append("\"size_bytes\":").Append(s.totalSize.ToString(CultureInfo.InvariantCulture)).Append(',');
                    sb.Append("\"duration_s\":").Append(s.totalTime.TotalSeconds.ToString("0.0", CultureInfo.InvariantCulture)).Append(',');
                    sb.Append("\"errors\":").Append(s.totalErrors.ToString(CultureInfo.InvariantCulture)).Append(',');
                    sb.Append("\"warnings\":").Append(s.totalWarnings.ToString(CultureInfo.InvariantCulture)).Append(',');
                }
                else
                {
                    Field(sb, "result", "NotStarted").Append(',');
                }
                Field(sb, "failure", failure ?? "").Append(',');
                sb.Append("\"scenes\":[").Append(string.Join(",", scenes.Select(Quote))).Append("]}");
                File.WriteAllText(System.IO.Path.Combine(dir, "build_report.json"), sb.ToString());
            }
            catch (Exception ex)
            {
                Debug.LogError($"[CiBuild] Could not write build_report.json: {ex.Message}");
            }
        }

        private static StringBuilder Field(StringBuilder sb, string key, string value) =>
            sb.Append(Quote(key)).Append(':').Append(Quote(value ?? ""));

        private static string Quote(string s) =>
            "\"" + (s ?? "").Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\n", "\\n").Replace("\r", "") + "\"";

        // UnityEditor.OSXStandalone.UserBuildSettings.architecture via reflection, so this file also compiles in
        // editors without the macOS build module (e.g. the Windows build container).
        private static PropertyInfo MacArchitectureProperty()
        {
            var type = AppDomain.CurrentDomain.GetAssemblies()
                .Select(a => a.GetType("UnityEditor.OSXStandalone.UserBuildSettings", false))
                .FirstOrDefault(t => t != null);
            return type?.GetProperty("architecture", BindingFlags.Public | BindingFlags.Static);
        }

        private static object GetMacArchitecture() => MacArchitectureProperty()?.GetValue(null);

        private static void SetMacArchitecture(string arch)
        {
            var prop = MacArchitectureProperty();
            if (prop == null)
            {
                Debug.LogError("[CiBuild] macOS build module not found: cannot select the Apple Silicon architecture.");
                throw new InvalidOperationException("macOS build support missing");
            }
            prop.SetValue(null, Enum.Parse(prop.PropertyType, arch));
            Debug.Log($"[CiBuild] macOS architecture: {prop.GetValue(null)}");
        }

        private static void RestoreMacArchitecture(object value) => MacArchitectureProperty()?.SetValue(null, value);

        private static string DefaultPath(BuildTarget target, Profile profile)
        {
            string suffix = profile == Profile.Development ? "Dev" : "Release";
            switch (target)
            {
                case BuildTarget.StandaloneOSX: return $"Builds/macOS-{suffix}/TheHollowBelow.app";
                case BuildTarget.StandaloneWindows64: return $"Builds/Windows64-{suffix}/TheHollowBelow.exe";
                default: return $"Builds/{target}-{suffix}/TheHollowBelow";
            }
        }

        private static string Arg(string[] args, string name)
        {
            for (int i = 0; i < args.Length - 1; i++)
                if (string.Equals(args[i], name, StringComparison.OrdinalIgnoreCase)) return args[i + 1];
            return null;
        }
    }
}
