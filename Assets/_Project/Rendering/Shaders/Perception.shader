// THE HOLLOW BELOW – full-screen perception pass (used by PerceptionFeature, driven by PerceptionEffectMixer).
// One pass, executed only while blur, double vision or glitch is active:
//   Concussion    – separable-looking 2-ring disc blur (5/9/13 taps by quality) + offset ghost image
//   RealityGlitch – horizontal block displacement, RGB split, subtle luminance flicker (0 with reduce flashing)
// Vignette, chromatic aberration, lens distortion and the flashback grade are URP volume overrides (no extra pass).
Shader "Hidden/HollowBelow/Perception"
{
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" }
        ZWrite Off ZTest Always Cull Off Blend Off

        Pass
        {
            Name "HB Perception"

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment FragPerception
            #pragma multi_compile_local_fragment _ _HB_PERCEPTION_HQ _HB_PERCEPTION_LQ

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

            float4 _HB_PerceptionA;     // x blur 0..1, y double vision opacity, zw ghost offset (UV)
            float4 _HB_PerceptionB;     // x glitch 0..1, y flicker 0..1, z seed, w displacement allowed (0/1)
            float4 _HB_PerceptionTexel; // xy 1/size, zw size of the source

            float Hash11(float p)
            {
                p = frac(p * 0.1031);
                p *= p + 33.33;
                p *= p + p;
                return frac(p);
            }

            half3 SampleColor(float2 uv)
            {
                return SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_LinearClamp, uv, 0).rgb;
            }

            half3 Blurred(float2 uv, float radiusPx)
            {
                // Golden-angle disc taps; radius scales with the blur amount and the vertical resolution
                // so the look is resolution independent (dynamic resolution keeps the same blur size).
                #if defined(_HB_PERCEPTION_HQ)
                    const int taps = 13;
                #elif defined(_HB_PERCEPTION_LQ)
                    const int taps = 5;
                #else
                    const int taps = 9;
                #endif
                half3 sum = SampleColor(uv);
                float2 texel = _HB_PerceptionTexel.xy * radiusPx;
                [unroll]
                for (int i = 1; i < taps; i++)
                {
                    float r = sqrt((float)i / (float)(taps - 1));
                    float a = i * 2.39996323;
                    sum += SampleColor(uv + float2(cos(a), sin(a)) * r * texel);
                }
                return sum / taps;
            }

            half4 FragPerception(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float2 uv = input.texcoord;

                float blur = _HB_PerceptionA.x;
                float ghost = _HB_PerceptionA.y;
                float2 ghostOffset = _HB_PerceptionA.zw;
                float glitch = _HB_PerceptionB.x;
                float flicker = _HB_PerceptionB.y;
                float seed = _HB_PerceptionB.z;
                float displace = _HB_PerceptionB.w;

                // --- glitch: horizontal bands shift sideways; a band is active with probability ~glitch.
                float2 uvG = uv;
                float split = 0.0;
                if (glitch > 0.001)
                {
                    float band = floor(uv.y * 24.0);
                    float h = Hash11(band * 13.17 + seed);
                    float active = step(1.0 - glitch * 0.6, h);
                    uvG.x += (Hash11(band + seed * 1.7) - 0.5) * 0.08 * glitch * active * displace;
                    split = (0.002 + 0.006 * active) * glitch;
                }

                // --- base colour (blurred for concussion; radius up to 1.2 % of the screen height).
                half3 color;
                if (blur > 0.001)
                    color = Blurred(uvG, blur * 0.012 * _HB_PerceptionTexel.w);
                else
                    color = SampleColor(uvG);

                // --- RGB split (glitch): red and blue sampled with opposite offsets.
                if (split > 0.0)
                {
                    color.r = SampleColor(uvG + float2(split, 0.0)).r;
                    color.b = SampleColor(uvG - float2(split, 0.0)).b;
                }

                // --- double vision: blend an offset copy (one tap, never brighter than the scene).
                if (ghost > 0.001)
                {
                    half3 g = SampleColor(uvG + ghostOffset);
                    color = lerp(color, g, ghost * 0.5);
                }

                // --- flicker: at most -8 % luminance (darkening only), never a bright flash.
                color *= 1.0 - 0.08 * flicker;
                return half4(color, 1.0);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
