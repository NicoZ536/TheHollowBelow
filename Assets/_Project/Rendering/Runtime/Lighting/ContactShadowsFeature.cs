using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace HollowBelow.Rendering
{
    /// <summary>
    /// Screen-space contact shadows for the main light and the hero light (flashlight).
    ///
    /// The shadow term itself is evaluated in the HollowBelow/WeatheredLit shader (see
    /// HBContactShadows.hlsl): a short ray toward the light is marched against
    /// <c>_CameraDepthTexture</c>. This feature
    /// <list type="number">
    /// <item>forces a depth prepass (a pass with Depth input before opaques) so the depth texture
    /// is valid while opaques are drawn – URP's opaque pass reads all global textures;</item>
    /// <item>publishes the global keyword and parameters each frame.</item>
    /// </list>
    /// Requirement: Depth Priming must be disabled on the renderer (setup wizard does this).
    /// Materials using the stock URP Lit shader are unaffected.
    /// </summary>
    public sealed class ContactShadowsFeature : ScriptableRendererFeature
    {
        public static readonly string KeywordName = "_HB_CONTACT_SHADOWS";

        [Tooltip("Ray length in metres.")]
        [Range(0.05f, 1f)] public float length = 0.25f;
        [Tooltip("Assumed thickness of depth-buffer surfaces in metres (avoids shadows from distant occluders).")]
        [Range(0.01f, 0.5f)] public float thickness = 0.08f;
        [Range(0f, 1f)] public float intensity = 0.85f;

        static readonly int s_Params = Shader.PropertyToID("_HB_ContactShadowParams");
        static readonly int s_HeroLight = Shader.PropertyToID("_HB_HeroLightPositionWS");
        GlobalKeyword m_Keyword;
        DepthRequestPass m_Pass;

        public override void Create()
        {
            m_Keyword = GlobalKeyword.Create(KeywordName);
            m_Pass = new DepthRequestPass();
        }

        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
        {
            var s = RenderingQualityState.Current;
            var type = renderingData.cameraData.cameraType;
            bool enabled = s.contactShadows && (type == CameraType.Game || type == CameraType.SceneView);
            Shader.SetKeyword(m_Keyword, enabled);
            if (!enabled) return;

            Shader.SetGlobalVector(s_Params, new Vector4(s.contactShadowSteps, length, thickness, intensity));
            var hero = RenderingQualityState.HeroLight;
            bool heroActive = hero != null && hero.isActiveAndEnabled && hero.type != LightType.Directional;
            Vector3 p = heroActive ? hero.transform.position : Vector3.zero;
            Shader.SetGlobalVector(s_HeroLight, new Vector4(p.x, p.y, p.z, heroActive ? 1f : 0f));
            renderer.EnqueuePass(m_Pass);
        }

        protected override void Dispose(bool disposing)
        {
            Shader.SetKeyword(m_Keyword, false);
        }

        /// <summary>Records nothing; its only purpose is to make URP schedule a depth prepass.</summary>
        sealed class DepthRequestPass : ScriptableRenderPass
        {
            public DepthRequestPass()
            {
                renderPassEvent = RenderPassEvent.BeforeRenderingOpaques;
                ConfigureInput(ScriptableRenderPassInput.Depth);
            }

            public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
            {
            }
        }
    }
}
