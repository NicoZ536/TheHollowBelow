// Signature stubs transcribed from URP / Core RP 17.3 (Unity 6.3) sources, used ONLY for the offline compile check.
// They declare members with the same names, types and accessibility as the real packages; bodies are empty.
#pragma warning disable
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.RenderGraphModule;

namespace UnityEngine.Rendering
{
    public enum GPUResidentDrawerMode : byte { Disabled, InstancedDrawing }
    public class RTHandle { }
    public abstract class ContextItem { public abstract void Reset(); }
    public class ContextContainer { public T Get<T>() where T : ContextItem, new() => null; }
    public class ProfilingSampler { public ProfilingSampler(string name) { } }
    public static class CoreUtils { public static Material CreateEngineMaterial(Shader s) => null; public static void Destroy(UnityEngine.Object o) { } public static void SetKeyword(Material material, string keyword, bool state) { } }
    public class RasterCommandBuffer { public void DrawProcedural(Matrix4x4 matrix, Material material, int shaderPass, MeshTopology topology, int vertexCount, int instanceCount, MaterialPropertyBlock properties) { } }
    public static class Blitter { public static void BlitTexture(RasterCommandBuffer cmd, RTHandle source, Vector4 scaleBias, Material material, int pass) { } }
    public class VolumeComponent : ScriptableObject { public bool active = true; }
    public abstract class VolumeParameter { public bool overrideState; }
    public class VolumeParameter<T> : VolumeParameter { public T value; public virtual void Override(T x) { } }
    public class BoolParameter : VolumeParameter<bool> { }
    public class FloatParameter : VolumeParameter<float> { public FloatParameter() { } public FloatParameter(float value, bool overrideState = false) { } }
    public class MinFloatParameter : VolumeParameter<float> { }
    public class ClampedFloatParameter : VolumeParameter<float> { public ClampedFloatParameter() { } public ClampedFloatParameter(float value, float min, float max, bool overrideState = false) { } }
    public class ClampedIntParameter : VolumeParameter<int> { }
    public class ColorParameter : VolumeParameter<Color> { public ColorParameter() { } public ColorParameter(Color value, bool overrideState = false) { } public ColorParameter(Color value, bool hdr, bool showAlpha, bool showEyeDropper, bool overrideState = false) { } }
    public class Vector4Parameter : VolumeParameter<Vector4> { }
    public sealed class VolumeProfile : ScriptableObject { public T Add<T>(bool overrides = false) where T : VolumeComponent => null; public bool TryGet<T>(out T c) where T : VolumeComponent { c = null; return false; } }
    public class Volume : MonoBehaviour { public bool isGlobal; public float priority; public float weight; public VolumeProfile sharedProfile; }
    public enum DepthBits { None = 0, Depth8 = 8, Depth16 = 16, Depth24 = 24, Depth32 = 32 }
    public class VolumeComponentMenu : Attribute { public VolumeComponentMenu(string menu) { } }
    // Engine attribute (UnityEngine.CoreModule since 2023.3), absent from the 2021 reference assemblies.
    [AttributeUsage(AttributeTargets.Class)] public class SupportedOnRenderPipelineAttribute : Attribute { public SupportedOnRenderPipelineAttribute(params Type[] renderPipeline) { } }
    public sealed class VolumeStack { public T GetComponent<T>() where T : VolumeComponent => null; }
    public sealed class VolumeManager { public static VolumeManager instance => null; public VolumeStack stack { get; set; } }
    public class Vector2Parameter : VolumeParameter<Vector2> { }
}

namespace UnityEngine.Rendering.RenderGraphModule
{
    [Flags] public enum AccessFlags { None = 0, Read = 1, Write = 2, Discard = 4, WriteAll = 6, ReadWrite = 3 }
    public struct TextureHandle { public bool IsValid() => true; public static TextureHandle nullHandle => default; public static implicit operator RTHandle(TextureHandle t) => null; }
    public struct RasterGraphContext { public RasterCommandBuffer cmd; }
    public delegate void BaseRenderFunc<PassData, ContextType>(PassData data, ContextType renderGraphContext) where PassData : class, new();
    public interface IRasterRenderGraphBuilder : IDisposable
    {
        void UseTexture(in TextureHandle input, AccessFlags flags = AccessFlags.Read);
        void UseAllGlobalTextures(bool enable);
        void AllowGlobalStateModification(bool value);
        void SetRenderAttachment(TextureHandle tex, int index, AccessFlags flags = AccessFlags.Write);
        void SetRenderFunc<PassData>(BaseRenderFunc<PassData, RasterGraphContext> renderFunc) where PassData : class, new();
    }
    public interface IBaseRenderGraphBuilder : IDisposable { }
    public struct TextureDesc { public int width; public int height; public string name; public bool clearBuffer; public DepthBits depthBufferBits { get; set; } }
    public class RenderGraph
    {
        public TextureDesc GetTextureDesc(in TextureHandle texture) => default;
        public TextureHandle CreateTexture(in TextureDesc desc) => default;
        public IRasterRenderGraphBuilder AddRasterRenderPass<PassData>(string passName, out PassData passData, ProfilingSampler sampler,
            [System.Runtime.CompilerServices.CallerFilePath] string file = "", [System.Runtime.CompilerServices.CallerLineNumber] int line = 0) where PassData : class, new()
        { passData = null; return null; }
    }
}

