using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;
using UnityEngine.Rendering;

namespace HollowBelow.Core.EditorTools
{
    /// <summary>
    /// Checks (and on request applies) the binding project-wide player settings from docs/DECISIONS.md
    /// (ADR-002 Metal only, ADR-006 IL2CPP/.NET Standard, linear colour space, force-text serialization).
    /// Quality/URP settings are owned by rendering-performance and validated by their own tools.
    /// Batchmode: -executeMethod HollowBelow.Core.EditorTools.ProjectSettingsGuard.ValidateOrExit
    /// </summary>
    public static class ProjectSettingsGuard
    {
        public const string ProductName = "The Hollow Below";

        [MenuItem("Hollow Below/Project/Validate Project Settings")]
        public static void ValidateFromMenu()
        {
            List<string> issues = Validate();
            if (issues.Count == 0)
            {
                Debug.Log("[ProjectSettingsGuard] All project settings match the architecture decisions.");
                return;
            }

            Debug.LogWarning("[ProjectSettingsGuard] " + issues.Count + " deviation(s):\n- " + string.Join("\n- ", issues));
        }

        [MenuItem("Hollow Below/Project/Apply Project Settings")]
        public static void ApplyFromMenu()
        {
            Apply();
            AssetDatabase.SaveAssets();
            ValidateFromMenu();
        }

        /// <summary>CI/batchmode entry point. Exits with code 1 if any setting deviates.</summary>
        public static void ValidateOrExit()
        {
            List<string> issues = Validate();
            var report = new StringBuilder();
            foreach (string issue in issues)
            {
                report.AppendLine("ProjectSettingsGuard: " + issue);
            }

            if (issues.Count > 0)
            {
                Debug.LogError(report.ToString());
                EditorApplication.Exit(1);
                return;
            }

            Debug.Log("ProjectSettingsGuard: OK");
            EditorApplication.Exit(0);
        }

        public static List<string> Validate()
        {
            var issues = new List<string>();

            if (PlayerSettings.colorSpace != ColorSpace.Linear)
            {
                issues.Add("Color space must be Linear.");
            }

            GraphicsDeviceType[] macApis = PlayerSettings.GetGraphicsAPIs(BuildTarget.StandaloneOSX);
            if (PlayerSettings.GetUseDefaultGraphicsAPIs(BuildTarget.StandaloneOSX) || macApis.Length != 1 || macApis[0] != GraphicsDeviceType.Metal)
            {
                issues.Add("macOS graphics APIs must be exactly [Metal] (auto graphics API disabled).");
            }

            if (PlayerSettings.GetScriptingBackend(NamedBuildTarget.Standalone) != ScriptingImplementation.IL2CPP)
            {
                issues.Add("Standalone scripting backend must be IL2CPP.");
            }

            if (PlayerSettings.GetApiCompatibilityLevel(NamedBuildTarget.Standalone) != ApiCompatibilityLevel.NET_Standard)
            {
                issues.Add("Standalone API compatibility level must be .NET Standard.");
            }

            if (!PlayerSettings.gcIncremental)
            {
                issues.Add("Incremental GC must be enabled.");
            }

            if (!PlayerSettings.enableFrameTimingStats)
            {
                issues.Add("Frame Timing Stats must be enabled (FrameTimingManager CPU/GPU times for adaptive quality, #88).");
            }

            if (PlayerSettings.runInBackground)
            {
                issues.Add("Run In Background must be disabled (no work while unfocused, saves battery on laptops).");
            }

            if (!PlayerSettings.macRetinaSupport)
            {
                issues.Add("macOS Retina support must be enabled (render scale handles cost).");
            }

            if (EditorSettings.serializationMode != SerializationMode.ForceText)
            {
                issues.Add("Asset serialization must be Force Text.");
            }

            if (PlayerSettings.productName != ProductName)
            {
                issues.Add("Product name must be '" + ProductName + "'.");
            }

            return issues;
        }

        public static void Apply()
        {
            PlayerSettings.colorSpace = ColorSpace.Linear;
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.StandaloneOSX, false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.StandaloneOSX, new[] { GraphicsDeviceType.Metal });
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Standalone, ScriptingImplementation.IL2CPP);
            PlayerSettings.SetApiCompatibilityLevel(NamedBuildTarget.Standalone, ApiCompatibilityLevel.NET_Standard);
            PlayerSettings.gcIncremental = true;
            PlayerSettings.enableFrameTimingStats = true;
            PlayerSettings.runInBackground = false;
            PlayerSettings.macRetinaSupport = true;
            PlayerSettings.productName = ProductName;
            EditorSettings.serializationMode = SerializationMode.ForceText;
        }
    }
}
