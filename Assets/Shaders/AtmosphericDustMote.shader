Shader "Custom/AtmosphericDustMote"
{
    Properties
    {
        _TintColor("Tint Color", Color) = (0.55, 0.50, 0.44, 0.60)
        _Softness("Edge Softness", Range(0.1, 3.0)) = 1.2
    }
    SubShader
    {
        Tags 
        { 
            "Queue" = "Transparent+150" 
            "RenderType" = "Transparent" 
            "RenderPipeline" = "UniversalPipeline" 
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "PM25DustForward"
            Tags { "LightMode" = "UniversalForward" }

            Blend SrcAlpha OneMinusSrcAlpha // Alpha blend for physical suspended dust & ash specks
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS   : POSITION;
                float2 uv           : TEXCOORD0;
                float4 color        : COLOR;
            };

            struct Varyings
            {
                float4 positionCS   : SV_POSITION;
                float2 uv           : TEXCOORD0;
                float4 color        : COLOR;
                float shimmer       : TEXCOORD1;
            };

            CBUFFER_START(UnityPerMaterial)
                float4 _TintColor;
                float _Softness;
            CBUFFER_END

            Varyings vert(Attributes input)
            {
                Varyings output;
                float3 posWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(posWS);
                output.uv = input.uv;
                output.color = input.color;
                // Gentle sunlit / flashlight twinkle as suspended dust specks swirl
                float phase = dot(posWS.xz, float2(1.73, 2.41)) + posWS.y * 3.1;
                output.shimmer = 0.70 + 0.30 * sin(_Time.y * 3.8 + phase);
                return output;
            }

            half4 frag(Attributes input) : SV_Target
            {
                // Organic suspended dust speck & ash flake shape
                float2 center = input.uv - 0.5;
                float dist = length(center) * 2.0;

                float angle = atan2(center.y, center.x);
                float wobble = sin(angle * 3.0 + 1.2) * cos(angle * 2.0 - 0.5) * 0.16;
                float radius = 1.0 + wobble;

                // Soft edge falloff with bright micro-particulate core
                float falloff = smoothstep(radius, radius * 0.22, dist);
                falloff = pow(falloff, _Softness);

                float alpha = falloff * input.color.a * _TintColor.a * input.shimmer;
                half3 rgb = input.color.rgb * _TintColor.rgb * (0.92 + 0.22 * input.shimmer);

                return half4(rgb, alpha);
            }
            ENDHLSL
        }
    }
}
