using System;
using HollowBelow.Rendering.Domain;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace HollowBelow.Rendering
{
    /// <summary>
    /// Low-resolution raymarched volumetric fog for URP 17 (Render Graph).
    ///
    /// Pass 1 raymarches height fog at 1/4 (Low) or 1/2 (Medium/High) resolution, in-scattering
    /// the main light (with its shadow map when available), up to 8 <see cref="VolumetricLight"/>s
    /// (unshadowed, occlusion-faded) and a constant ambient term so darkness keeps depth.
    /// Pass 2 composites with a depth-aware 4-tap upsample using
    /// <c>color × transmittance + inscatter</c> (blend One SrcAlpha), before transparents.
    /// Per-pixel jitter is resolved by TAA/STP; without temporal AA a static pattern is used.
    ///
    /// Quality comes from <see cref="RenderingQualityState"/> (volumetrics Off disables the passes).
    /// </summary>
    public sealed class VolumetricFogFeature : ScriptableRendererFeature
    {
        public const int MaxLights = 8;

        [Serializable]
        public sealed class FogSettings
        {
            public Shader shader;
            public RenderPassEvent passEvent = RenderPassEvent.AfterRenderingSkybox;

            [Tooltip("Fog is integrated up to this distance (m).")]
            [Min(1f)] public float maxDistance = 40f;
            [Tooltip("Extinction coefficient at base height (1/m).")]
            [Range(0f, 0.5f)] public float density = 0.035f;
            [Tooltip("World height where the fog density equals 'density'.")]
            public float baseHeight = 0f;
            [Tooltip("Exponential height falloff (1/m). 0 = uniform fog.")]
            [Range(0f, 2f)] public float heightFalloff = 0.12f;
            [Tooltip("Henyey-Greenstein anisotropy: >0 scatters forward (bright beams when looking toward a light).")]
            [Range(-0.9f, 0.9f)] public float anisotropy = 0.55f;
            [Tooltip("Scattering albedo of the medium (dust/moisture tint).")]
            public Color albedo = new Color(0.82f, 0.86f, 0.9f);
            [Tooltip("Constant in-scattered ambient (HDR). Keeps dark rooms spatially readable instead of black.")]
            [ColorUsage(false, true)] public Color ambient = new Color(0.012f, 0.014f, 0.018f);
            [Range(0f, 4f)] public float mainLightStrength = 1f;
            [Range(0f, 4f)] public float additionalLightStrength = 1f;
            [Tooltip("Animated 3D noise for drifting dust/moisture (High quality only).")]
            public bool noise = true;
            [Range(0f, 1f)] public float noiseStrength = 0.45f;
            public float noiseScale = 0.35f;
            public Vector3 windVelocity = new Vector3(0.05f, 0.02f, 0.03f);

            /// <summary>Copies <paramref name="source"/>, then applies the overridden parameters of <paramref name="volume"/>.</summary>
            internal void CopyFrom(FogSettings source, HollowBelowFog volume)
            {
                shader = source.shader;
                passEvent = source.passEvent;
                maxDistance = source.maxDistance;
                density = source.density;
                baseHeight = source.baseHeight;
                heightFalloff = source.heightFalloff;
                anisotropy = source.anisotropy;
                albedo = source.albedo;
                ambient = source.ambient;
                mainLightStrength = source.mainLightStrength;
                additionalLightStrength = source.additionalLightStrength;
                noise = source.noise;
                noiseStrength = source.noiseStrength;
                noiseScale = source.noiseScale;
                windVelocity = source.windVelocity;
                if (volume == null) return;
                if (volume.density.overrideState) density = volume.density.value;
                if (volume.baseHeight.overrideState) baseHeight = volume.baseHeight.value;
                if (volume.heightFalloff.overrideState) heightFalloff = volume.heightFalloff.value;
                if (volume.anisotropy.overrideState) anisotropy = volume.anisotropy.value;
                if (volume.albedo.overrideState) albedo = volume.albedo.value;
                if (volume.ambient.overrideState) ambient = volume.ambient.value;
            }
        }

        public FogSettings settings = new FogSettings();

        /// <summary>Feature settings with the overrides of the current camera's <see cref="HollowBelowFog"/> volume applied.</summary>
        readonly FogSettings m_Effective = new FogSettings();

        Material m_Material;
        FogPass m_Pass;

        public override void Create()
        {
            m_Pass = new FogPass { renderPassEvent = settings.passEvent };
        }

        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
        {
            var quality = RenderingQualityState.Current.volumetrics;
            if (quality == EffectQuality.Off || settings.shader == null) return;
            var type = renderingData.cameraData.cameraType;
            if (type == CameraType.Preview || type == CameraType.Reflection) return;

            m_Effective.CopyFrom(settings, VolumeManager.instance.stack.GetComponent<HollowBelowFog>());
            if (m_Effective.density <= 0f) return; // fog-free area (e.g. Quiet Rooms): no passes, no cost

            if (m_Material == null) m_Material = CoreUtils.CreateEngineMaterial(settings.shader);
            if (m_Material == null) return;

            m_Pass.renderPassEvent = settings.passEvent;
            m_Pass.Setup(m_Material, m_Effective, quality);
            renderer.EnqueuePass(m_Pass);
        }

        protected override void Dispose(bool disposing)
        {
            CoreUtils.Destroy(m_Material);
            m_Material = null;
        }

        sealed class FogPass : ScriptableRenderPass
        {
            static readonly int s_FogParams = Shader.PropertyToID("_HB_FogParams");
            static readonly int s_FogParams2 = Shader.PropertyToID("_HB_FogParams2");
            static readonly int s_FogAlbedo = Shader.PropertyToID("_HB_FogAlbedo");
            static readonly int s_FogAmbient = Shader.PropertyToID("_HB_FogAmbient");
            static readonly int s_FogNoise = Shader.PropertyToID("_HB_FogNoise");
            static readonly int s_FogWind = Shader.PropertyToID("_HB_FogWind");
            static readonly int s_LightCount = Shader.PropertyToID("_HB_VolLightCount");
            static readonly int s_LightPos = Shader.PropertyToID("_HB_VolLightPos");
            static readonly int s_LightDir = Shader.PropertyToID("_HB_VolLightDir");
            static readonly int s_LightColor = Shader.PropertyToID("_HB_VolLightColor");
            static readonly int s_TexelParams = Shader.PropertyToID("_HB_FogTexelParams");

            readonly Vector4[] m_Pos = new Vector4[MaxLights];
            readonly Vector4[] m_Dir = new Vector4[MaxLights];
            readonly Vector4[] m_Color = new Vector4[MaxLights];
            readonly MaterialPropertyBlock m_Props = new MaterialPropertyBlock();
            Material m_Material;
            FogSettings m_Settings;
            EffectQuality m_Quality;

            class RaymarchData
            {
                public Material material;
                public MaterialPropertyBlock props;
            }

            class CompositeData
            {
                public Material material;
                public TextureHandle fog;
            }

            public FogPass()
            {
                profilingSampler = new ProfilingSampler("HB Volumetric Fog");
                ConfigureInput(ScriptableRenderPassInput.Depth);
            }

            public void Setup(Material material, FogSettings settings, EffectQuality quality)
            {
                m_Material = material;
                m_Settings = settings;
                m_Quality = quality;
            }

            public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
            {
                var resources = frameData.Get<UniversalResourceData>();
                var cameraData = frameData.Get<UniversalCameraData>();
                if (!resources.cameraDepthTexture.IsValid() || !resources.activeColorTexture.IsValid()) return;

                int downsample = m_Quality == EffectQuality.Low ? 4 : 2;
                int steps = m_Quality == EffectQuality.Low ? 12 : m_Quality == EffectQuality.Medium ? 16 : 24;
                int maxLights = m_Quality == EffectQuality.Low ? 4 : m_Quality == EffectQuality.Medium ? 6 : MaxLights;
                bool temporal = cameraData.IsTemporalAAEnabledSafe();

                var desc = cameraData.cameraTargetDescriptor;
                desc.width = Mathf.Max(1, desc.width / downsample);
                desc.height = Mathf.Max(1, desc.height / downsample);
                desc.depthBufferBits = 0;
                desc.depthStencilFormat = GraphicsFormat.None;
                desc.msaaSamples = 1;
                desc.graphicsFormat = GraphicsFormat.R16G16B16A16_SFloat;
                var fog = UniversalRenderer.CreateRenderGraphTexture(renderGraph, desc, "_HB_VolumetricFog", false, FilterMode.Bilinear);

                FillProperties(cameraData.camera, steps, maxLights, temporal, desc.width, desc.height);

                using (var builder = renderGraph.AddRasterRenderPass<RaymarchData>("HB Volumetric Fog Raymarch", out var data, profilingSampler))
                {
                    data.material = m_Material;
                    data.props = m_Props;
                    builder.UseTexture(resources.cameraDepthTexture, AccessFlags.Read);
                    builder.UseAllGlobalTextures(true); // main-light shadow map
                    builder.SetRenderAttachment(fog, 0, AccessFlags.Write);
                    builder.SetRenderFunc((RaymarchData d, RasterGraphContext ctx) =>
                    {
                        ctx.cmd.DrawProcedural(Matrix4x4.identity, d.material, 0, MeshTopology.Triangles, 3, 1, d.props);
                    });
                }

                using (var builder = renderGraph.AddRasterRenderPass<CompositeData>("HB Volumetric Fog Composite", out var data, profilingSampler))
                {
                    data.material = m_Material;
                    data.fog = fog;
                    builder.UseTexture(fog, AccessFlags.Read);
                    builder.UseTexture(resources.cameraDepthTexture, AccessFlags.Read);
                    builder.SetRenderAttachment(resources.activeColorTexture, 0, AccessFlags.ReadWrite);
                    builder.SetRenderFunc((CompositeData d, RasterGraphContext ctx) =>
                    {
                        Blitter.BlitTexture(ctx.cmd, d.fog, new Vector4(1f, 1f, 0f, 0f), d.material, 1);
                    });
                }
            }

            void FillProperties(Camera camera, int steps, int maxLights, bool temporal, int width, int height)
            {
                var s = m_Settings;
                bool noise = s.noise && m_Quality == EffectQuality.High;
                int frame = temporal ? Time.frameCount & 63 : 0;
                m_Props.SetVector(s_FogParams, new Vector4(s.density, s.baseHeight, s.heightFalloff, s.maxDistance));
                m_Props.SetVector(s_FogParams2, new Vector4(steps, s.anisotropy, s.mainLightStrength, frame));
                m_Props.SetVector(s_FogAlbedo, s.albedo.linear);
                m_Props.SetVector(s_FogAmbient, s.ambient);
                m_Props.SetVector(s_FogNoise, new Vector4(noise ? s.noiseStrength : 0f, s.noiseScale, Time.time, 0f));
                m_Props.SetVector(s_FogWind, s.windVelocity);
                m_Props.SetVector(s_TexelParams, new Vector4(1f / width, 1f / height, width, height));

                int count = 0;
                Vector3 camPos = camera.transform.position;
                float maxDistance = s.maxDistance;
                var hero = RenderingQualityState.HeroLight;
                // Hero light first, then the remaining lights in registration order (the light budget already culls far lights).
                // No GetComponent: the hero's VolumetricLight is found in the registry.
                var all = VolumetricLight.s_All;
                if (hero != null && hero.isActiveAndEnabled)
                {
                    for (int i = 0; i < all.Count; i++)
                    {
                        if (all[i].Light == hero && all[i].isActiveAndEnabled)
                        {
                            AddLight(all[i], ref count, s);
                            break;
                        }
                    }
                }
                for (int i = 0; i < all.Count && count < maxLights; i++)
                {
                    var vl = all[i];
                    var l = vl.Light;
                    if (l == null || l == hero || !l.isActiveAndEnabled || l.intensity <= 0f || vl.Visibility <= 0.001f) continue;
                    if (l.type != LightType.Spot && l.type != LightType.Point) continue;
                    if (Vector3.Distance(camPos, l.transform.position) - l.range > maxDistance) continue;
                    AddLight(vl, ref count, s);
                }
                for (int i = count; i < MaxLights; i++)
                {
                    m_Pos[i] = Vector4.zero;
                    m_Dir[i] = Vector4.zero;
                    m_Color[i] = Vector4.zero;
                }
                m_Props.SetFloat(s_LightCount, count);
                m_Props.SetVectorArray(s_LightPos, m_Pos);
                m_Props.SetVectorArray(s_LightDir, m_Dir);
                m_Props.SetVectorArray(s_LightColor, m_Color);
            }

            void AddLight(VolumetricLight vl, ref int count, FogSettings s)
            {
                var l = vl.Light;
                float range = Mathf.Max(0.1f, l.range * vl.rangeFraction);
                Vector3 p = l.transform.position;
                Vector3 d = l.transform.forward;
                float spotScale = 0f, spotOffset = 1f; // point light: attenuation factor 1
                if (l.type == LightType.Spot)
                {
                    float cosOuter = Mathf.Cos(Mathf.Deg2Rad * l.spotAngle * 0.5f);
                    float cosInner = Mathf.Cos(Mathf.Deg2Rad * Mathf.Max(0.1f, l.innerSpotAngle) * 0.5f);
                    float inv = 1f / Mathf.Max(cosInner - cosOuter, 0.001f);
                    spotScale = inv;
                    spotOffset = -cosOuter * inv;
                }
                Color c = l.color.linear * l.intensity * vl.intensityMultiplier * vl.Visibility * s.additionalLightStrength;
                if (l.useColorTemperature) c *= Mathf.CorrelatedColorTemperatureToRGB(l.colorTemperature);
                m_Pos[count] = new Vector4(p.x, p.y, p.z, 1f / (range * range));
                m_Dir[count] = new Vector4(d.x, d.y, d.z, spotScale);
                m_Color[count] = new Vector4(c.r, c.g, c.b, spotOffset);
                count++;
            }
        }
    }

    static class CameraDataExtensions
    {
        /// <summary>
        /// Approximation of URP's internal IsTemporalAAEnabled (not public): TAA requested on a
        /// base camera without MSAA. Only used to decide whether noise may vary per frame.
        /// </summary>
        public static bool IsTemporalAAEnabledSafe(this UniversalCameraData cameraData)
        {
            var add = cameraData.camera.GetUniversalAdditionalCameraData();
            return add != null && add.antialiasing == AntialiasingMode.TemporalAntiAliasing && cameraData.cameraTargetDescriptor.msaaSamples == 1;
        }
    }
}
