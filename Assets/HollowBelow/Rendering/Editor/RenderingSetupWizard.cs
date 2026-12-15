using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace HollowBelow.Rendering.Editor
{
    /// <summary>
    /// One-click, idempotent project setup for the Hollow Below rendering stack:
    /// URP asset + four renderer variants (SSAO High/Medium/Low/Off), renderer features,
    /// the unified visual profile (default volume), the runtime RenderingConfig, shared
    /// materials and the relevant Player Settings. Shows every change and asks before applying.
    ///
    /// Internal URP settings (SSAO, decals, soft shadows, resolution tiers) are written through
    /// SerializedObject with field names verified against URP 17.3.
    /// </summary>
    public static class RenderingSetupWizard
    {
        public const string Root = "Assets/HollowBelow/Rendering";
        public const string Generated = Root + "/Generated";
        public const string ResourcesDir = Root + "/Resources";
        const string PostProcessDataPath = "Packages/com.unity.render-pipelines.universal/Runtime/Data/PostProcessData.asset";

        static readonly string[] s_RendererNames = { "HB_Renderer_AOHigh", "HB_Renderer_AOMedium", "HB_Renderer_AOLow", "HB_Renderer_AOOff" };

        [MenuItem("Tools/Hollow Below/Rendering/Setup Project Rendering", priority = 0)]
        public static void Run()
        {
            var plan = new StringBuilder();
            plan.AppendLine("This will create or update (existing assets are updated in place):");
            plan.AppendLine("• " + Generated + "/HB_URP.asset + 4 renderer variants (Forward+, depth priming off)");
            plan.AppendLine("  – SSAO High / Medium / Low / Off, decals, contact shadows, volumetric fog");
            plan.AppendLine("• " + Generated + "/HB_VisualProfile.asset (default volume: ACES, grading, bloom, grain, vignette)");
            plan.AppendLine("• " + ResourcesDir + "/HollowBelowRenderingConfig.asset");
            plan.AppendLine("• Shared materials and the weathering noise texture");
            plan.AppendLine("• Graphics Settings: default render pipeline = HB_URP");
            plan.AppendLine("• Quality Settings: render pipeline of every quality level = HB_URP");
            plan.AppendLine("• Player Settings: Linear colour space, Metal on macOS, D3D12→D3D11 on Windows, Frame Timing Stats on");
            if (!EditorUtility.DisplayDialog("Hollow Below – Rendering Setup", plan.ToString(), "Apply", "Cancel"))
                return;

            EnsureFolder(Generated);
            EnsureFolder(ResourcesDir);

            var renderers = new UniversalRendererData[s_RendererNames.Length];
            for (int i = 0; i < renderers.Length; i++)
                renderers[i] = CreateOrUpdateRenderer(s_RendererNames[i], i);

            var visualProfile = CreateOrUpdateVisualProfile();
            var asset = CreateOrUpdatePipelineAsset(renderers, visualProfile);
            var materials = CreateSharedMaterials();
            var noise = CreateNoiseTexture();
            var config = CreateOrUpdateConfig(asset, materials, noise);

            GraphicsSettings.defaultRenderPipeline = asset;
            int current = QualitySettings.GetQualityLevel();
            for (int i = 0; i < QualitySettings.names.Length; i++)
            {
                QualitySettings.SetQualityLevel(i, false);
                QualitySettings.renderPipeline = asset;
            }
            QualitySettings.SetQualityLevel(current, false);

            ConfigurePlayerSettings();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Selection.activeObject = config;
            Debug.Log("[HollowBelow.Rendering] Setup complete. Remaining manual steps are listed in Docs/Rendering/SETUP.md.");
        }

        // ------------------------------------------------------------------ renderers

        static UniversalRendererData CreateOrUpdateRenderer(string name, int aoSlot)
        {
            string path = Generated + "/" + name + ".asset";
            var data = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(path);
            if (data == null)
            {
                data = ScriptableObject.CreateInstance<UniversalRendererData>();
                data.postProcessData = AssetDatabase.LoadAssetAtPath<PostProcessData>(PostProcessDataPath);
                AssetDatabase.CreateAsset(data, path);
            }
            data.renderingMode = RenderingMode.ForwardPlus;
            // Contact shadows read _CameraDepthTexture during the opaque pass: no depth priming.
            data.depthPrimingMode = DepthPrimingMode.Disabled;
            if (data.postProcessData == null)
                data.postProcessData = AssetDatabase.LoadAssetAtPath<PostProcessData>(PostProcessDataPath);

            // aoSlot: 0 High, 1 Medium, 2 Low, 3 Off
            if (aoSlot < 3)
            {
                var ssao = GetOrAddFeature<ScreenSpaceAmbientOcclusion>(data, "SSAO");
                var so = new SerializedObject(ssao);
                // Enum indices (URP 17): Samples High=0 Medium=1 Low=2; BlurQuality High=0 Medium=1 Low=2; Source Depth=0 DepthNormals=1.
                SetInt(so, "m_Settings.Samples", aoSlot);
                SetInt(so, "m_Settings.BlurQuality", aoSlot);
                SetBool(so, "m_Settings.Downsample", aoSlot == 2);
                SetInt(so, "m_Settings.Source", 1);
                SetInt(so, "m_Settings.NormalSamples", aoSlot == 0 ? 2 : aoSlot == 1 ? 1 : 0);
                SetBool(so, "m_Settings.AfterOpaque", false);
                SetInt(so, "m_Settings.AOMethod", 0); // blue noise
                so.ApplyModifiedPropertiesWithoutUndo();
            }
            else
            {
                RemoveFeature<ScreenSpaceAmbientOcclusion>(data);
            }

            var decals = GetOrAddFeature<DecalRendererFeature>(data, "Decals");
            var dso = new SerializedObject(decals);
            // technique: Automatic=0, DBuffer=1, ScreenSpace=2. DBuffer only on the High variant (desktop GPUs);
            // screen-space decals are the tile-GPU-friendly path used on Apple Silicon / MacBook Neo.
            SetInt(dso, "m_Settings.technique", aoSlot == 0 ? 1 : 2);
            SetFloat(dso, "m_Settings.maxDrawDistance", 60f);
            SetInt(dso, "m_Settings.dBufferSettings.surfaceData", 2);       // AlbedoNormalMAOS
            SetInt(dso, "m_Settings.screenSpaceSettings.normalBlend", aoSlot <= 1 ? 1 : 0);
            dso.ApplyModifiedPropertiesWithoutUndo();

            GetOrAddFeature<ContactShadowsFeature>(data, "HB Contact Shadows");
            var fog = GetOrAddFeature<VolumetricFogFeature>(data, "HB Volumetric Fog");
            if (fog.settings.shader == null) fog.settings.shader = Shader.Find("Hidden/HollowBelow/VolumetricFog");
            EditorUtility.SetDirty(fog);

            UpdateFeatureMap(data);
            EditorUtility.SetDirty(data);
            return data;
        }

        static T GetOrAddFeature<T>(ScriptableRendererData data, string name) where T : ScriptableRendererFeature
        {
            foreach (var f in data.rendererFeatures)
                if (f is T existing) return existing;
            var feature = ScriptableObject.CreateInstance<T>();
            feature.name = name;
            AssetDatabase.AddObjectToAsset(feature, data);
            data.rendererFeatures.Add(feature);
            feature.Create();
            return feature;
        }

        static void RemoveFeature<T>(ScriptableRendererData data) where T : ScriptableRendererFeature
        {
            for (int i = data.rendererFeatures.Count - 1; i >= 0; i--)
            {
                if (data.rendererFeatures[i] is T f)
                {
                    data.rendererFeatures.RemoveAt(i);
                    Object.DestroyImmediate(f, true);
                }
            }
        }

        /// <summary>Mirrors ScriptableRendererData.UpdateMap (internal): stores each feature's local file id.</summary>
        static void UpdateFeatureMap(ScriptableRendererData data)
        {
            AssetDatabase.SaveAssets();
            var so = new SerializedObject(data);
            var map = so.FindProperty("m_RendererFeatureMap");
            if (map == null) return;
            map.arraySize = data.rendererFeatures.Count;
            for (int i = 0; i < data.rendererFeatures.Count; i++)
            {
                var f = data.rendererFeatures[i];
                long localId = 0;
                if (f != null) AssetDatabase.TryGetGUIDAndLocalFileIdentifier(f, out string _, out localId);
                map.GetArrayElementAtIndex(i).longValue = localId;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        // ------------------------------------------------------------------ pipeline asset

        static UniversalRenderPipelineAsset CreateOrUpdatePipelineAsset(UniversalRendererData[] renderers, VolumeProfile visualProfile)
        {
            string path = Generated + "/HB_URP.asset";
            var asset = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(path);
            if (asset == null)
            {
                asset = UniversalRenderPipelineAsset.Create(renderers[0]);
                AssetDatabase.CreateAsset(asset, path);
            }

            var so = new SerializedObject(asset);
            var list = so.FindProperty("m_RendererDataList");
            list.arraySize = renderers.Length;
            for (int i = 0; i < renderers.Length; i++)
                list.GetArrayElementAtIndex(i).objectReferenceValue = renderers[i];
            SetInt(so, "m_DefaultRendererIndex", 1);
            SetBool(so, "m_MainLightShadowsSupported", true);
            SetBool(so, "m_AdditionalLightShadowsSupported", true);
            SetBool(so, "m_SoftShadowsSupported", true);
            SetBool(so, "m_ReflectionProbeBlending", true);
            SetBool(so, "m_ReflectionProbeBoxProjection", true);
            SetBool(so, "m_EnableLODCrossFade", true);
            SetBool(so, "m_SupportsLightCookies", true);
            SetInt(so, "m_AdditionalLightsShadowResolutionTierLow", 256);
            SetInt(so, "m_AdditionalLightsShadowResolutionTierMedium", 512);
            SetInt(so, "m_AdditionalLightsShadowResolutionTierHigh", 1024);
            so.ApplyModifiedPropertiesWithoutUndo();

            // Public API for the rest; these are the "Medium" defaults – the runtime overrides them per profile.
            asset.supportsHDR = true;
            asset.hdrColorBufferPrecision = HDRColorBufferPrecision._32Bits;
            asset.msaaSampleCount = 1;
            asset.renderScale = 1f;
            asset.upscalingFilter = UpscalingFilterSelection.STP;
            asset.supportsCameraDepthTexture = true;
            asset.supportsCameraOpaqueTexture = false;
            // Main/additional light rendering modes stay at URP's default (Per Pixel); their setters are internal.
            asset.mainLightShadowmapResolution = 2048;
            asset.additionalLightsShadowmapResolution = 2048;
            asset.shadowDistance = 40f;
            asset.shadowCascadeCount = 2;
            asset.useSRPBatcher = true;
            asset.supportsDynamicBatching = false;
            asset.colorGradingMode = ColorGradingMode.HighDynamicRange;
            asset.colorGradingLutSize = 32;
            asset.gpuResidentDrawerMode = GPUResidentDrawerMode.InstancedDrawing;
            asset.volumeProfile = visualProfile;
            EditorUtility.SetDirty(asset);
            return asset;
        }

        // ------------------------------------------------------------------ visual profile

        /// <summary>
        /// The game's single, unified look (Docs/Rendering/VISUAL_STYLE_GUIDE.md): filmic ACES,
        /// slightly desaturated and cool shadows with warm practical highlights, restrained bloom,
        /// fine film grain and a soft vignette. Levels add local volumes on top; they should adjust,
        /// not replace, this baseline.
        /// </summary>
        static VolumeProfile CreateOrUpdateVisualProfile()
        {
            string path = Generated + "/HB_VisualProfile.asset";
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
            if (profile == null)
            {
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(profile, path);
            }

            var tonemapping = GetOrAdd<Tonemapping>(profile);
            tonemapping.mode.Override(TonemappingMode.ACES);

            var color = GetOrAdd<ColorAdjustments>(profile);
            color.postExposure.Override(0.35f);
            color.contrast.Override(10f);
            color.saturation.Override(-14f);
            color.colorFilter.Override(new Color(0.97f, 0.99f, 1f));

            var smh = GetOrAdd<ShadowsMidtonesHighlights>(profile);
            smh.shadows.Override(new Vector4(0.96f, 1f, 1.05f, 0f));      // cool, slightly lifted shadows
            smh.highlights.Override(new Vector4(1.04f, 1.01f, 0.96f, 0f)); // warm practicals

            var wb = GetOrAdd<WhiteBalance>(profile);
            wb.temperature.Override(-4f);

            var bloom = GetOrAdd<Bloom>(profile);
            bloom.intensity.Override(0.55f);
            bloom.threshold.Override(1.05f);
            bloom.scatter.Override(0.65f);

            var vignette = GetOrAdd<Vignette>(profile);
            vignette.intensity.Override(0.26f);
            vignette.smoothness.Override(0.45f);

            var grain = GetOrAdd<FilmGrain>(profile);
            grain.type.Override(FilmGrainLookup.Thin2);
            grain.intensity.Override(0.16f);
            grain.response.Override(0.8f);

            var motion = GetOrAdd<MotionBlur>(profile);
            motion.mode.Override(MotionBlurMode.CameraOnly);
            motion.intensity.Override(0.3f); // only visible when the player enables motion blur

            var dof = GetOrAdd<DepthOfField>(profile);
            dof.mode.Override(DepthOfFieldMode.Off); // cinematics enable Gaussian/Bokeh locally

            EditorUtility.SetDirty(profile);
            return profile;
        }

        static T GetOrAdd<T>(VolumeProfile profile) where T : VolumeComponent
        {
            if (profile.TryGet(out T existing)) return existing;
            var c = profile.Add<T>(false);
            c.name = typeof(T).Name;
            AssetDatabase.AddObjectToAsset(c, profile);
            return c;
        }

        // ------------------------------------------------------------------ materials / textures / config

        static Material[] CreateSharedMaterials()
        {
            var result = new List<Material>();
            result.Add(CreateMaterial("HB_VolumetricBeam", "HollowBelow/VolumetricBeam", null));
            result.Add(CreateMaterial("HB_BenchmarkParticle", "Hidden/HollowBelow/BenchmarkParticle", null));
            // Variant keep-alive materials: runtime-created WeatheredLit materials use these keyword sets,
            // which would otherwise be stripped from builds (shader_feature).
            result.Add(CreateMaterial("HB_WeatheredLit_NormalMask", WeatheredLitMaterial.ShaderName, new[] { "_NORMALMAP", "_MASKMAP" }));
            result.Add(CreateMaterial("HB_WeatheredLit_NormalMaskEmission", WeatheredLitMaterial.ShaderName, new[] { "_NORMALMAP", "_MASKMAP", "_EMISSION" }));
            result.RemoveAll(m => m == null);
            return result.ToArray();
        }

        static Material CreateMaterial(string name, string shaderName, string[] keywords)
        {
            var shader = Shader.Find(shaderName);
            if (shader == null)
            {
                Debug.LogWarning("[HollowBelow.Rendering] Shader not found: " + shaderName);
                return null;
            }
            string path = Generated + "/" + name + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(shader);
                AssetDatabase.CreateAsset(m, path);
            }
            m.shader = shader;
            m.enableInstancing = true;
            if (keywords != null) foreach (var k in keywords) m.EnableKeyword(k);
            EditorUtility.SetDirty(m);
            return m;
        }

        static Texture2D CreateNoiseTexture()
        {
            string path = Generated + "/HB_WeatheringNoise.asset";
            var existing = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (existing != null) return existing;
            var tex = Object.Instantiate(WeatheringController.FallbackNoise());
            tex.name = "HB_WeatheringNoise";
            tex.hideFlags = HideFlags.None;
            AssetDatabase.CreateAsset(tex, path);
            return tex;
        }

        static RenderingConfig CreateOrUpdateConfig(UniversalRenderPipelineAsset asset, Material[] materials, Texture2D noise)
        {
            string path = ResourcesDir + "/" + RenderingConfig.ResourceName + ".asset";
            var config = AssetDatabase.LoadAssetAtPath<RenderingConfig>(path);
            if (config == null)
            {
                config = ScriptableObject.CreateInstance<RenderingConfig>();
                AssetDatabase.CreateAsset(config, path);
            }
            config.pipelineTemplate = asset;
            config.rendererIndexByAmbientOcclusion = new[] { 0, 1, 2, 3 };
            config.weatheringNoiseMap = noise;
            foreach (var m in materials)
                if (m != null && m.shader != null && m.shader.name == "HollowBelow/VolumetricBeam") config.volumetricBeamMaterial = m;
            config.shaderVariantKeepAlive = materials;
            EditorUtility.SetDirty(config);
            return config;
        }

        // ------------------------------------------------------------------ player settings

        static void ConfigurePlayerSettings()
        {
            PlayerSettings.colorSpace = ColorSpace.Linear;
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.StandaloneOSX, false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.StandaloneOSX, new[] { GraphicsDeviceType.Metal });
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.StandaloneWindows64, false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.StandaloneWindows64, new[] { GraphicsDeviceType.Direct3D12, GraphicsDeviceType.Direct3D11 });
            // Required for CPU/GPU timings used by the adaptive controller and the benchmark.
            PlayerSettings.enableFrameTimingStats = true;
        }

        // ------------------------------------------------------------------ helpers

        static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }

        static void SetInt(SerializedObject so, string path, int value)
        {
            var p = so.FindProperty(path);
            if (p == null) { Debug.LogWarning("[HollowBelow.Rendering] Property not found (URP version mismatch?): " + so.targetObject.GetType().Name + "." + path); return; }
            if (p.propertyType == SerializedPropertyType.Enum) p.enumValueIndex = value;
            else p.intValue = value;
        }

        static void SetBool(SerializedObject so, string path, bool value)
        {
            var p = so.FindProperty(path);
            if (p == null) { Debug.LogWarning("[HollowBelow.Rendering] Property not found (URP version mismatch?): " + so.targetObject.GetType().Name + "." + path); return; }
            p.boolValue = value;
        }

        static void SetFloat(SerializedObject so, string path, float value)
        {
            var p = so.FindProperty(path);
            if (p == null) { Debug.LogWarning("[HollowBelow.Rendering] Property not found (URP version mismatch?): " + so.targetObject.GetType().Name + "." + path); return; }
            p.floatValue = value;
        }
    }
}
