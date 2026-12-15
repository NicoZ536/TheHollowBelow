// THE HOLLOW BELOW – low-resolution raymarched volumetric fog (used by VolumetricFogFeature).
// Pass 0: raymarch into a 1/2 or 1/4 resolution RGBA16F target (rgb = in-scatter, a = transmittance).
// Pass 1: depth-aware upsample + composite (Blend One SrcAlpha: color * T + inscatter).
Shader "Hidden/HollowBelow/VolumetricFog"
{
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" }
        ZWrite Off ZTest Always Cull Off

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

        float4 _HB_FogParams;      // x density, y base height, z height falloff, w max distance
        float4 _HB_FogParams2;     // x steps, y anisotropy g, z main light strength, w frame index (0 = static jitter)
        float4 _HB_FogAlbedo;      // rgb scattering albedo
        float4 _HB_FogAmbient;     // rgb ambient in-scatter radiance
        float4 _HB_FogNoise;       // x strength, y scale, z time
        float4 _HB_FogWind;        // xyz wind velocity (m/s)
        float4 _HB_FogTexelParams; // xy 1/size of the fog target, zw size

        #define HB_MAX_VOL_LIGHTS 8
        float  _HB_VolLightCount;
        float4 _HB_VolLightPos[HB_MAX_VOL_LIGHTS];   // xyz position, w 1/range^2
        float4 _HB_VolLightDir[HB_MAX_VOL_LIGHTS];   // xyz spot direction, w spot scale
        float4 _HB_VolLightColor[HB_MAX_VOL_LIGHTS]; // rgb radiance, w spot offset
        ENDHLSL

        // ------------------------------------------------------------------ 0: raymarch
        Pass
        {
            Name "HB Volumetric Fog Raymarch"

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex VertFullscreen
            #pragma fragment FragRaymarch
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/RealtimeLights.hlsl"

            struct FullscreenVaryings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
            };

            FullscreenVaryings VertFullscreen(uint vertexID : SV_VertexID)
            {
                FullscreenVaryings o;
                o.positionCS = GetFullScreenTriangleVertexPosition(vertexID);
                o.uv = GetFullScreenTriangleTexCoord(vertexID);
                return o;
            }

            // Henyey-Greenstein phase function (normalised over the sphere).
            float PhaseHG(float cosTheta, float g)
            {
                float g2 = g * g;
                float denom = 1.0 + g2 - 2.0 * g * cosTheta;
                return (1.0 - g2) / (4.0 * PI * denom * sqrt(denom));
            }

            float Hash31(float3 p)
            {
                p = frac(p * 0.1031);
                p += dot(p, p.yzx + 33.33);
                return frac((p.x + p.y) * p.z);
            }

            float ValueNoise3D(float3 p)
            {
                float3 i = floor(p);
                float3 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                float n000 = Hash31(i);
                float n100 = Hash31(i + float3(1, 0, 0));
                float n010 = Hash31(i + float3(0, 1, 0));
                float n110 = Hash31(i + float3(1, 1, 0));
                float n001 = Hash31(i + float3(0, 0, 1));
                float n101 = Hash31(i + float3(1, 0, 1));
                float n011 = Hash31(i + float3(0, 1, 1));
                float n111 = Hash31(i + float3(1, 1, 1));
                return lerp(lerp(lerp(n000, n100, f.x), lerp(n010, n110, f.x), f.y),
                            lerp(lerp(n001, n101, f.x), lerp(n011, n111, f.x), f.y), f.z);
            }

            float Density(float3 positionWS)
            {
                float height = max(0.0, positionWS.y - _HB_FogParams.y);
                float d = _HB_FogParams.x * exp(-height * _HB_FogParams.z);
                if (_HB_FogNoise.x > 0.0)
                {
                    float n = ValueNoise3D(positionWS * _HB_FogNoise.y - _HB_FogWind.xyz * _HB_FogNoise.z);
                    d *= lerp(1.0, n * 2.0, _HB_FogNoise.x);
                }
                return d;
            }

            float3 InScatteredLight(float3 positionWS, float3 viewDir)
            {
                float g = _HB_FogParams2.y;
                float3 radiance = _HB_FogAmbient.rgb; // isotropic ambient keeps darkness spatially readable

                // Main light (with its realtime shadow when the pipeline provides one).
                Light mainLight = GetMainLight();
                float shadow = 1.0;
                #if defined(_MAIN_LIGHT_SHADOWS) || defined(_MAIN_LIGHT_SHADOWS_CASCADE)
                    shadow = MainLightRealtimeShadow(TransformWorldToShadowCoord(positionWS));
                #endif
                radiance += mainLight.color * (shadow * _HB_FogParams2.z * PhaseHG(dot(viewDir, mainLight.direction), g));

                // Registered volumetric spot / point lights (unshadowed, occlusion-faded on the CPU).
                int count = (int)_HB_VolLightCount;
                [loop] for (int i = 0; i < count; i++)
                {
                    float3 toLight = _HB_VolLightPos[i].xyz - positionWS;
                    float d2 = max(dot(toLight, toLight), 1e-4);
                    float3 l = toLight * rsqrt(d2);
                    // URP-style smooth range window: (1 - (d²/r²)²)²
                    float factor = d2 * _HB_VolLightPos[i].w;
                    float smoothWindow = saturate(1.0 - factor * factor);
                    float attenuation = smoothWindow * smoothWindow / d2;
                    float spot = saturate(dot(_HB_VolLightDir[i].xyz, -l) * _HB_VolLightDir[i].w + _HB_VolLightColor[i].w);
                    attenuation *= spot * spot;
                    radiance += _HB_VolLightColor[i].rgb * (attenuation * PhaseHG(dot(viewDir, l), g));
                }
                return radiance;
            }

            float4 FragRaymarch(FullscreenVaryings input) : SV_Target
            {
                float2 uv = input.uv;
                float deviceDepth = SampleSceneDepth(uv);
                float3 cameraPos = GetCameraPositionWS();

                #if UNITY_REVERSED_Z
                    bool isFar = deviceDepth <= 1e-6;
                #else
                    bool isFar = deviceDepth >= 1.0 - 1e-6;
                    deviceDepth = lerp(UNITY_NEAR_CLIP_VALUE, 1, deviceDepth);
                #endif
                float3 positionWS = ComputeWorldSpacePosition(uv, deviceDepth, UNITY_MATRIX_I_VP);
                float3 ray = positionWS - cameraPos;
                float sceneDistance = length(ray);
                float3 viewDir = ray / max(sceneDistance, 1e-4);
                float maxDistance = _HB_FogParams.w;
                float rayLength = isFar ? maxDistance : min(sceneDistance, maxDistance);

                int steps = (int)_HB_FogParams2.x;
                float stepLength = rayLength / steps;
                float2 pixel = input.positionCS.xy + _HB_FogParams2.w * 5.588238;
                float jitter = InterleavedGradientNoise(pixel, 0);

                float transmittance = 1.0;
                float3 inscatter = 0.0;
                float3 albedo = _HB_FogAlbedo.rgb;
                [loop] for (int i = 0; i < steps; i++)
                {
                    float t = (i + jitter) * stepLength;
                    float3 p = cameraPos + viewDir * t;
                    float extinction = Density(p);
                    if (extinction <= 1e-6) continue;
                    float stepTransmittance = exp(-extinction * stepLength);
                    float3 scattered = InScatteredLight(p, viewDir) * (extinction * albedo);
                    // Energy-conserving analytic integration over the step (Hillaire 2015).
                    inscatter += transmittance * (scattered - scattered * stepTransmittance) / extinction;
                    transmittance *= stepTransmittance;
                    if (transmittance < 0.01) break;
                }
                return float4(inscatter, transmittance);
            }
            ENDHLSL
        }

        // ------------------------------------------------------------------ 1: upsample + composite
        Pass
        {
            Name "HB Volumetric Fog Composite"
            Blend One SrcAlpha

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment FragComposite

            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

            float4 FragComposite(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float2 uv = input.texcoord;
                float centerDepth = LinearEyeDepth(SampleSceneDepth(uv), _ZBufferParams);

                float2 size = _HB_FogTexelParams.zw;
                float2 texel = _HB_FogTexelParams.xy;
                float2 pos = uv * size - 0.5;
                float2 basePos = floor(pos);
                float2 f = pos - basePos;

                float4 sum = 0.0;
                float weightSum = 0.0;
                [unroll] for (int j = 0; j < 4; j++)
                {
                    float2 offset = float2(j & 1, j >> 1);
                    float2 tapUV = (basePos + offset + 0.5) * texel;
                    float bilinear = (offset.x > 0.5 ? f.x : 1.0 - f.x) * (offset.y > 0.5 ? f.y : 1.0 - f.y);
                    float tapDepth = LinearEyeDepth(SampleSceneDepth(tapUV), _ZBufferParams);
                    float depthWeight = 1.0 / (1e-3 + abs(tapDepth - centerDepth) / max(centerDepth, 1e-3));
                    float w = bilinear * depthWeight + 1e-5;
                    sum += SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_PointClamp, tapUV, 0) * w;
                    weightSum += w;
                }
                float4 fog = sum / weightSum;
                return float4(fog.rgb, saturate(fog.a));
            }
            ENDHLSL
        }
    }
    Fallback Off
}
