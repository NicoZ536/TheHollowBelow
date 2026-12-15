using System.Collections.Generic;
using System.Text;
using HollowBelow.Contracts.Ids;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;
using UnityEngine.Rendering;

namespace HollowBelow.Core.EditorTools
{
    /// <summary>
    /// Checks (and on request applies) the binding project-wide player settings from docs/DECISIONS.md
    /// (ADR-031 Metal on macOS, ADR-006 IL2CPP/.NET Standard, linear colour space, force-text serialization, frame timing
    /// stats, layers/collision matrix/physics timing from Contracts.Ids.GameLayers and ADR-018).
    /// Quality/URP settings are owned by rendering-performance and validated by their own tools.
    /// Batchmode: -executeMethod HollowBelow.Core.EditorTools.ProjectSettingsGuard.ValidateOrExit
    /// </summary>
    public static class ProjectSettingsGuard
    {
        public const string ProductName = "The Hollow Below";

        /// <summary>ADR-018: 50 Hz physics.</summary>
        public const float FixedTimestep = 0.02f;

        public const float MaximumAllowedTimestep = 0.0667f;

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

            GraphicsDeviceType[] windowsApis = PlayerSettings.GetGraphicsAPIs(BuildTarget.StandaloneWindows64);
            if (PlayerSettings.GetUseDefaultGraphicsAPIs(BuildTarget.StandaloneWindows64) || windowsApis.Length != 1 || windowsApis[0] != GraphicsDeviceType.Direct3D12)
            {
                issues.Add("Windows graphics APIs must be exactly [Direct3D12] (ADR-031, secondary platform).");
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

            ValidateLayersAndPhysics(issues);
            return issues;
        }

        public static void Apply()
        {
            PlayerSettings.colorSpace = ColorSpace.Linear;
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.StandaloneOSX, false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.StandaloneOSX, new[] { GraphicsDeviceType.Metal });
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.StandaloneWindows64, false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.StandaloneWindows64, new[] { GraphicsDeviceType.Direct3D12 });
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Standalone, ScriptingImplementation.IL2CPP);
            PlayerSettings.SetApiCompatibilityLevel(NamedBuildTarget.Standalone, ApiCompatibilityLevel.NET_Standard);
            PlayerSettings.gcIncremental = true;
            PlayerSettings.enableFrameTimingStats = true;
            PlayerSettings.runInBackground = false;
            PlayerSettings.macRetinaSupport = true;
            PlayerSettings.productName = ProductName;
            EditorSettings.serializationMode = SerializationMode.ForceText;
            ApplyLayersAndPhysics();
        }

        /// <summary>Layers (ARCHITECTURE §11.1), collision matrix and physics timing (§11.2, ADR-018).</summary>
        private static void ValidateLayersAndPhysics(List<string> issues)
        {
            foreach (KeyValuePair<int, string> layer in GameLayers.All)
            {
                if (LayerMask.LayerToName(layer.Key) != layer.Value)
                {
                    issues.Add("Layer " + layer.Key + " must be named '" + layer.Value + "' (is '" + LayerMask.LayerToName(layer.Key) + "').");
                }
            }

            foreach (KeyValuePair<int, string> a in GameLayers.All)
            {
                for (int b = 0; b < 32; b++)
                {
                    bool shouldCollide = GameLayers.ShouldCollide(a.Key, b);
                    if (Physics.GetIgnoreLayerCollision(a.Key, b) == shouldCollide)
                    {
                        issues.Add("Collision " + a.Value + " ↔ layer " + b + " must be " + (shouldCollide ? "enabled" : "disabled") + ".");
                    }
                }
            }

            if (System.Math.Abs(Time.fixedDeltaTime - FixedTimestep) > 0.0001f)
            {
                issues.Add("Fixed timestep must be " + FixedTimestep + " s (is " + Time.fixedDeltaTime + ").");
            }

            if (System.Math.Abs(Time.maximumDeltaTime - MaximumAllowedTimestep) > 0.0001f)
            {
                issues.Add("Maximum allowed timestep must be " + MaximumAllowedTimestep + " s (is " + Time.maximumDeltaTime + ").");
            }

            if (Physics.autoSyncTransforms)
            {
                issues.Add("Physics Auto Sync Transforms must be disabled.");
            }
        }

        private static void ApplyLayersAndPhysics()
        {
            UnityEngine.Object[] tagManagerAssets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset");
            if (tagManagerAssets != null && tagManagerAssets.Length > 0)
            {
                var tagManager = new SerializedObject(tagManagerAssets[0]);
                SerializedProperty layers = tagManager.FindProperty("layers");
                foreach (KeyValuePair<int, string> layer in GameLayers.All)
                {
                    layers.GetArrayElementAtIndex(layer.Key).stringValue = layer.Value;
                }

                tagManager.ApplyModifiedPropertiesWithoutUndo();
            }
            else
            {
                Debug.LogError("[ProjectSettingsGuard] ProjectSettings/TagManager.asset not found; layers not applied.");
            }

            foreach (KeyValuePair<int, string> a in GameLayers.All)
            {
                for (int b = 0; b < 32; b++)
                {
                    Physics.IgnoreLayerCollision(a.Key, b, !GameLayers.ShouldCollide(a.Key, b));
                }
            }

            Time.fixedDeltaTime = FixedTimestep;
            Time.maximumDeltaTime = MaximumAllowedTimestep;
            Physics.autoSyncTransforms = false;
        }
    }
}
