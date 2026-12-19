// Distant rain: a tall open cylinder kept round the camera, textured with two layers of streaks scrolling down at
// different speeds and scales. Additive, no depth write, so buildings closer than the cylinder hide it and the rain
// reads as depth beyond them. One draw, about one layer of fill: far cheaper than big particle sheets.
// Tint and strength come from WeatherController (the tint follows the mood's fog, so night rain is dim, not white).
// The wind (_Wind.xz: horizontal metres a drop drifts per metre it falls) skews the streaks along the cylinder, so
// the distant rain slants and drifts the same way as the near drops.
Shader "BorderCheck/RainSheet"
{
    Properties
    {
        _BaseMap ("Streak sheet", 2D) = "black" {}
        _Color ("Tint", Color) = (0.6, 0.65, 0.7, 1)
        _Intensity ("Intensity", Range(0, 1)) = 0
        _Speed ("Fall speed, sheet heights per second", Float) = 1.6
        _Wind ("Wind drift per metre of fall (xz)", Vector) = (0, 0, 0, 0)
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Blend SrcAlpha One
        ZWrite Off
        Cull Off

        Pass
        {
            Name "RainSheet"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _Color;
                half _Intensity;
                float _Speed;
                float4 _Wind;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                // Skew the texture round the cylinder by how far a drop drifts while falling to this height: uv.x runs
                // 0 to 6 round a circumference of 2 pi R, uv.y 0 to 1 up a height of H.
                float radius = length(float3(UNITY_MATRIX_M._m00, UNITY_MATRIX_M._m10, UNITY_MATRIX_M._m20));
                float height = length(float3(UNITY_MATRIX_M._m01, UNITY_MATRIX_M._m11, UNITY_MATRIX_M._m21));
                float2 tangent = normalize(float2(-input.positionOS.z, input.positionOS.x));
                float drift = dot(_Wind.xz, tangent) * input.uv.y * height;
                output.uv = float2(input.uv.x + drift * 6.0 / (6.2831853 * radius), input.uv.y);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float t = _Time.y * _Speed;
                // Two layers: a near-looking coarse one and a finer, faster, fainter one, offset so they never line up.
                half a1 = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, float2(input.uv.x * 2.0, input.uv.y * 2.4 + t)).a;
                half a2 = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, float2(input.uv.x * 3.3 + 0.37, input.uv.y * 3.6 + t * 1.45)).a;
                // Fade in from the ground and out towards the top, so the cylinder has no visible rims.
                half fade = smoothstep(0.0, 0.18, input.uv.y) * (1.0 - smoothstep(0.6, 1.0, input.uv.y));
                half a = (a1 + a2 * 0.6) * fade * _Intensity;
                return half4(_Color.rgb, saturate(a));
            }
            ENDHLSL
        }
    }
}
