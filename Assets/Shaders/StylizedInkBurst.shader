Shader "Custom/StylizedInkBurst"
{
    Properties
    {
        _MainTex("Comic Ink Burst Texture (RGBA)", 2D) = "white" {}
        _InkColor("Black Ink Outline Color", Color) = (0.02, 0.015, 0.03, 1.0)
        _GlowColor("Main Flame/Spark Color", Color) = (1.0, 0.65, 0.14, 1.0)
        _CoreColor("Hot Core Color", Color) = (1.0, 0.98, 0.88, 1.0)
        _EmissionStrength("Glow Intensity", Range(0.5, 4.0)) = 1.65
        _InkStrength("Black Ink Outline Strength", Range(0.0, 1.0)) = 1.0
        _Progress("Anim Progress (0..1)", Range(0.0, 1.0)) = 0.0
        _Opacity("Master Opacity", Range(0.0, 1.0)) = 1.0
    }

    SubShader
    {
        Tags
        {
            "Queue" = "Transparent+210"
            "RenderType" = "Transparent"
            "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "StylizedInkBurstForward"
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
                half _InkStrength;
                half _Progress;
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

            float Hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float SimpleNoise(float2 uv)
            {
                float2 i = floor(uv);
                float2 f = frac(uv);
                f = f * f * (3.0 - 2.0 * f);
                float a = Hash21(i);
                float b = Hash21(i + float2(1.0, 0.0));
                float c = Hash21(i + float2(0.0, 1.0));
                float d = Hash21(i + float2(1.0, 1.0));
                return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
            }

            half4 frag(Varyings input) : SV_Target
            {
                half4 tex = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv);
                half baseAlpha = tex.a;
                clip(baseAlpha - 0.02h);

                // Luminance cleanly distinguishes Jet-Black Ink Contour from Glowing Core
                half luma = max(tex.r, max(tex.g, tex.b));
                half whiteHot = smoothstep(0.55h, 0.92h, min(tex.r, min(tex.g, tex.b)) + luma * 0.35h);
                half inkBlend = smoothstep(0.14h, 0.42h, luma);
                half glowWeight = lerp(1.0h, inkBlend, _InkStrength);

                // Crisp anime ink-erosion dissolve in the second half of lifetime (skipped when _Progress == 0 e.g. flying bullet)
                half alpha = baseAlpha * _Opacity;
                if (_Progress > 0.01h)
                {
                    float dissolveT = smoothstep(0.38, 1.0, _Progress);
                    float n = SimpleNoise(input.uv * 11.0 + float2(_Progress * 2.0, -_Progress * 1.5)) * 0.65
                            + SimpleNoise(input.uv * 23.0) * 0.35;
                    float erodeMask = smoothstep(dissolveT * 1.15 - 0.14, dissolveT * 1.15 + 0.04, n + (1.0 - dissolveT) * 0.35);
                    alpha *= (half)erodeMask * (1.0h - smoothstep(0.84h, 1.0h, _Progress));
                }
                clip(alpha - 0.02h);

                half3 glowingRgb = lerp(_GlowColor.rgb, _CoreColor.rgb, whiteHot) * _EmissionStrength;
                half3 finalRgb = lerp(_InkColor.rgb, glowingRgb, glowWeight);

                return half4(finalRgb, alpha);
            }
            ENDHLSL
        }
    }
}
