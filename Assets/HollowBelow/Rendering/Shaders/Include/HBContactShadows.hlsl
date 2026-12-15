// THE HOLLOW BELOW – screen-space contact shadows (see ContactShadowsFeature.cs).
// Marches a short ray toward the light against _CameraDepthTexture to recover the small-scale
// shadows that shadow maps lose to resolution and bias (feet on the floor, objects on shelves,
// fingers of grime in corners).
#ifndef HB_CONTACT_SHADOWS_INCLUDED
#define HB_CONTACT_SHADOWS_INCLUDED

#if defined(_HB_CONTACT_SHADOWS)
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

float4 _HB_ContactShadowParams;  // x steps, y ray length (m), z thickness (m), w intensity
float4 _HB_HeroLightPositionWS;  // xyz position, w 1 = active

// Returns 1 (lit) .. 1-intensity (fully occluded).
half HB_ContactShadow(float3 positionWS, half3 normalWS, half3 lightDirWS, float2 pixelCoord)
{
    int steps = (int)_HB_ContactShadowParams.x;
    float3 start = positionWS + normalWS * 0.015;
    float3 end = start + lightDirWS * _HB_ContactShadowParams.y;
    float4 startCS = TransformWorldToHClip(start);
    float4 endCS = TransformWorldToHClip(end);
    float jitter = InterleavedGradientNoise(pixelCoord, 0);

    half occluded = 0.0;
    [loop] for (int i = 1; i <= steps; i++)
    {
        float t = (i - jitter) / steps;
        float4 pCS = lerp(startCS, endCS, t);
        if (pCS.w <= 0.0) break;
        float4 screen = ComputeScreenPos(pCS);
        float2 uv = screen.xy / screen.w;
        if (any(uv < 0.0) || any(uv > 1.0)) break;
        float sceneDepth = LinearEyeDepth(SampleSceneDepth(uv), _ZBufferParams);
        float delta = pCS.w - sceneDepth; // > 0: the ray point is behind the depth buffer surface
        if (delta > 0.02 * t + 0.002 && delta < _HB_ContactShadowParams.z)
        {
            occluded = 1.0;
            break;
        }
    }
    return 1.0 - occluded * _HB_ContactShadowParams.w;
}
#endif

#endif // HB_CONTACT_SHADOWS_INCLUDED
