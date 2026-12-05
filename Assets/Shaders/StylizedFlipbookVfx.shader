Shader "Custom/StylizedFlipbookVfx"
{
    Properties
    {
        _MainTex("Flipbook Texture (RGBA)", 2D) = "white" {}
        _TintColor("Tint Color", Color) = (1.0, 1.0, 1.0, 1.0)
        _EmissionStrength("Glow Multiplier", Range(0.5, 4.0)) = 1.35
        _Opacity("Master Opacity", Range(0.0, 1.0)) = 1.0
        _UvRect("UV Scale(xy) Offset(zw)", Vector) = (1.0, 1.0, 0.0, 0.0)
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
            Name "StylizedFlipbookForward"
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
                half4 _TintColor;
                half _EmissionStrength;
                half _Opacity;
                float4 _UvRect;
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
                // Inset slightly inside each flipbook cell to prevent bilinear bleed across adjacent frames
                float2 cellUv = lerp(float2(0.004, 0.008), float2(0.996, 0.992), input.uv);
                output.uv = cellUv * _UvRect.xy + _UvRect.zw;
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                half4 tex = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv);
                half alpha = tex.a * _TintColor.a * _Opacity;
                clip(alpha - 0.02h);

                half3 rgb = tex.rgb * _TintColor.rgb * _EmissionStrength;
                return half4(rgb, alpha);
            }
            ENDHLSL
        }
    }
}
