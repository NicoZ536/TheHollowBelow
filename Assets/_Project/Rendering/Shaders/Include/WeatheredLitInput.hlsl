// THE HOLLOW BELOW – material inputs of HollowBelow/WeatheredLit.
// Packed "mask map" workflow (one texture instead of three): R metallic, G occlusion,
// B weathering/cavity mask (where dirt, rust and moisture collect), A smoothness.
#ifndef HB_WEATHERED_LIT_INPUT_INCLUDED
#define HB_WEATHERED_LIT_INPUT_INCLUDED

// Claim URP's LitInput guard: URP's shared pass files (shadow caster, depth, depth-normals,
// meta) then use the declarations below instead of the stock Lit inputs.
#define UNIVERSAL_LIT_INPUT_INCLUDED

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "Packages/com.unity.render-pipelines.core/ShaderLibrary/CommonMaterial.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/SurfaceInput.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DBuffer.hlsl"
#include "Packages/com.unity.render-pipelines.core/ShaderLibrary/DebugMipmapStreamingMacros.hlsl"

// Identical layout for every pass and variant (SRP Batcher requirement).
CBUFFER_START(UnityPerMaterial)
float4 _BaseMap_ST;
float4 _BaseMap_TexelSize;
float4 _DetailAlbedoMap_ST;   // unused, declared for URP pass-file compatibility
half4 _BaseColor;
half4 _EmissionColor;
half4 _DirtColor;
half4 _RustColor;
half _Cutoff;
half _Smoothness;
half _Metallic;
half _BumpScale;
half _OcclusionStrength;
half _Surface;
half _Weathering;
half _DirtAmount;
half _RustAmount;
half _StreakAmount;
half _Porosity;
half _WetnessResponse;
half _WeatheringScale;
UNITY_TEXTURE_STREAMING_DEBUG_VARS;
CBUFFER_END

#ifdef UNITY_DOTS_INSTANCING_ENABLED
UNITY_DOTS_INSTANCING_START(MaterialPropertyMetadata)
    UNITY_DOTS_INSTANCED_PROP(float4, _BaseColor)
    UNITY_DOTS_INSTANCED_PROP(float4, _EmissionColor)
    UNITY_DOTS_INSTANCED_PROP(float , _Cutoff)
    UNITY_DOTS_INSTANCED_PROP(float , _Smoothness)
    UNITY_DOTS_INSTANCED_PROP(float , _Metallic)
    UNITY_DOTS_INSTANCED_PROP(float , _BumpScale)
    UNITY_DOTS_INSTANCED_PROP(float , _OcclusionStrength)
    UNITY_DOTS_INSTANCED_PROP(float , _Surface)
    UNITY_DOTS_INSTANCED_PROP(float , _Weathering)
UNITY_DOTS_INSTANCING_END(MaterialPropertyMetadata)

static float4 unity_DOTS_Sampled_BaseColor;
static float4 unity_DOTS_Sampled_EmissionColor;
static float  unity_DOTS_Sampled_Cutoff;
static float  unity_DOTS_Sampled_Smoothness;
static float  unity_DOTS_Sampled_Metallic;
static float  unity_DOTS_Sampled_BumpScale;
static float  unity_DOTS_Sampled_OcclusionStrength;
static float  unity_DOTS_Sampled_Surface;
static float  unity_DOTS_Sampled_Weathering;

void SetupDOTSWeatheredLitMaterialPropertyCaches()
{
    unity_DOTS_Sampled_BaseColor         = UNITY_ACCESS_DOTS_INSTANCED_PROP_WITH_DEFAULT(float4, _BaseColor);
    unity_DOTS_Sampled_EmissionColor     = UNITY_ACCESS_DOTS_INSTANCED_PROP_WITH_DEFAULT(float4, _EmissionColor);
    unity_DOTS_Sampled_Cutoff            = UNITY_ACCESS_DOTS_INSTANCED_PROP_WITH_DEFAULT(float , _Cutoff);
    unity_DOTS_Sampled_Smoothness        = UNITY_ACCESS_DOTS_INSTANCED_PROP_WITH_DEFAULT(float , _Smoothness);
    unity_DOTS_Sampled_Metallic          = UNITY_ACCESS_DOTS_INSTANCED_PROP_WITH_DEFAULT(float , _Metallic);
    unity_DOTS_Sampled_BumpScale         = UNITY_ACCESS_DOTS_INSTANCED_PROP_WITH_DEFAULT(float , _BumpScale);
    unity_DOTS_Sampled_OcclusionStrength = UNITY_ACCESS_DOTS_INSTANCED_PROP_WITH_DEFAULT(float , _OcclusionStrength);
    unity_DOTS_Sampled_Surface           = UNITY_ACCESS_DOTS_INSTANCED_PROP_WITH_DEFAULT(float , _Surface);
    unity_DOTS_Sampled_Weathering        = UNITY_ACCESS_DOTS_INSTANCED_PROP_WITH_DEFAULT(float , _Weathering);
}