namespace UnityEngine.Rendering.RenderGraphModule.Util
{
    public static partial class RenderGraphUtils
    {
        public struct BlitMaterialParameters
        {
            public BlitMaterialParameters(TextureHandle source, TextureHandle destination, Material material, int shaderPass) { }
        }
        public static IBaseRenderGraphBuilder AddBlitPass(this RenderGraph graph, BlitMaterialParameters blitParameters,
            string passName = "Blit Pass Utility w. Material", bool returnBuilder = false,
            [System.Runtime.CompilerServices.CallerFilePath] string file = "", [System.Runtime.CompilerServices.CallerLineNumber] int line = 0) => null;
    }
}

namespace UnityEngine.Rendering.Universal
{
    public enum UpscalingFilterSelection { Auto, Linear, Point, FSR, STP }
    public enum HDRColorBufferPrecision { _32Bits, _64Bits }
    public enum ColorGradingMode { LowDynamicRange, HighDynamicRange }
    public enum LightRenderingMode { Disabled = 0, PerVertex = 2, PerPixel = 1 }
    public enum SoftShadowQuality { UsePipelineSettings, Low, Medium, High }
    public enum CameraRenderType { Base, Overlay }
    public enum AntialiasingMode { None, FastApproximateAntialiasing, SubpixelMorphologicalAntiAliasing, TemporalAntiAliasing }
    public enum AntialiasingQuality { Low, Medium, High }
    public enum TemporalAAQuality { VeryLow = 0, Low, Medium, High, VeryHigh }
    public enum RenderPassEvent { BeforeRendering = 0, BeforeRenderingShadows = 50, AfterRenderingShadows = 100, BeforeRenderingPrePasses = 150, AfterRenderingPrePasses = 200, BeforeRenderingGbuffer = 210, AfterRenderingGbuffer = 220, BeforeRenderingDeferredLights = 230, AfterRenderingDeferredLights = 240, BeforeRenderingOpaques = 250, AfterRenderingOpaques = 300, BeforeRenderingSkybox = 350, AfterRenderingSkybox = 400, BeforeRenderingTransparents = 450, AfterRenderingTransparents = 500, BeforeRenderingPostProcessing = 550, AfterRenderingPostProcessing = 600, AfterRendering = 1000 }
    [Flags] public enum ScriptableRenderPassInput { None = 0, Depth = 1, Normal = 2, Color = 4, Motion = 8 }
    public enum BloomDownscaleMode { Half, Quarter }
    public enum DepthOfFieldMode { Off, Gaussian, Bokeh }
    public enum MotionBlurMode { CameraOnly, CameraAndObjects }
    public enum MotionBlurQuality { Low, Medium, High }
    public enum TonemappingMode { None, Neutral, ACES, Custom }
    public enum FilmGrainLookup { Thin1, Thin2, Medium1, Medium2, Medium3, Medium4, Medium5, Medium6, Large01, Large02, Custom }

    public class UniversalRenderPipelineAsset : RenderPipelineAsset
    {
        public override RenderPipeline CreatePipeline() => null;
        public ReadOnlySpan<ScriptableRendererData> rendererDataList => default;
        public float renderScale { get; set; }
        public UpscalingFilterSelection upscalingFilter { get; set; }
        public bool fsrOverrideSharpness { get; set; }
        public float fsrSharpness { get; set; }
        public int msaaSampleCount { get; set; }
        public bool supportsHDR { get; set; }
        public HDRColorBufferPrecision hdrColorBufferPrecision { get; set; }
        public int colorGradingLutSize { get; set; }
        public int mainLightShadowmapResolution { get; set; }
        public int additionalLightsShadowmapResolution { get; set; }
        public float shadowDistance { get; set; }
        public int shadowCascadeCount { get; set; }
        public float cascade2Split { get; set; }
        public Vector2 cascade3Split { get; set; }
        public Vector3 cascade4Split { get; set; }
        public bool supportsCameraDepthTexture { get; set; }
        public GPUResidentDrawerMode gpuResidentDrawerMode { get; set; }
        public bool gpuResidentDrawerEnableOcclusionCullingInCameras { get; set; }
    }

