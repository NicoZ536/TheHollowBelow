using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using HollowBelow.Rendering.Domain;

namespace HollowBelow.Rendering.Editor
{
    /// <summary>
    /// R-01 generator (idempotent): one URP pipeline template per built-in profile (per-light shadow tiers per
    /// PERFORMANCE_REQUIREMENTS §4), four shared renderer variants (SSAO High/Medium/Low/Off) with decals, contact shadows
    /// and volumetric fog, the unified visual profile (default volume), the runtime RenderingConfig, shared materials, the
    /// default pipeline (GraphicsSettings) and the quality-level assignment (QualitySettings). Shows every change first.
    /// Player Settings belong to lead-architecture (ProjectSettingsGuard) and are not touched.
    ///
    /// Internal URP settings (SSAO, decals, soft shadows, shadow tiers) are written through SerializedObject with field
    /// names verified against URP 17.3; a missing field is reported as a warning (URP version mismatch).
    /// </summary>
    public static class RenderingSetupWizard
    {
        public const string Root = "Assets/_Project/Rendering";
        public const string Generated = Root + "/Data/Generated";
        public const string ResourcesDir = Root + "/Data/Resources";
        const string PostProcessDataPath = "Packages/com.unity.render-pipelines.universal/Runtime/Data/PostProcessData.asset";

        static readonly string[] s_RendererNames = { "HB_Renderer_AOHigh", "HB_Renderer_AOMedium", "HB_Renderer_AOLow", "HB_Renderer_AOOff" };

        [MenuItem("Hollow Below/Rendering/Generate Pipeline Assets", priority = 0)]
        public static void Run()
        {
            var plan = new StringBuilder();
            plan.AppendLine("This will create or update (existing assets are updated in place):");
            plan.AppendLine("• " + Generated + "/HB_URP_<Profile>.asset for MacBookNeoOptimized, Low, Medium, High, Ultra");
            plan.AppendLine("• 4 shared renderer variants (Forward+, depth priming off): SSAO High / Medium / Low / Off,");
            plan.AppendLine("  decals, contact shadows, volumetric fog");
            plan.AppendLine("• " + Generated + "/HB_VisualProfile.asset (default volume: ACES, grading, bloom, grain, vignette)");
            plan.AppendLine("• " + ResourcesDir + "/HollowBelowRenderingConfig.asset");
            plan.AppendLine("• Shared materials and the weathering noise texture");
            plan.AppendLine("• GraphicsSettings: default render pipeline = HB_URP_Medium");
            plan.AppendLine("• QualitySettings: levels named Low/Medium/High/Ultra get their template");
            plan.AppendLine();
            plan.AppendLine("Not touched (lead-owned Player Settings): enable 'Frame Timing Stats' – see issue/ProjectSettingsGuard.");
            if (!EditorUtility.DisplayDialog("Hollow Below – Generate Pipeline Assets", plan.ToString(), "Apply", "Cancel"))
                return;
            Generate();
        }

        /// <summary>Non-interactive entry point (batch mode / tests).</summary>
        public static void Generate()
        {

            EnsureFolder(Generated);
            EnsureFolder(ResourcesDir);

            // 0–3: quality renderers (SSAO High/Medium/Low/Off, Forward+). 4–5: R-02 evaluation renderers with identical
            // features (SSAO Medium) in Forward+ and Deferred+ – selected only by the render-path evaluation.
            var renderers = new UniversalRendererData[s_RendererNames.Length + 2];
            for (int i = 0; i < s_RendererNames.Length; i++)
                renderers[i] = CreateOrUpdateRenderer(s_RendererNames[i], i, RenderingMode.ForwardPlus);
            renderers[4] = CreateOrUpdateRenderer("HB_Renderer_EvalForwardPlus", 1, RenderingMode.ForwardPlus);
            renderers[5] = CreateOrUpdateRenderer("HB_Renderer_EvalDeferredPlus", 1, RenderingMode.DeferredPlus);

            var visualProfile = CreateOrUpdateVisualProfile();
            var templates = new UniversalRenderPipelineAsset[5];
            foreach (var id in BuiltInProfiles.All)
                templates[(int)id] = CreateOrUpdatePipelineAsset(id, BuiltInProfiles.Create(id), renderers, visualProfile);
            var materials = CreateSharedMaterials();
            var noise = CreateNoiseTexture();
            var config = CreateOrUpdateConfig(templates, materials, noise);

            var medium = templates[(int)GraphicsProfileId.Medium];
            GraphicsSettings.defaultRenderPipeline = medium;
            AssignQualityLevels(templates);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Selection.activeObject = config;
            Debug.Log("[HollowBelow.Rendering] Pipeline assets generated. Remaining manual steps: docs/systems/rendering.md (Setup).");
        }

        /// <summary>Quality levels named like a tier get that tier's template; other levels are left alone.</summary>
        static void AssignQualityLevels(UniversalRenderPipelineAsset[] templates)
        {
            int current = QualitySettings.GetQualityLevel();
            string[] names = QualitySettings.names;
            for (int i = 0; i < names.Length; i++)
            {
                UniversalRenderPipelineAsset t = null;
                switch (names[i])
                {
                    case "Low": t = templates[(int)GraphicsProfileId.Low]; break;
                    case "Medium": t = templates[(int)GraphicsProfileId.Medium]; break;
                    case "High": t = templates[(int)GraphicsProfileId.High]; break;
                    case "Ultra": t = templates[(int)GraphicsProfileId.Ultra]; break;
                }
                if (t == null) continue;
                QualitySettings.SetQualityLevel(i, false);
                QualitySettings.renderPipeline = t;
            }
            QualitySettings.SetQualityLevel(current, false);
        }

