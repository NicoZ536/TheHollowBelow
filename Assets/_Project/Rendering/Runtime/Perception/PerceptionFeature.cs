using HollowBelow.Rendering.Domain;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.RenderGraphModule.Util;
using UnityEngine.Rendering.Universal;

namespace HollowBelow.Rendering
{
    /// <summary>
    /// Full-screen perception pass (concussion blur/double vision, reality glitch). Enqueued only while
    /// <see cref="PerceptionEffectsService"/> reports an active full-screen effect, so it costs nothing otherwise.
    /// Runs before URP post-processing, so bloom, grading, vignette and the volume-based perception effects apply on top.
    /// Added to every renderer by the setup wizard.
    /// </summary>
    public sealed class PerceptionFeature : ScriptableRendererFeature
    {
        public const string ShaderName = "Hidden/HollowBelow/Perception";

        public Shader shader;
        public RenderPassEvent passEvent = RenderPassEvent.BeforeRenderingPostProcessing;

        /// <summary>Current full-screen parameters; written by <see cref="PerceptionEffectsService"/> once per frame.</summary>
        internal static PerceptionOutput s_Output;

        Material m_Material;
        PerceptionPass m_Pass;

        public override void Create()
        {
            m_Pass = new PerceptionPass { renderPassEvent = passEvent };
        }

        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
        {
            if (!s_Output.NeedsFullscreenPass || shader == null) return;
            if (renderingData.cameraData.cameraType != CameraType.Game) return;

            if (m_Material == null) m_Material = CoreUtils.CreateEngineMaterial(shader);
            if (m_Material == null) return;

            m_Pass.renderPassEvent = passEvent;
            m_Pass.Setup(m_Material, s_Output, RenderingQualityState.Current.ambientOcclusion);
            renderer.EnqueuePass(m_Pass);
        }

        protected override void Dispose(bool disposing)
        {
            CoreUtils.Destroy(m_Material);
            m_Material = null;
        }

        sealed class PerceptionPass : ScriptableRenderPass
        {
            static readonly int s_ParamsA = Shader.PropertyToID("_HB_PerceptionA");
            static readonly int s_ParamsB = Shader.PropertyToID("_HB_PerceptionB");
            static readonly int s_Texel = Shader.PropertyToID("_HB_PerceptionTexel");
            const string HighQuality = "_HB_PERCEPTION_HQ";
            const string LowQuality = "_HB_PERCEPTION_LQ";

            Material m_Material;
            PerceptionOutput m_Output;
            EffectQuality m_Quality;

            public PerceptionPass()
            {
                profilingSampler = new ProfilingSampler("HB Perception");
                // The pass reads and replaces the camera colour; URP must render into an intermediate texture.
                requiresIntermediateTexture = true;
            }

            public void Setup(Material material, in PerceptionOutput output, EffectQuality quality)
            {
                m_Material = material;
                m_Output = output;
                m_Quality = quality;
            }

            public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
            {
                var resources = frameData.Get<UniversalResourceData>();
                if (resources.isActiveTargetBackBuffer) return;
                var source = resources.activeColorTexture;
                if (!source.IsValid()) return;

                var desc = renderGraph.GetTextureDesc(source);
                desc.name = "_HB_PerceptionColor";
                desc.clearBuffer = false;
                desc.depthBufferBits = DepthBits.None;
                var destination = renderGraph.CreateTexture(desc);

                var o = m_Output;
                m_Material.SetVector(s_ParamsA, new Vector4(o.blur, o.doubleVision, o.doubleVisionOffsetX, o.doubleVisionOffsetY));
                m_Material.SetVector(s_ParamsB, new Vector4(o.glitch, o.glitchFlicker, o.glitchSeed, o.glitchDisplacement));
                m_Material.SetVector(s_Texel, new Vector4(1f / desc.width, 1f / desc.height, desc.width, desc.height));
                // Blur taps follow the effect-quality tier (AO tier is the closest "post effect" budget): 5 / 9 / 13.
                CoreUtils.SetKeyword(m_Material, HighQuality, m_Quality == EffectQuality.High);
                CoreUtils.SetKeyword(m_Material, LowQuality, m_Quality <= EffectQuality.Low);

                var parameters = new RenderGraphUtils.BlitMaterialParameters(source, destination, m_Material, 0);
                renderGraph.AddBlitPass(parameters, "HB Perception");
                resources.cameraColor = destination;
            }
        }
    }
}
