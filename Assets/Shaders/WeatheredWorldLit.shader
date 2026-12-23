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

            // Global Day/Night, Weather & GTA Vice City Mood uniforms
            half4 _GlobalAmbientTint;
            half _GlobalWetness;
            half _GlobalSnowAmount;
            int _GlobalCampfireCount;
            float4 _GlobalCampfireData[4];
            half _GlobalViceCityStrength;
            half4 _GlobalViceCityShadowTint;
            half4 _GlobalViceCityHighlightTint;
            half4 _GlobalViceCityRimColor;
            half _GlobalViceCityNightFactor;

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

            // Fast trig-free ALU hash (zero sin() overhead, no GPU precision banding)
            float WeatherHash(float2 p)
            {
                float3 p3 = frac(float3(p.xyx) * 0.1031);
                p3 += dot(p3, p3.yzx + 33.33);
                return frac((p3.x + p3.y) * p3.z);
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

            // Single-tap pseudo-3D noise (cuts per-pixel ALU in half vs dual-plane 3D noise)
            float WeatherNoise3D(float3 p)
            {
                return WeatherNoise(p.xz + float2(p.y * 0.83, -p.y * 0.61));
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

                // 1. Subtle sun-bleached desaturation (relaxed in GTA Vice City mode so Miami pastel colors pop!)
                half vcStr = saturate(_GlobalViceCityStrength);
                half lum = dot(albedo, half3(0.299, 0.587, 0.114));
                half effDesat = saturate(_DesaturateAmount) * lerp(1.0h, 0.30h, vcStr);
                albedo = lerp(albedo, half3(lum, lum, lum), effDesat);

                // 2. Procedural World-Space Aging (optimized: 4 fast ALU noise taps reused across all layers!)
                half wStr = saturate(_WeatheringStrength);
                if (wStr > 0.001)
                {
                    half macroN = (half)WeatherNoise3D(posWS * 0.42 + float3(3.1, 1.7, 7.4));
                    half medN   = (half)WeatherNoise3D(posWS * 1.45 + float3(11.2, 5.8, 2.3));
                    half fineN  = (half)WeatherNoise3D(posWS * 3.80 + float3(19.7, 3.3, 14.1));
                    half grunge = macroN * 0.55h + medN * 0.30h + fineN * 0.15h;

                    // 2a. Subtle tonal age blotching & micro-wear across entire surface
                    albedo *= lerp(0.84h, 1.06h, grunge);

                    // 2b. Ground-up mud, soot & creeping moss stain along building bases / vehicle wheels
                    float dirtH = max(0.15, _GroundDirtHeight);
                    half heightFactor = (half)(1.0 - smoothstep(0.0, dirtH, posWS.y + (medN - 0.5) * 0.38));
                    half3 groundGrimeCol = lerp(half3(0.19, 0.17, 0.14), half3(0.22, 0.27, 0.15), smoothstep(0.50h, 0.82h, macroN));
                    albedo = lerp(albedo, groundGrimeCol, heightFactor * _GroundDirtStrength * wStr);

                    // 2c. Vertical rain-water grime streaks on walls & side panels
                    half wallMask = (half)(1.0 - smoothstep(0.35, 0.72, abs(normalWS.y)));
                    half streakNoise = (half)WeatherNoise(float2((posWS.x + posWS.z) * 2.6, posWS.y * 0.28 + 4.5));
                    half streakMask = smoothstep(0.56h, 0.86h, streakNoise) * wallMask * (0.45h + 0.55h * medN);
                    albedo *= (1.0h - streakMask * _StreakStrength * 0.42h * wStr);

                    // 2d. Top-facing roof / hood weathered dust & dry moss-lichen accumulation
                    half topMask = (half)smoothstep(0.52, 0.88, normalWS.y);
                    half dustPatch = smoothstep(0.42h, 0.78h, macroN * 0.65h + fineN * 0.35h);
                    half3 topDustCol = lerp(half3(0.44, 0.41, 0.35), half3(0.31, 0.36, 0.22), smoothstep(0.62h, 0.85h, medN));
                    albedo = lerp(albedo, topDustCol, topMask * dustPatch * _TopDustStrength * wStr);

                    // 2e. Organic rust patches (reusing inverted macro + med + fine — zero extra noise taps!)
                    half rustNoise = (1.0h - macroN) * 0.48h + medN * 0.32h + fineN * 0.20h;
                    half rustMask = smoothstep(0.56h, 0.80h, rustNoise);
                    half3 rustCol = lerp(half3(0.32, 0.14, 0.07), half3(0.54, 0.25, 0.10), fineN);
                    albedo = lerp(albedo, rustCol, saturate(rustMask * _RustStrength * wStr));

                    // 2f. Chipped primer, dark scorch/soot blotches & fine battle scratches (reused noise, ultra-cheap)
                    half dmgStr = saturate(_DamageStrength) * wStr;
                    if (dmgStr > 0.001h)
                    {
                        half scorchMask = smoothstep(0.62h, 0.86h, macroN * 0.55h + (1.0h - medN) * 0.45h);
                        albedo = lerp(albedo, albedo * half3(0.34, 0.31, 0.29), scorchMask * dmgStr * 0.72h);

                        half chipEdge = smoothstep(0.66h, 0.84h, fineN) * smoothstep(0.35h, 0.75h, macroN);
                        half3 chipCol = lerp(half3(0.28, 0.26, 0.24), half3(0.42, 0.21, 0.11), medN);
                        albedo = lerp(albedo, chipCol, chipEdge * dmgStr * 0.65h);

                        half scrapeMask = smoothstep(0.80h, 0.93h, streakNoise * 0.6h + fineN * 0.4h) * smoothstep(0.45h, 0.78h, medN);
                        albedo = lerp(albedo, half3(0.48, 0.45, 0.42), scrapeMask * dmgStr * 0.55h);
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

                // 6. Authentic GTA Vice City (1986 Miami) Pastel Shadow Bounce & Neon Wet-Edge Sheen
                if (vcStr > 0.001h)
                {
                    half shadowMask = 1.0h - saturate(ndl * shadowAtten);
                    half3 vcShadowLift = _GlobalViceCityShadowTint.rgb * albedo * (shadowMask * 0.28h * vcStr);

                    // Subtle Miami sunset / neon rim glow along building edges & car silhouettes
                    half fresnel = pow(1.0h - saturate(dot(normalWS, viewDirWS)), 2.8h);
                    half neonWave = (half)sin(posWS.x * 0.22 + posWS.z * 0.18 + _Time.y * 0.35) * 0.5h + 0.5h;
                    half3 neonDual = lerp(half3(1.0, 0.22, 0.76), half3(0.14, 0.92, 1.0), neonWave);
                    half3 rimTint = lerp(_GlobalViceCityRimColor.rgb, neonDual * 0.42h, saturate(_GlobalViceCityNightFactor * 0.65h + wetness * 0.55h));
                    half rimBoost = lerp(0.45h, 1.15h, saturate(wetness * 0.80h + _GlobalViceCityNightFactor * 0.35h));

                    color += vcShadowLift + rimTint * (fresnel * rimBoost * vcStr);
                }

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