    public abstract class ScriptableRendererData : ScriptableObject { public List<ScriptableRendererFeature> rendererFeatures => null; }
    public abstract class ScriptableRendererFeature : ScriptableObject, IDisposable
    {
        public bool isActive => true;
        public abstract void Create();
        public abstract void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData);
        public void SetActive(bool active) { }
        public void Dispose() { }
        protected virtual void Dispose(bool disposing) { }
    }
    public abstract class ScriptableRenderPass
    {
        public RenderPassEvent renderPassEvent { get; set; }
        protected internal ProfilingSampler profilingSampler { get; set; }
        public void ConfigureInput(ScriptableRenderPassInput passInput) { }
        public bool requiresIntermediateTexture { get; set; }
        public virtual void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData) { }
    }
    public abstract class ScriptableRenderer { public void EnqueuePass(ScriptableRenderPass pass) { } }
    public struct CameraData { public CameraType cameraType; }
    public struct RenderingData { public CameraData cameraData; }
    public class UniversalResourceData : ContextItem { public TextureHandle cameraDepthTexture => default; public TextureHandle activeColorTexture => default; public TextureHandle cameraColor { get; set; } public bool isActiveTargetBackBuffer => false; public override void Reset() { } }
    public class UniversalCameraData : ContextItem { public Camera camera; public RenderTextureDescriptor cameraTargetDescriptor; public override void Reset() { } }
    public sealed class UniversalRenderer : ScriptableRenderer
    {
        public static TextureHandle CreateRenderGraphTexture(RenderGraph renderGraph, RenderTextureDescriptor desc, string name, bool clear,
            FilterMode filterMode = FilterMode.Point, TextureWrapMode wrapMode = TextureWrapMode.Clamp) => default;
    }
    public static class TemporalAA
    {
        public struct Settings { public TemporalAAQuality quality { get; set; } public float contrastAdaptiveSharpening { get; set; } }
    }
    public class UniversalAdditionalCameraData : MonoBehaviour
    {
        TemporalAA.Settings m_Taa;
        public CameraRenderType renderType { get; set; }
        public bool renderPostProcessing { get; set; }
        public AntialiasingMode antialiasing { get; set; }
        public AntialiasingQuality antialiasingQuality { get; set; }
        public ref TemporalAA.Settings taaSettings => ref m_Taa;
        public void SetRenderer(int index) { }
    }
    public static class CameraExtensions { public static UniversalAdditionalCameraData GetUniversalAdditionalCameraData(this Camera camera) => null; }
    public class UniversalAdditionalLightData : MonoBehaviour { public SoftShadowQuality softShadowQuality { get; set; } }
    public static class LightExtensions { public static UniversalAdditionalLightData GetUniversalAdditionalLightData(this Light light) => null; }
    public class DecalProjector : MonoBehaviour { public float drawDistance { get; set; } }

    public sealed class DownscaleParameter : VolumeParameter<BloomDownscaleMode> { }
    public sealed class DepthOfFieldModeParameter : VolumeParameter<DepthOfFieldMode> { }
    public sealed class MotionBlurModeParameter : VolumeParameter<MotionBlurMode> { }
    public sealed class MotionBlurQualityParameter : VolumeParameter<MotionBlurQuality> { }
    public sealed class Bloom : VolumeComponent { public MinFloatParameter intensity, threshold; public ClampedFloatParameter scatter; public BoolParameter highQualityFiltering; public DownscaleParameter downscale; public ClampedIntParameter maxIterations; }
    public sealed class DepthOfField : VolumeComponent { public DepthOfFieldModeParameter mode; public BoolParameter highQualitySampling; }
    public sealed class MotionBlur : VolumeComponent { public MotionBlurModeParameter mode; public MotionBlurQualityParameter quality; public ClampedFloatParameter intensity; }
    public sealed class FilmGrainLookupParameter : VolumeParameter<FilmGrainLookup> { }
    public sealed class FilmGrain : VolumeComponent { public FilmGrainLookupParameter type; public ClampedFloatParameter intensity; public ClampedFloatParameter response; }
    public sealed class Vignette : VolumeComponent { public ColorParameter color; public Vector2Parameter center; public ClampedFloatParameter intensity, smoothness; public BoolParameter rounded; }
    public sealed class ChromaticAberration : VolumeComponent { public ClampedFloatParameter intensity; }
    public sealed class LensDistortion : VolumeComponent { public ClampedFloatParameter intensity, xMultiplier, yMultiplier, scale; public Vector2Parameter center; }
    public sealed class ColorAdjustments : VolumeComponent { public FloatParameter postExposure; public ClampedFloatParameter contrast; public ColorParameter colorFilter; public ClampedFloatParameter hueShift; public ClampedFloatParameter saturation; }
}
