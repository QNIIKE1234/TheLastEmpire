Shader "Custom/RuinClutter"
{
    Properties
    {
        _BaseColor("Base Tint", Color) = (1, 1, 1, 1)
        _WindStrength("Wind Sway Strength", Range(0, 0.4)) = 0.0
        _WindSpeed("Wind Sway Speed", Range(0, 6)) = 2.1
        _ShadowTint("Shadow Tint", Color) = (0.58, 0.56, 0.64, 1)
        _AmbientFloor("Minimum Ambient Lift", Range(0.2, 0.85)) = 0.48
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }
        LOD 100

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 uv         : TEXCOORD0;
                half4  color      : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
                half4  color      : COLOR;
            };

            // Global Day/Night, Weather & GTA Vice City uniforms
            half4 _GlobalAmbientTint;
            half _GlobalWetness;
            half _GlobalSnowAmount;
            int _GlobalCampfireCount;
            float4 _GlobalCampfireData[4];
            half _GlobalViceCityStrength;
            half4 _GlobalViceCityShadowTint;

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                float _WindStrength;
                float _WindSpeed;
                half4 _ShadowTint;
                half _AmbientFloor;
            CBUFFER_END

            Varyings vert(Attributes input)
            {
                Varyings output;
                float3 posWS = TransformObjectToWorld(input.positionOS.xyz);

                // Pure-GPU gentle wind sway on grass blades, shrubs & hanging wall vines (uv.y = 0 at root -> 1 at tip)
                if (_WindStrength > 0.0001 && input.uv.y > 0.01)
                {
                    float swayMask = input.uv.y * input.uv.y;
                    float phase = _Time.y * _WindSpeed + posWS.x * 0.75 + posWS.z * 0.55;
                    float gust = sin(phase) * 0.72 + sin(phase * 1.93 + 1.4) * 0.28;
                    posWS.x += gust * _WindStrength * swayMask;
                    posWS.z += cos(phase * 0.85) * _WindStrength * 0.45 * swayMask;
                }

                output.positionWS = posWS;
                output.positionCS = TransformWorldToHClip(posWS);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.color = input.color * _BaseColor;
                return output;
            }

            half4 frag(Varyings input, half facing : VFACE) : SV_Target
            {
                float3 normalWS = normalize(input.normalWS) * (facing >= 0 ? 1.0 : -1.0);
                Light mainLight = GetMainLight();

                // Soft stylized two-tone cel wrap tinted with GTA Vice City turquoise/violet shadow fill
                half ndl = saturate(dot(normalWS, mainLight.direction) * 0.65 + 0.35);
                half celShade = smoothstep(0.22, 0.78, ndl);
                half3 effShadowTint = (_GlobalViceCityStrength > 0.01h)
                    ? lerp(_ShadowTint.rgb, max(_GlobalViceCityShadowTint.rgb * 1.15h, half3(0.22, 0.16, 0.36)), saturate(_GlobalViceCityStrength) * 0.65h)
                    : _ShadowTint.rgb;
                half3 litFactor = lerp(effShadowTint, half3(1.0, 1.0, 1.0), celShade);

                half3 lightColor = max(mainLight.color.rgb, half3(_AmbientFloor, _AmbientFloor, _AmbientFloor));
                half3 albedo = input.color.rgb;

                // Damp rain darkening during Rain/Thunderstorm
                half wetness = saturate(_GlobalWetness);
                if (wetness > 0.001)
                {
                    albedo *= lerp(half3(1.0, 1.0, 1.0), half3(0.78, 0.84, 0.92), wetness * 0.65);
                }

                // Top-facing snow dusting during Snow/Blizzard/Winter (melts near active Campfires!)
                half snowAmt = saturate(_GlobalSnowAmount);
                if (snowAmt > 0.001)
                {
                    half upMask = smoothstep(0.25, 0.78, normalWS.y);
                    half snowBlend = upMask * snowAmt * 0.88;
                    for (int c = 0; c < 4; c++)
                    {
                        if (c >= _GlobalCampfireCount) break;
                        float4 cf = _GlobalCampfireData[c];
                        float dist = length(input.positionWS.xz - cf.xz);
                        snowBlend *= smoothstep(cf.w * 0.35, cf.w, dist);
                    }
                    albedo = lerp(albedo, half3(0.92, 0.95, 1.0), snowBlend);
                }

                half3 finalRgb = albedo * litFactor * lightColor;
                half4 tint = (_GlobalAmbientTint.a > 0.01) ? _GlobalAmbientTint : half4(1, 1, 1, 1);
                finalRgb *= tint.rgb;

                return half4(finalRgb, 1.0);
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }

            ZWrite On
            ColorMask R
            Cull Off

            HLSLPROGRAM
            #pragma vertex vertDepth
            #pragma fragment fragDepth

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct AttributesDepth
            {
                float4 positionOS : POSITION;
                float2 uv         : TEXCOORD0;
            };

            struct VaryingsDepth
            {
                float4 positionCS : SV_POSITION;
            };

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                float _WindStrength;
                float _WindSpeed;
                half4 _ShadowTint;
                half _AmbientFloor;
            CBUFFER_END

            VaryingsDepth vertDepth(AttributesDepth input)
            {
                VaryingsDepth output;
                float3 posWS = TransformObjectToWorld(input.positionOS.xyz);
                if (_WindStrength > 0.0001 && input.uv.y > 0.01)
                {
                    float swayMask = input.uv.y * input.uv.y;
                    float phase = _Time.y * _WindSpeed + posWS.x * 0.75 + posWS.z * 0.55;
                    float gust = sin(phase) * 0.72 + sin(phase * 1.93 + 1.4) * 0.28;
                    posWS.x += gust * _WindStrength * swayMask;
                    posWS.z += cos(phase * 0.85) * _WindStrength * 0.45 * swayMask;
                }
                output.positionCS = TransformWorldToHClip(posWS);
                return output;
            }

            half4 fragDepth(VaryingsDepth input) : SV_Target
            {
                return 0;
            }
            ENDHLSL
        }
    }
}
