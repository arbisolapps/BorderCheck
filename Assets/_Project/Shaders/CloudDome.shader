// Cloud layer (visual pass D5): an unlit hemisphere of two scrolling cloud layers drawn over the skybox. The dome is a
// unit mesh scaled to _Radius and centred on the rendering camera in the vertex shader, so it reads as sky from every
// camera (the review-shot camera and the reflection probes included) without a script moving it. Anything nearer than
// _Radius (buildings, trees, the hill ring) hides it through the depth test. Its lower edge turns into the fog colour
// and fades out, so it meets the skybox's hazy horizon without a seam. One draw call, alpha blended, no depth write,
// queued before the other transparents (rain sheets, glass, beams), which draw over it.
// All per-mood values come from CloudDome.cs through a MaterialPropertyBlock (never the material asset).
Shader "BorderCheck/CloudDome"
{
    Properties
    {
        _CloudTex ("Cloud deck (R masses, G wisps)", 2D) = "black" {}
        _LitColor ("Lit cloud colour", Color) = (0.85, 0.86, 0.88, 1)
        _ShadeColor ("Thick cloud colour", Color) = (0.55, 0.58, 0.62, 1)
        _Cover ("Cover (0 clear, 1 overcast)", Range(0, 1)) = 0.5
        _Softness ("Edge softness", Range(0.02, 0.5)) = 0.22
        _Opacity ("Opacity", Range(0, 1)) = 1
        _Scale ("Tiles per unit of deck: layer 1, layer 2", Vector) = (0.32, 0.85, 0, 0)
        _Wind ("Scroll per second: layer 1 (xy), layer 2 (zw)", Vector) = (0.004, 0.0015, 0.007, -0.002)
        _LayerTwo ("Second layer on (0 on Low tier)", Float) = 1
        _SunGlow ("Sun glow through thin cloud", Range(0, 1)) = 0.12
        _Flash ("Lightning flash", Float) = 0
        _Horizon ("Fog fade: start, end (sine of elevation)", Vector) = (0.0, 0.22, 0, 0)
        _Radius ("Dome radius, metres (keep under the camera far plane)", Float) = 200
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-400" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" "PreviewType" = "Skybox" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        ZTest LEqual
        Cull Off

        Pass
        {
            Name "CloudDome"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_CloudTex);
            SAMPLER(sampler_CloudTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _CloudTex_ST;
                half4 _LitColor;
                half4 _ShadeColor;
                half _Cover;
                half _Softness;
                half _Opacity;
                float4 _Scale;
                float4 _Wind;
                half _LayerTwo;
                half _SunGlow;
                half _Flash;
                float4 _Horizon;
                float _Radius;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 dir : TEXCOORD0;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                // The mesh is a unit hemisphere; place it round the camera so it never shows parallax.
                float3 positionWS = _WorldSpaceCameraPos + input.positionOS.xyz * _Radius;
                output.positionCS = TransformWorldToHClip(positionWS);
                output.dir = input.positionOS.xyz;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 d = normalize(input.dir);
                // Project onto a flat cloud deck overhead: clouds shrink and crowd towards the horizon. The +0.12 keeps the
                // projection finite at the rim, where the fog fade hides it anyway.
                float2 deck = d.xz / (d.y + 0.12);
                float t = _Time.y;

                float2 uv1 = deck * _Scale.x + frac(_Wind.xy * t);
                half density = SAMPLE_TEXTURE2D(_CloudTex, sampler_CloudTex, uv1).r;
                UNITY_BRANCH
                if (_LayerTwo > 0.5h)
                {
                    // The faster, finer layer breaks the masses up; its mean factor is about 1, so cover reads the same
                    // with one layer (Low tier) or two.
                    float2 uv2 = deck * _Scale.y + frac(_Wind.zw * t);
                    half wisps = SAMPLE_TEXTURE2D(_CloudTex, sampler_CloudTex, uv2).g;
                    density *= 0.7h + 0.5h * wisps;
                }

                // Cover moves the threshold: 0 leaves only the thickest masses, 1 closes the sky completely.
                half threshold = 1.0h - _Cover;
                half alpha = smoothstep(threshold - _Softness, threshold + _Softness, density);
                alpha = max(alpha, saturate((_Cover - 0.85h) / 0.15h));

                // Thick cloud is darker underneath; this also keeps shape in a fully overcast (rain) sky.
                half3 color = lerp(_LitColor.rgb, _ShadeColor.rgb, smoothstep(0.25h, 0.95h, density));
                // Thin cloud towards the sun lights up (the main light's direction and colour, so a dimmed rain sun
                // glows less on its own).
                half toSun = saturate(dot(d, _MainLightPosition.xyz));
                half thin = 1.0h - smoothstep(threshold, threshold + 0.45h, density);
                color += _MainLightColor.rgb * (_SunGlow * thin * toSun * toSun * toSun * toSun);
                color *= 1.0h + _Flash;

                // Lower edge: into the fog colour, then out, so the skybox's hazy horizon takes over.
                half horizon = smoothstep(_Horizon.x, _Horizon.y, d.y);
                color = lerp(unity_FogColor.rgb, color, horizon);
                alpha *= _Opacity * smoothstep(_Horizon.x - 0.02, _Horizon.x + 0.08, d.y);
                return half4(color, alpha);
            }
            ENDHLSL
        }
    }
}