#undef UNITY_SETUP_DOTS_MATERIAL_PROPERTY_CACHES
#define UNITY_SETUP_DOTS_MATERIAL_PROPERTY_CACHES() SetupDOTSWeatheredLitMaterialPropertyCaches()

#define _BaseColor          unity_DOTS_Sampled_BaseColor
#define _EmissionColor      unity_DOTS_Sampled_EmissionColor
#define _Cutoff             unity_DOTS_Sampled_Cutoff
#define _Smoothness         unity_DOTS_Sampled_Smoothness
#define _Metallic           unity_DOTS_Sampled_Metallic
#define _BumpScale          unity_DOTS_Sampled_BumpScale
#define _OcclusionStrength  unity_DOTS_Sampled_OcclusionStrength
#define _Surface            unity_DOTS_Sampled_Surface
#define _Weathering         unity_DOTS_Sampled_Weathering
#endif

// _BaseMap, _BumpMap and _EmissionMap are declared by SurfaceInput.hlsl.
TEXTURE2D(_MaskMap);            SAMPLER(sampler_MaskMap);
// Declared for URP pass-file compatibility only (detail maps are not used by this shader).
TEXTURE2D(_DetailMask);         SAMPLER(sampler_DetailMask);
TEXTURE2D(_DetailAlbedoMap);    SAMPLER(sampler_DetailAlbedoMap);
TEXTURE2D(_DetailNormalMap);    SAMPLER(sampler_DetailNormalMap);

// Mask map: R metallic, G occlusion, B weathering mask, A smoothness.
half4 SampleMaskMap(float2 uv)
{
#ifdef _MASKMAP
    half4 m = half4(SAMPLE_TEXTURE2D(_MaskMap, sampler_MaskMap, uv));
    return half4(m.r * _Metallic, LerpWhiteTo(m.g, _OcclusionStrength), m.b, m.a * _Smoothness);
#else
    return half4(_Metallic, 1.0, 0.5, _Smoothness);
#endif
}

// Same signature as URP's Lit so the shared meta pass works unchanged.
inline void InitializeStandardLitSurfaceData(float2 uv, out SurfaceData outSurfaceData)
{
    half4 albedoAlpha = SampleAlbedoAlpha(uv, TEXTURE2D_ARGS(_BaseMap, sampler_BaseMap));
    outSurfaceData.alpha = Alpha(albedoAlpha.a, _BaseColor, _Cutoff);
    half4 mask = SampleMaskMap(uv);

    outSurfaceData.albedo = albedoAlpha.rgb * _BaseColor.rgb;
    outSurfaceData.metallic = mask.r;
    outSurfaceData.specular = half3(0.0, 0.0, 0.0);
    outSurfaceData.smoothness = mask.a;
    outSurfaceData.occlusion = mask.g;
    outSurfaceData.normalTS = SampleNormal(uv, TEXTURE2D_ARGS(_BumpMap, sampler_BumpMap), _BumpScale);
    outSurfaceData.emission = SampleEmission(uv, _EmissionColor.rgb, TEXTURE2D_ARGS(_EmissionMap, sampler_EmissionMap));
    outSurfaceData.clearCoatMask = half(0.0);
    outSurfaceData.clearCoatSmoothness = half(0.0);
}

// Weathering mask channel for the forward pass (B of the mask map).
half SampleWeatheringMask(float2 uv)
{
#ifdef _MASKMAP
    return SAMPLE_TEXTURE2D(_MaskMap, sampler_MaskMap, uv).b;
#else
    return half(0.5);
#endif
}

#endif // HB_WEATHERED_LIT_INPUT_INCLUDED
