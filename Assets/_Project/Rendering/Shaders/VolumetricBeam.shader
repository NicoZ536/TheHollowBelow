// THE HOLLOW BELOW – volumetric-looking light shaft for spot lights (VolumetricBeam component).
// Additive cone with soft depth intersection, view-angle falloff, axial attenuation and drifting dust.
Shader "HollowBelow/VolumetricBeam"
{
    Properties
    {
        [HDR] _BeamColor ("Beam Color (set by component)", Color) = (1, 0.95, 0.85, 1)
        _EdgeSoftness ("Edge Softness", Range(0.5, 8)) = 2.5
        _SoftDepthDistance ("Soft Intersection (m)", Range(0.01, 2)) = 0.35
        _CameraFadeDistance ("Camera Fade (m)", Range(0.01, 3)) = 0.6
        _DustStrength ("Dust Strength", Range(0, 1)) = 0.35
        _DustScale ("Dust Scale", Range(0.1, 10)) = 2.2
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+10" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Pass
        {
            Name "Beam"
            Tags { "LightMode" = "UniversalForward" }
            Blend One One
            ZWrite Off
            ZTest LEqual
            Cull Off

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BeamColor;
                float4 _BeamParams; // x beam length (m)
                half _EdgeSoftness;
                half _SoftDepthDistance;
                half _CameraFadeDistance;
                half _DustStrength;
                half _DustScale;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 uv         : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
                float  axial      : TEXCOORD2;
                float4 screenPos  : TEXCOORD3;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes input)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                VertexPositionInputs p = GetVertexPositionInputs(input.positionOS.xyz);
                o.positionCS = p.positionCS;
                o.positionWS = p.positionWS;
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                o.axial = input.uv.y;
                o.screenPos = ComputeScreenPos(p.positionCS);
                return o;
            }

            float Hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float Noise2D(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(Hash21(i), Hash21(i + float2(1, 0)), f.x),
                            lerp(Hash21(i + float2(0, 1)), Hash21(i + float2(1, 1)), f.x), f.y);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                float3 viewDir = normalize(GetCameraPositionWS() - input.positionWS);
                float3 n = normalize(input.normalWS);
                // Faces seen edge-on carry little "thickness": fade them for a soft volume silhouette.
                half edge = pow(saturate(abs(dot(n, viewDir))), _EdgeSoftness);

                // Inverse-square-like axial falloff; fade in right at the lens to hide the apex.
                float axial = saturate(input.axial);
                half axialFade = (1.0 - axial) * (1.0 - axial) * smoothstep(0.0, 0.04, axial);

                // Soft intersection with opaque geometry.
                float2 screenUV = input.screenPos.xy / input.screenPos.w;
                float sceneEye = LinearEyeDepth(SampleSceneDepth(screenUV), _ZBufferParams);
                float fragEye = LinearEyeDepth(input.positionCS.z, _ZBufferParams);
                half soft = saturate((sceneEye - fragEye) / _SoftDepthDistance);
                half cameraFade = saturate((fragEye - _ProjectionParams.y) / _CameraFadeDistance);

                // Slowly drifting dust breaks up the uniform cone.
                float2 dustUV = input.positionWS.xz * _DustScale + input.positionWS.y * 0.37 + _Time.y * float2(0.03, 0.05);
                half dust = lerp(1.0, Noise2D(dustUV) * 1.6, _DustStrength);

                half intensity = edge * axialFade * soft * cameraFade * dust;
                return half4(_BeamColor.rgb * intensity, 0);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
