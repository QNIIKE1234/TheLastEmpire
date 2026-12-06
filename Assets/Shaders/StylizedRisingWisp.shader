Shader "Custom/StylizedRisingWisp"
{
    Properties
    {
        _TintColor("Tint Color", Color) = (0.82, 0.88, 0.56, 0.55)
        _WaveAmp("Wave Amplitude", Range(0.02, 0.30)) = 0.14
        _WaveFreq("Wave Frequency", Range(1.0, 10.0)) = 5.2
        _WaveSpeed("Wave Speed", Range(0.2, 6.0)) = 2.1
    }
    SubShader
    {
        Tags
        {
            "Queue" = "Transparent+145"
            "RenderType" = "Transparent"
            "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "StylizedRisingWispForward"
            Tags { "LightMode" = "UniversalForward" }

            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv         : TEXCOORD0;
                float4 color      : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
                float4 color      : COLOR;
                float phase       : TEXCOORD1;
            };

            CBUFFER_START(UnityPerMaterial)
                float4 _TintColor;
                float _WaveAmp;
                float _WaveFreq;
                float _WaveSpeed;
            CBUFFER_END

            Varyings vert(Attributes input)
            {
                Varyings output;
                float3 posWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(posWS);
                output.uv = input.uv;
                output.color = input.color;
                output.phase = dot(posWS.xz, float2(0.73, 1.19));
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                // Stylized wavy S-curve ribbon rising upward from base (uv.y = 0) to wispy curled tip (uv.y = 1)
                float y = input.uv.y;
                float t = _Time.y * _WaveSpeed + input.phase;

                // Smooth S-curve sway that grows wider as it rises
                float sway = sin(y * _WaveFreq - t) * _WaveAmp * (0.35 + y * 0.95)
                           + cos(y * (_WaveFreq * 0.55) - t * 0.7) * (_WaveAmp * 0.35) * y;
                float centerX = 0.5 + sway;

                // Stylized organic width profile: flared cloud base -> sleek wavy neck -> tapered pointed tip
                float basePuff = exp(-y * 5.5) * 0.24;
                float ribbonWidth = lerp(0.14, 0.018, pow(y, 0.85)) + basePuff;

                float distX = abs(input.uv.x - centerX);
                float bodyMask = smoothstep(ribbonWidth, ribbonWidth * 0.30, distX);

                // Vertical soft fade at very bottom and pointed tip
                float vFade = smoothstep(0.0, 0.14, y) * smoothstep(1.0, 0.72, y);

                // Subtle stylized cartoon inner highlight along the ribbon spine
                float core = smoothstep(ribbonWidth * 0.55, 0.0, distX) * 0.18;

                float alpha = bodyMask * vFade * input.color.a * _TintColor.a;
                half3 rgb = input.color.rgb * _TintColor.rgb + core * input.color.rgb;

                return half4(rgb, alpha);
            }
            ENDHLSL
        }
    }
}
