Shader "Custom/WeatheredWorldLit"
{
    Properties
    {
        [MainTexture] _BaseMap("Albedo", 2D) = "white" {}
        [MainColor] _BaseColor("Color", Color) = (1, 1, 1, 1)
        _Smoothness("Smoothness", Range(0.0, 1.0)) = 0.14
        _Metallic("Metallic", Range(0.0, 1.0)) = 0.0
        _WeatheringStrength("Overall Weathering", Range(0.0, 1.5)) = 0.90
        _GroundDirtHeight("Ground Dirt Height (m)", Range(0.1, 3.0)) = 1.15
        _GroundDirtStrength("Ground Dirt & Moss Strength", Range(0.0, 1.0)) = 0.58
        _StreakStrength("Vertical Rain Streak Strength", Range(0.0, 1.0)) = 0.42
        _TopDustStrength("Roof / Hood Dust & Lichen", Range(0.0, 1.0)) = 0.46
        _RustStrength("Rust & Wear Patch Strength", Range(0.0, 1.0)) = 0.36
        _DesaturateAmount("Sun-Bleach Desaturation", Range(0.0, 0.6)) = 0.16
        _DamageStrength("Scratches, Chipped Paint & Soot", Range(0.0, 1.0)) = 0.20
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }
        LOD 200

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 uv         : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float3 normalWS   : TEXCOORD2;
                float  fogFactor  : TEXCOORD3;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

            // Global Day/Night & Weather uniforms
            half4 _GlobalAmbientTint;
            half _GlobalWetness;
            half _GlobalSnowAmount;
            int _GlobalCampfireCount;
            float4 _GlobalCampfireData[4];

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _BaseColor;
                half _Smoothness;
                half _Metallic;
                half _WeatheringStrength;
                half _GroundDirtHeight;
                half _GroundDirtStrength;
                half _StreakStrength;
                half _TopDustStrength;
                half _RustStrength;
                half _DesaturateAmount;
                half _DamageStrength;
            CBUFFER_END

            float WeatherHash(float2 p)
            {
                return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453);
            }

            float WeatherNoise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                float a = WeatherHash(i);
                float b = WeatherHash(i + float2(1.0, 0.0));
                float c = WeatherHash(i + float2(0.0, 1.0));
                float d = WeatherHash(i + float2(1.0, 1.0));
                return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
            }

            float WeatherNoise3D(float3 p)
            {
                float nXY = WeatherNoise(p.xy + float2(p.z * 0.73, p.z * 1.19));
                float nXZ = WeatherNoise(p.xz + float2(p.y * 0.91, -p.y * 0.67));
                return nXY * 0.5 + nXZ * 0.5;
            }

            Varyings vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);

                VertexPositionInputs posInputs = GetVertexPositionInputs(input.positionOS.xyz);
                VertexNormalInputs normInputs = GetVertexNormalInputs(input.normalOS);

                output.positionCS = posInputs.positionCS;
                output.positionWS = posInputs.positionWS;
                output.normalWS = normInputs.normalWS;
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                output.fogFactor = ComputeFogFactor(posInputs.positionCS.z);
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);

                float3 posWS = input.positionWS;
                float3 normalWS = normalize(input.normalWS);

                half4 baseTex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv);
                half3 albedo = baseTex.rgb * _BaseColor.rgb;

                // 1. Subtle sun-bleached desaturation so bright plastic tones feel naturally weathered
                half lum = dot(albedo, half3(0.299, 0.587, 0.114));
                albedo = lerp(albedo, half3(lum, lum, lum), saturate(_DesaturateAmount));

                // 2. Procedural World-Space Aging (unique per world coordinate — identical prefabs never look cloned!)
                half wStr = saturate(_WeatheringStrength);
                if (wStr > 0.001)
                {
                    float macroN = WeatherNoise3D(posWS * 0.42 + float3(3.1, 1.7, 7.4));
                    float medN   = WeatherNoise3D(posWS * 1.45 + float3(11.2, 5.8, 2.3));
                    float fineN  = WeatherNoise3D(posWS * 4.20 + float3(19.7, 3.3, 14.1));
                    float grunge = macroN * 0.55 + medN * 0.30 + fineN * 0.15;

                    // 2a. Subtle tonal age blotching & micro-wear across entire surface
                    albedo *= lerp(0.84, 1.06, grunge);

                    // 2b. Ground-up mud, soot & creeping moss stain along building bases / vehicle wheels
                    float dirtH = max(0.15, _GroundDirtHeight);
                    float heightFactor = 1.0 - smoothstep(0.0, dirtH, posWS.y + (medN - 0.5) * 0.38);
                    half3 groundGrimeCol = lerp(half3(0.19, 0.17, 0.14), half3(0.22, 0.27, 0.15), smoothstep(0.50, 0.82, macroN));
                    albedo = lerp(albedo, groundGrimeCol, heightFactor * _GroundDirtStrength * wStr);

                    // 2c. Vertical rain-water grime streaks on walls & side panels
                    float wallMask = 1.0 - smoothstep(0.35, 0.72, abs(normalWS.y));
                    float streakCoord = (posWS.x + posWS.z) * 2.6;
                    float streakNoise = WeatherNoise(float2(streakCoord, posWS.y * 0.28 + 4.5));
                    float streakMask = smoothstep(0.56, 0.86, streakNoise) * wallMask * (0.45 + 0.55 * medN);
                    albedo *= (1.0 - streakMask * _StreakStrength * 0.42 * wStr);

                    // 2d. Top-facing roof / hood weathered dust & dry moss-lichen accumulation
                    float topMask = smoothstep(0.52, 0.88, normalWS.y);
                    float dustPatch = smoothstep(0.42, 0.78, macroN * 0.65 + fineN * 0.35);
                    half3 topDustCol = lerp(half3(0.44, 0.41, 0.35), half3(0.31, 0.36, 0.22), smoothstep(0.62, 0.85, medN));
                    albedo = lerp(albedo, topDustCol, topMask * dustPatch * _TopDustStrength * wStr);

                    // 2e. Organic rust & chipped paint patches
                    float rustNoise = WeatherNoise3D(posWS * 1.15 + float3(27.3, 9.1, 41.6)) * 0.64 + fineN * 0.36;
                    float rustMask = smoothstep(0.56, 0.80, rustNoise);
                    half3 rustCol = lerp(half3(0.32, 0.14, 0.07), half3(0.54, 0.25, 0.10), fineN);
                    albedo = lerp(albedo, rustCol, saturate(rustMask * _RustStrength * wStr));

                    // 2f. Chipped primer, dark scorch/soot blotches & fine battle scratches (especially strong on vehicles)
                    half dmgStr = saturate(_DamageStrength) * wStr;
                    if (dmgStr > 0.001)
                    {
                        // Soot & oil scorch patches
                        float scorchN = WeatherNoise3D(posWS * 0.85 + float3(53.2, 17.9, 8.4)) * 0.65 + medN * 0.35;
                        float scorchMask = smoothstep(0.60, 0.86, scorchN);
                        albedo = lerp(albedo, albedo * half3(0.34, 0.31, 0.29), scorchMask * dmgStr * 0.72);

                        // Chipped paint exposing dull primer / rusted steel near upper creases & hoods
                        float chipN = WeatherNoise3D(posWS * 3.10 + float3(71.4, 29.1, 13.7));
                        float chipEdge = smoothstep(0.66, 0.82, chipN) * smoothstep(0.35, 0.75, macroN);
                        half3 chipCol = lerp(half3(0.28, 0.26, 0.24), half3(0.42, 0.21, 0.11), fineN);
                        albedo = lerp(albedo, chipCol, chipEdge * dmgStr * 0.65);

                        // Fine diagonal surface scrape lines
                        float scrapeCoord = (posWS.x * 1.9 - posWS.z * 1.7 + posWS.y * 2.4) * 3.8;
                        float scrapeLine = WeatherNoise(float2(scrapeCoord, (posWS.x + posWS.z) * 0.9 + 12.3));
                        float scrapeMask = smoothstep(0.84, 0.94, scrapeLine) * smoothstep(0.45, 0.78, medN);
                        albedo = lerp(albedo, half3(0.48, 0.45, 0.42), scrapeMask * dmgStr * 0.55);
                    }
                }

                // 3. Rain wetness darkening & slight damp sheen
                half wetness = saturate(_GlobalWetness);
                half effectiveSmoothness = saturate(_Smoothness * 0.75 + wetness * 0.22);
                if (wetness > 0.001)
                {
                    albedo *= lerp(half3(1.0, 1.0, 1.0), half3(0.76, 0.82, 0.90), wetness * 0.65);
                }

                // 4. World-space Snow accumulation on top faces (melts around active Campfires!)
                half snowAmt = saturate(_GlobalSnowAmount);
                if (snowAmt > 0.001)
                {
                    float sn = WeatherNoise(posWS.xz * 0.55 + 7.1);
                    half upMask = smoothstep(0.38, 0.82, normalWS.y);
                    half snowBlend = upMask * smoothstep(1.0 - snowAmt * 1.35, 1.0 - snowAmt * 0.20 + 0.15, sn) * smoothstep(0.0, 0.18, snowAmt);
                    for (int c = 0; c < 4; c++)
                    {
                        if (c >= _GlobalCampfireCount) break;
                        float4 cf = _GlobalCampfireData[c];
                        float dist = length(posWS.xz - cf.xz);
                        snowBlend *= smoothstep(cf.w * 0.35, cf.w, dist);
                    }
                    albedo = lerp(albedo, half3(0.92, 0.95, 1.0), snowBlend * 0.90);
                }

                // 5. URP PBR-lite Lighting (Main Light + Shadows + Additional Lights like Campfire & Flashlight SpotLight!)
                float4 shadowCoord = TransformWorldToShadowCoord(posWS);
                Light mainLight = GetMainLight(shadowCoord);
                float3 viewDirWS = SafeNormalize(GetWorldSpaceViewDir(posWS));

                half ndl = saturate(dot(normalWS, mainLight.direction));
                half shadowAtten = mainLight.shadowAttenuation * mainLight.distanceAttenuation;
                half3 diffuse = mainLight.color * (ndl * shadowAtten);

                // Subtle specular highlight (keeps weathered matte surfaces grounded, boosted slightly in rain)
                float3 halfVec = SafeNormalize(mainLight.direction + viewDirWS);
                half ndh = saturate(dot(normalWS, halfVec));
                half specPow = lerp(8.0, 48.0, effectiveSmoothness);
                half3 spec = mainLight.color * (pow(ndh, specPow) * effectiveSmoothness * 0.28 * shadowAtten);

                // Ambient lighting (SampleSH + Unity ambient floor)
                half3 ambient = SampleSH(normalWS);

                // Additional point/spot lights (Flashlight SpotLight, Campfire PointLight, DoorGlowLight, Sky Flare)
                #if defined(_ADDITIONAL_LIGHTS)
                uint lightCount = GetAdditionalLightsCount();
                for (uint li = 0u; li < lightCount; li++)
                {
                    Light addLight = GetAdditionalLight(li, posWS);
                    half addNdl = saturate(dot(normalWS, addLight.direction));
                    half atten = addLight.distanceAttenuation * addLight.shadowAttenuation;
                    diffuse += addLight.color * (addNdl * atten);
                }
                #endif

                half3 color = albedo * (ambient + diffuse) + spec;
                color = MixFog(color, input.fogFactor);
                return half4(color, 1.0);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }

            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull Back

            HLSLPROGRAM
            #pragma vertex ShadowPassVertex
            #pragma fragment ShadowPassFragment
            #pragma multi_compile_instancing
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            float3 _LightDirection;
            float3 _LightPosition;

            struct AttributesShadow
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct VaryingsShadow
            {
                float4 positionCS : SV_POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            VaryingsShadow ShadowPassVertex(AttributesShadow input)
            {
                VaryingsShadow output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);

                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                float3 normalWS = TransformObjectToWorldNormal(input.normalOS);

                #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                    float3 lightDirectionWS = normalize(_LightPosition - positionWS);
                #else
                    float3 lightDirectionWS = _LightDirection;
                #endif

                output.positionCS = TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, lightDirectionWS));
                #if UNITY_REVERSED_Z
                    output.positionCS.z = min(output.positionCS.z, UNITY_NEAR_CLIP_VALUE);
                #else
                    output.positionCS.z = max(output.positionCS.z, UNITY_NEAR_CLIP_VALUE);
                #endif
                return output;
            }

            half4 ShadowPassFragment(VaryingsShadow input) : SV_TARGET
            {
                return 0;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }

            ZWrite On
            ColorMask R
            Cull Back

            HLSLPROGRAM
            #pragma vertex DepthOnlyVertex
            #pragma fragment DepthOnlyFragment
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct AttributesDepth
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct VaryingsDepth
            {
                float4 positionCS : SV_POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            VaryingsDepth DepthOnlyVertex(AttributesDepth input)
            {
                VaryingsDepth output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                return output;
            }

            half4 DepthOnlyFragment(VaryingsDepth input) : SV_TARGET
            {
                return 0;
            }
            ENDHLSL
        }
    }
}
