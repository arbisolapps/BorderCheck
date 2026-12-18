// Volumetric-looking headlight beam for a cone mesh (open cone along +Z, uv.y 0 at the lamp, 1 at the far end).
// Additive, no depth write, both faces. Three fades keep it reading as lit air rather than a solid cone:
//  - edge: faces seen edge-on (the cone's silhouette) fade out, so the outline is soft from any angle;
//  - length: bright at the lamp, gone by the far end;
//  - ground: fades out just above the road, so there is no hard line where the cone meets it.
// No fog or lighting: the beam is light itself, and its own length fade does the work of distance.
Shader "BorderCheck/HeadlightBeam"
{
    Properties
    {
        [HDR] _Color ("Colour", Color) = (1, 0.88, 0.68, 1)
        _Intensity ("Intensity", Range(0, 1)) = 0.14
        _EdgeSoftness ("Edge softness (higher = softer outline)", Range(0.5, 4)) = 1.6
        _LengthFalloff ("Length falloff power", Range(0.5, 4)) = 1.8
        _GroundFade ("Fade-out height above the road, m", Range(0.05, 1)) = 0.35
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Blend One One
        ZWrite Off
        Cull Off

        Pass
        {
            Name "HeadlightBeam"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half _Intensity;
                half _EdgeSoftness;
                half _LengthFalloff;
                half _GroundFade;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float along : TEXCOORD2;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.along = input.uv.y;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 view = GetWorldSpaceNormalizeViewDir(input.positionWS);
                half facing = abs(dot(normalize(input.normalWS), view));
                half edge = pow(saturate(facing), _EdgeSoftness);
                half lengthFade = pow(saturate(1.0 - input.along), _LengthFalloff);
                half ground = saturate(input.positionWS.y / _GroundFade);
                half a = edge * lengthFade * ground * _Intensity;
                return half4(_Color.rgb * a, 0);
            }
            ENDHLSL
        }
    }
}
