using HollowBelow.Rendering.Core;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace HollowBelow.Rendering
{
    /// <summary>
    /// Project-wide rendering configuration. Created by
    /// <c>Tools ▸ Hollow Below ▸ Rendering ▸ Setup Project Rendering</c> at
    /// <c>Assets/HollowBelow/Rendering/Resources/HollowBelowRenderingConfig.asset</c>
    /// and loaded automatically at start-up.
    /// </summary>
    [CreateAssetMenu(menuName = "Hollow Below/Rendering/Rendering Config", fileName = ResourceName)]
    public sealed class RenderingConfig : ScriptableObject
    {
        public const string ResourceName = "HollowBelowRenderingConfig";

        [Header("Pipeline")]
        [Tooltip("Template URP asset. At runtime a private copy is made so that adaptive changes never dirty the asset on disk.")]
        public UniversalRenderPipelineAsset pipelineTemplate;

        [Tooltip("Renderer index (in the URP asset's renderer list) per SSAO quality. Index order: High, Medium, Low, Off.")]
        public int[] rendererIndexByAmbientOcclusion = { 0, 1, 2, 3 };

        [Header("Defaults")]
        [Tooltip("Run the benchmark automatically on first launch (otherwise the hardware classifier picks the start profile).")]
        public bool benchmarkOnFirstLaunch = true;

        [Tooltip("Adaptive performance is enabled by default; players can switch it off.")]
        public bool adaptiveEnabledByDefault = true;

        [Tooltip("Controller tuning. The defaults favour stability over reaction speed.")]
        public AdaptiveConfig adaptive = new AdaptiveConfig();

        [Header("Weathering (global surface ageing, see VISUAL_STYLE_GUIDE.md)")]
        [Tooltip("Tileable grime/rust/stain colour texture (RGB) with a height/variation mask in A.")]
        public Texture2D weatheringGrimeMap;

        [Tooltip("Tileable greyscale noise used for wetness puddles and streaks. A procedural fallback is generated if empty.")]
        public Texture2D weatheringNoiseMap;

        [Header("Shared materials (referenced here so they are included in builds)")]
        [Tooltip("Default material for VolumetricBeam components (shader HollowBelow/VolumetricBeam).")]
        public Material volumetricBeamMaterial;

        [Tooltip("Materials that keep shader_feature variants alive for materials created at runtime (benchmark). Filled by the setup wizard.")]
        public Material[] shaderVariantKeepAlive;

        public static RenderingConfig Load()
        {
            var config = Resources.Load<RenderingConfig>(ResourceName);
            if (config == null)
            {
                Debug.LogWarning("[HollowBelow.Rendering] No RenderingConfig found in Resources – using defaults. " +
                                 "Run Tools > Hollow Below > Rendering > Setup Project Rendering.");
                config = CreateInstance<RenderingConfig>();
                config.hideFlags = HideFlags.DontSave;
            }
            return config;
        }

        public int RendererIndexFor(EffectQuality ambientOcclusion)
        {
            int slot = 3 - (int)ambientOcclusion; // High=0, Medium=1, Low=2, Off=3
            if (rendererIndexByAmbientOcclusion == null || slot < 0 || slot >= rendererIndexByAmbientOcclusion.Length)
                return -1;
            return rendererIndexByAmbientOcclusion[slot];
        }
    }
}
