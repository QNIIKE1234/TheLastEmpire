Shader "Custom/StylizedInkSlash"
{
    Properties
    {
        _MainTex("Brush Strip (R=Core, G=Ink, B=Noise, A=Alpha)", 2D) = "white" {}
        _InkColor("Ink Outline & Streak Color", Color) = (0.02, 0.015, 0.03, 1.0)
        _GlowColor("Main Slash Glow Color", Color) = (1.0, 0.68, 0.14, 1.0)
        _CoreColor("Hot Core Highlight Color", Color) = (1.0, 0.98, 0.88, 1.0)
        _EmissionStrength("Glow Intensity", Range(0.5, 4.0)) = 1.65
        _Progress("Slash Progress (0..1)", Range(0.0, 1.0)) = 0.35
        _FlipU("Flip Direction (0 or 1)", Range(0.0, 1.0)) = 0.0
        _Opacity("Master Opacity", Range(0.0, 1.0)) = 1.0
    }

    SubShader
    {
        Tags
        {
            "Queue" = "Transparent+200"
            "RenderType" = "Transparent"
            "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "StylizedInkSlashForward"
            Tags { "LightMode" = "UniversalForward" }

            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                half4 _InkColor;
                half4 _GlowColor;
                half4 _CoreColor;
                half _EmissionStrength;
                half _Progress;
                half _FlipU;
                half _Opacity;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv         : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
            };

            Varyings vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = TRANSFORM_TEX(input.uv, _MainTex);
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                // u: 0 = tail, 1 = leading blade tip | v: 0 = inner near player, 1 = outer razor edge
                float u = lerp(input.uv.x, 1.0 - input.uv.x, _FlipU);
                float v = input.uv.y;

                // Subtle forward flow along the arc during the swing
                float sampleU = saturate(u - (_Progress * 0.12));
                half4 tex = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, float2(sampleU, v));

                half coreMask = tex.r;
                half inkMask  = tex.g;
                half noiseVal = tex.b;
                half baseAlpha = tex.a;

                // 1. Razor-fast leading sweep reveal (completes in first 36% of lifetime)
                float headFront = saturate(_Progress * 2.85);
                float headMask = 1.0 - smoothstep(headFront - 0.10, headFront + 0.015, u);

                // 2. Dry-brush ink tail erosion (starts at 16%, fully gone at 100%)
                float eraseProgress = smoothstep(0.14, 1.0, _Progress);
                float tailFront = eraseProgress * 1.18;
                float brushBreakup = (noiseVal - 0.5) * 0.28 + (1.0 - v) * 0.10;
                float tailMask = smoothstep(tailFront - 0.24, tailFront + 0.04, u + brushBreakup);

                // Keep the crisp outer black ink contour slightly longer for anime punch
                float inkDissolve = smoothstep(eraseProgress * 1.12 - 0.22, eraseProgress * 1.12 + 0.08, noiseVal + (1.0 - eraseProgress) * 0.55);

                float sweepMask = headMask * tailMask;
                half finalAlpha = saturate(baseAlpha * sweepMask * lerp(1.0, inkDissolve, eraseProgress * 0.85)) * _Opacity;

                // Final fade-out polish near end of life
                finalAlpha *= 1.0 - smoothstep(0.82, 1.0, _Progress);
                clip(finalAlpha - 0.015h);

                // Sharp anime contrast between jet-black ink and blazing golden-white core
                half outerRimInk = smoothstep(0.86h, 0.94h, (half)v) * inkMask;
                half glowWeight = smoothstep(0.16h, 0.58h, saturate(coreMask * 1.35h - outerRimInk * 0.95h));
                half whiteHot = smoothstep(0.55h, 0.92h, coreMask);

                half3 glowingRgb = lerp(_GlowColor.rgb, _CoreColor.rgb, whiteHot) * _EmissionStrength;
                half3 finalRgb = lerp(_InkColor.rgb, glowingRgb, glowWeight);

                return half4(finalRgb, finalAlpha);
            }
            ENDHLSL
        }
    }
}