        // ------------------------------------------------------------------ renderers

        static UniversalRendererData CreateOrUpdateRenderer(string name, int aoSlot, RenderingMode mode)
        {
            string path = Generated + "/" + name + ".asset";
            var data = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(path);
            if (data == null)
            {
                data = ScriptableObject.CreateInstance<UniversalRendererData>();
                data.postProcessData = AssetDatabase.LoadAssetAtPath<PostProcessData>(PostProcessDataPath);
                AssetDatabase.CreateAsset(data, path);
            }
            data.renderingMode = mode;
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
            var perception = GetOrAddFeature<PerceptionFeature>(data, "HB Perception");
            if (perception.shader == null) perception.shader = Shader.Find(PerceptionFeature.ShaderName);
            EditorUtility.SetDirty(perception);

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

        static UniversalRenderPipelineAsset CreateOrUpdatePipelineAsset(GraphicsProfileId id, GraphicsSettingsData p,
            UniversalRendererData[] renderers, VolumeProfile visualProfile)
        {
            string path = Generated + "/HB_URP_" + id + ".asset";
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
            SetInt(so, "m_DefaultRendererIndex", 3 - (int)p.ambientOcclusion);
            SetBool(so, "m_MainLightShadowsSupported", true);
            SetBool(so, "m_AdditionalLightShadowsSupported", true);
            SetBool(so, "m_SoftShadowsSupported", true);
            SetBool(so, "m_ReflectionProbeBlending", true);
            SetBool(so, "m_ReflectionProbeBoxProjection", true);
            SetBool(so, "m_EnableLODCrossFade", true);
            SetBool(so, "m_SupportsLightCookies", true);
            // Per-light shadow tiers (setters are internal in URP 17): High = flashlight (hero), Medium = other shadow lights.
            SetInt(so, "m_AdditionalLightsShadowResolutionTierHigh", p.heroShadowResolution);
            SetInt(so, "m_AdditionalLightsShadowResolutionTierMedium", p.additionalLightShadowResolution);
            SetInt(so, "m_AdditionalLightsShadowResolutionTierLow", Mathf.Max(256, p.additionalLightShadowResolution / 2));
            so.ApplyModifiedPropertiesWithoutUndo();

            // Public API: the profile's values as editor defaults (the runtime re-applies them anyway).
            asset.supportsHDR = p.hdr;
            asset.hdrColorBufferPrecision = p.hdr64Bit ? HDRColorBufferPrecision._64Bits : HDRColorBufferPrecision._32Bits;
            asset.msaaSampleCount = p.msaaSamples;
            asset.renderScale = p.renderScale;
            asset.upscalingFilter = p.upscaler == UpscalerMode.Stp ? UpscalingFilterSelection.STP
                                  : p.upscaler == UpscalerMode.Fsr1 ? UpscalingFilterSelection.FSR : UpscalingFilterSelection.Linear;
            asset.supportsCameraDepthTexture = true;
            asset.supportsCameraOpaqueTexture = false;
            // Main/additional light rendering modes stay at URP's default (Per Pixel); their setters are internal.
            asset.mainLightShadowmapResolution = p.mainLightShadowResolution;
            asset.additionalLightsShadowmapResolution = p.additionalShadowAtlasResolution;
            asset.shadowDistance = p.shadowDistance;
            asset.shadowCascadeCount = p.shadowCascades;
            asset.useSRPBatcher = true;
            asset.supportsDynamicBatching = false;
            asset.colorGradingMode = ColorGradingMode.HighDynamicRange;
            asset.colorGradingLutSize = p.colorGradingLutSize;
            asset.gpuResidentDrawerMode = p.gpuResidentDrawer ? GPUResidentDrawerMode.InstancedDrawing : GPUResidentDrawerMode.Disabled;
            asset.gpuResidentDrawerEnableOcclusionCullingInCameras = p.gpuOcclusionCulling;
            asset.volumeProfile = visualProfile;
            EditorUtility.SetDirty(asset);
            return asset;
        }

        // ------------------------------------------------------------------ visual profile

        /// <summary>
        /// The game's single, unified look (docs/systems/rendering.md, "Visual profile"): filmic ACES,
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
            result.Add(CreateMaterial("HB_CalibrationParticle", "Hidden/HollowBelow/BenchmarkParticle", null));
            // Variant keep-alive materials: runtime-created WeatheredLit materials (calibration scene) use these keyword sets,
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

        static RenderingConfig CreateOrUpdateConfig(UniversalRenderPipelineAsset[] templates, Material[] materials, Texture2D noise)
        {
            string path = ResourcesDir + "/" + RenderingConfig.ResourceName + ".asset";
            var config = AssetDatabase.LoadAssetAtPath<RenderingConfig>(path);
            if (config == null)
            {
                config = ScriptableObject.CreateInstance<RenderingConfig>();
                AssetDatabase.CreateAsset(config, path);
            }
            config.pipelineTemplates = templates;
            config.pipelineTemplate = templates[(int)GraphicsProfileId.Medium];
            config.rendererIndexByAmbientOcclusion = new[] { 0, 1, 2, 3 };
            config.evaluationRendererForwardPlus = 4;
            config.evaluationRendererDeferredPlus = 5;
            config.weatheringNoiseMap = noise;
            foreach (var m in materials)
                if (m != null && m.shader != null && m.shader.name == "HollowBelow/VolumetricBeam") config.volumetricBeamMaterial = m;
            config.shaderVariantKeepAlive = materials;
            EditorUtility.SetDirty(config);
            return config;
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
