// Near rain streaks that catch light: for ParticleSystemRenderer stretched billboards. The stock particle Unlit shader
// ignores lights, so rain never showed in headlight beams or under floodlights. This one adds the extra lights (lamps,
// car headlight spots) to a dim ambient streak colour, so drops glow where a light reaches them and stay faint elsewhere.
// Additive, no depth write, both faces. Lighting is per vertex: a streak is a thin quad, so four light loops per drop
// cost far less than a per-pixel loop and look identical at this size.
//  - No N.L: a raindrop is a translucent streak that scatters light in every direction, not a surface with a normal.
//  - Forward scatter: drops look brighter when you look towards the light through them (phase term), as real rain does.
//  - Spot cone and distance falloff come from URP's own light data; shadows are skipped (drops are everywhere, and the
//    cost of a shadow lookup per vertex buys nothing visible).
//  - Fog fades the colour towards black (not the fog colour), because the blend is additive: far rain just disappears.
// The light loop follows URP's own VertexLighting (Lighting.hlsl): fixed per-object lights in Forward, or the clustered
// iterator when _CLUSTER_LIGHT_LOOP is on. The clustered loop needs a screen position, which we take from the vertex.
Shader "BorderCheck/RainLit"
{
    Properties
    {
        _BaseMap ("Streak (alpha = shape)", 2D) = "white" {}
        _BaseColor ("Colour", Color) = (0.68, 0.74, 0.84, 0.2)
        _AmbientScale ("Ambient scale", Range(0, 2)) = 1
        _LightGain ("Light gain", Range(0, 8)) = 1.5
        _ForwardScatter ("Forward scatter", Range(0, 8)) = 2
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Blend SrcAlpha One
        ZWrite Off
        Cull Off

        Pass
        {
            Name "RainLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            // Plain multi_compile (not _fragment): the lights are summed in the vertex stage, which must see the keywords.
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile _ _LIGHT_FALLOFF_QUADRATIC
            // Fog keywords, the way URP's own particle shaders pull them in (multi_compile_fog or the dynamic branch).
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DistanceFog.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _BaseColor;
                half _AmbientScale;
                half _LightGain;
                half _ForwardScatter;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                half4 color : COLOR;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                half4 color : TEXCOORD1;   // rgb: lit colour, a: particle alpha times tint alpha
            };

            // Sum of the extra lights reaching this point: colour * distance and spot falloff * view-dependent scatter.
            half3 AdditionalRainLight(float3 positionWS, float4 positionCS)
            {
                half3 sum = half3(0.0, 0.0, 0.0);
            #if defined(_ADDITIONAL_LIGHTS) || defined(_ADDITIONAL_LIGHTS_VERTEX) || USE_CLUSTER_LIGHT_LOOP
                // LIGHT_LOOP_BEGIN reads these two fields from a local named inputData (the clustered loop needs them).
                InputData inputData = (InputData)0;
                inputData.positionWS = positionWS;
                float4 ndc = positionCS * 0.5;
                ndc.xy = float2(ndc.x, ndc.y * _ProjectionParams.x) + ndc.w;
                inputData.normalizedScreenSpaceUV = ndc.xy / max(abs(positionCS.w), 1e-4);

                half3 towardsCamera = half3(GetWorldSpaceNormalizeViewDir(positionWS));
                uint lightCount = (uint)GetAdditionalLightsCount();
                LIGHT_LOOP_BEGIN(lightCount)
                    Light light = GetAdditionalLight(lightIndex, positionWS);
                    half3 lit = light.color * (half)light.distanceAttenuation;
                    // Looking towards the light (it is behind the drop, seen from the camera) brightens the drop.
                    half phase = pow(saturate(dot(-towardsCamera, light.direction)), 4.0);
                    sum += lit * (1.0 + _ForwardScatter * phase);
                LIGHT_LOOP_END
            #endif
                return sum;
            }

            Varyings Vert(Attributes input)
            {
                Varyings output;
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(positionWS);
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                half3 light = _BaseColor.rgb * _AmbientScale + AdditionalRainLight(positionWS, output.positionCS) * _LightGain;
                output.color = half4(light * input.color.rgb, input.color.a * _BaseColor.a);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half shape = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv).a;
                // Clamp so a lamp right next to the camera cannot blow a streak out to white.
                half3 col = min(input.color.rgb, half3(4.0, 4.0, 4.0));
                // Additive blend: fog towards black, so far rain fades out instead of turning fog-coloured.
                col = BlendDistanceFogColor(col, input.positionCS, half3(0.0, 0.0, 0.0));
                return half4(col, saturate(input.color.a * shape));
            }
            ENDHLSL
        }
    }
}
