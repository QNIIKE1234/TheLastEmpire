Shader "Custom/NightDarknessOverlay"
{
    Properties
    {
        [HideInInspector] _MainTex("Texture", 2D) = "white" {}
        [HideInInspector] _Color("Color", Color) = (1, 1, 1, 1)
        _NightColor("Night Ambiance Color (Vice City Ultraviolet)", Color) = (0.032, 0.010, 0.068, 1.0)
        _DuskColor("Dusk Sunset Tint (Vice City Magenta)", Color) = (1.0, 0.36, 0.64, 0.35)
        _InnerRadius("Inner Bright Radius", Range(0.02, 0.5)) = 0.05
        _OuterRadius("Outer Fade Radius", Range(0.10, 1.2)) = 0.225
        _MaxDarkness("Max Darkness (96% Dark)", Range(0.3, 0.99)) = 0.96
        _FlickerAmount("Torch Flicker Amount", Range(0, 0.04)) = 0.008
    }

    SubShader
    {
        Tags { "Queue" = "Transparent+200" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Off

        Pass
        {
            Name "NightDarknessPass"
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS   : POSITION;
                float2 uv           : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS   : SV_POSITION;
                float2 uv           : TEXCOORD0;
            };

            Texture2D _MainTex;
            SamplerState sampler_MainTex;

            // Globals driven by DayNightManager, NightDarknessController & NightCombatItemManager
            float _GlobalDarknessAlpha;       // 0.0 (Day) -> 1.0 (Full Night)
            float _GlobalDuskAlpha;           // 0.0 -> 1.0 during Dusk, 0 at Night
            float2 _GlobalPlayerScreenPos;    // Viewport position of player (0..1, 0..1)
            float4 _GlobalCampfireScreenPos;  // Legacy slot 0 (xy = pos, z = radius, w = active)
            float _GlobalCampfireCount;       // Number of active visible light zones (campfires + lanterns + lamps, 0..12)
            float4 _GlobalCampfirePositions[12]; // Up to 12 simultaneous light zones (xy = pos, z = radius, w = active)
            float _GlobalHasTorchLight;       // 1 if torch/flashlight on, 0 if off
            float _GlobalAspect;              // Screen aspect ratio for circular light

            // Night Combat Active Items
            float4 _GlobalFlashlightDir;          // xy = aspect-corrected normalized aim dir, z = cone length, w = strength (0..1)
            float4 _GlobalRemoteFlashlightPos0;   // xy = teammate 0 viewport pos, z = cone length, w = strength (0..1)
            float4 _GlobalRemoteFlashlightDir0;   // xy = teammate 0 aspect-corrected normalized aim dir
            float4 _GlobalRemoteFlashlightPos1;   // xy = teammate 1 viewport pos, z = cone length, w = strength (0..1)
            float4 _GlobalRemoteFlashlightDir1;   // xy = teammate 1 aspect-corrected normalized aim dir
            float _GlobalNvgStrength;             // 0..1 Full-screen tactical green Night Vision Goggles
            float _GlobalRedFlareStrength;        // 0..1 Overhead sky Signal Flare crimson-red illumination
            float _GlobalFlashbangStrength;       // 0..1 UV Flashbang white-violet blast flash

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half4 _NightColor;
                half4 _DuskColor;
                float _InnerRadius;
                float _OuterRadius;
                float _MaxDarkness;
                float _FlickerAmount;
            CBUFFER_END

            Varyings vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = input.uv;
                return output;
            }

            float EvaluateFlashlightCone(float2 uv, float2 originUv, float2 aimDir, float coneReach, float strength)
            {
                if (strength <= 0.01) return 0.0;
                float2 dir = normalize(aimDir + float2(1e-5, 0));
                float aspect = max(0.01, _GlobalAspect);
                // Anchor apex directly at the player so the cone shoots straight out from the character onto the ground ahead
                float2 apexUv = originUv - float2(dir.x / aspect, dir.y) * 0.012;
                float2 d = uv - apexUv;
                d.x *= aspect;
                float dist = length(d);
                if (dist < 0.001) return 0.0;

                float cosAng = dot(d / dist, dir);
                // Soft conical flashlight beam cutout with smooth darkness fade at the edges
                float angMask = smoothstep(0.79, 0.935, cosAng);
                float nearMask = smoothstep(0.004, 0.028, dist);
                float farMask = 1.0 - smoothstep(coneReach * 0.42, coneReach, dist);
                return angMask * nearMask * farMask * strength;
            }

            half4 frag(Varyings input) : SV_Target
            {
                float darkAlpha = saturate(_GlobalDarknessAlpha);
                float nvg = saturate(_GlobalNvgStrength);
                float redFlare = saturate(_GlobalRedFlareStrength);
                float flashbang = saturate(_GlobalFlashbangStrength);
                float flashlight = saturate(_GlobalFlashlightDir.w);
                float remoteFl0 = saturate(_GlobalRemoteFlashlightPos0.w);
                float remoteFl1 = saturate(_GlobalRemoteFlashlightPos1.w);
                float anyFlashlight = max(flashlight, max(remoteFl0, remoteFl1));

                // Day & no special Night Combat visual overlay active -> completely transparent
                if (darkAlpha <= 0.005 && nvg <= 0.005 && redFlare <= 0.005 && flashbang <= 0.005)
                {
                    return half4(0, 0, 0, 0);
                }

                // 1. Base night darkness around player
                float2 diff = input.uv - _GlobalPlayerScreenPos;
                diff.x *= _GlobalAspect;
                float dist = length(diff);

                float flicker = sin(_Time.y * 6.0) * cos(_Time.y * 11.0) * _FlickerAmount;
                // Expand personal ambient visibility halo by +25% while Tactical Flashlight is ON
                float haloScale = lerp(1.0, 1.25, flashlight);
                float inner = max(0.01, (_InnerRadius * haloScale) + flicker);
                float outer = max(inner + 0.04, (_OuterRadius * haloScale) + flicker);

                float playerFalloff = smoothstep(inner, outer, dist);
                float finalFalloff = playerFalloff;

                // 2. Multi-Source dynamic light zones (up to 12 simultaneous campfires, lantern posts, beacons & lamps!)
                // Campfires use full radius (0.62); lanterns/lamps use 50% radius (0.31) — all merge smoothly!
                float campfireMask = 1.0;
                int cfCount = (int)_GlobalCampfireCount;
                [unroll]
                for (int ci = 0; ci < 12; ci++)
                {
                    if (ci < cfCount)
                    {
                        float4 cf = _GlobalCampfirePositions[ci];
                        if (cf.w > 0.5)
                        {
                            float cfScale = max(0.15, cf.z / 0.56);
                            float2 cfUv = ((input.uv - cf.xy) * 2.0 * float2(1.04, 0.98)) / cfScale;
                            float cfDist = length(cfUv);
                            float singleMask = pow(smoothstep(0.68, 1.12, cfDist + flicker * 1.4), 1.15);
                            campfireMask = min(campfireMask, singleMask);
                        }
                    }
                }
                finalFalloff = min(finalFalloff, campfireMask);

                // 3. Tactical Flashlight forward cone (Local + up to 2 Co-op teammates in the same stage!)
                // Pure crystal-clear darkness cutout only (no milky beige screen tint!)
                if (flashlight > 0.01)
                {
                    float coneReach = max(0.42, _GlobalFlashlightDir.z);
                    float localCone = EvaluateFlashlightCone(input.uv, _GlobalPlayerScreenPos, _GlobalFlashlightDir.xy, coneReach, flashlight);
                    float closeHalo = (1.0 - smoothstep(0.075, 0.2125, dist)) * flashlight * 0.85;
                    finalFalloff = min(finalFalloff, 1.0 - saturate(max(localCone, closeHalo)));
                }
                if (remoteFl0 > 0.01)
                {
                    float rCone0 = EvaluateFlashlightCone(input.uv, _GlobalRemoteFlashlightPos0.xy, _GlobalRemoteFlashlightDir0.xy, max(0.42, _GlobalRemoteFlashlightPos0.z), remoteFl0);
                    finalFalloff = min(finalFalloff, 1.0 - saturate(rCone0));
                }
                if (remoteFl1 > 0.01)
                {
                    float rCone1 = EvaluateFlashlightCone(input.uv, _GlobalRemoteFlashlightPos1.xy, _GlobalRemoteFlashlightDir1.xy, max(0.42, _GlobalRemoteFlashlightPos1.z), remoteFl1);
                    finalFalloff = min(finalFalloff, 1.0 - saturate(rCone1));
                }

                finalFalloff = pow(finalFalloff, 1.2);

                float hasTorch = saturate(max(_GlobalHasTorchLight, anyFlashlight));
                float maxDark = lerp(0.985, _MaxDarkness, hasTorch);
                float darkness = lerp(maxDark, finalFalloff * maxDark, hasTorch);
                // Campfire ALWAYS clears night darkness around itself even if player's personal torch is OFF!
                darkness *= campfireMask;

                // 4. Overhead Red Signal Flare opens up night darkness across the stage so the 3D red sky light shines cleanly onto the ground!
                darkness *= (1.0 - redFlare * 0.90);

                // 5. Night Vision Goggles: clear night darkness ONLY inside the central oval goggles lens; keep the 4 outer corners dark!
                float2 nvgUv = (input.uv - 0.5) * 2.0 * float2(1.04, 0.98);
                float nvgDist = length(nvgUv);
                float nvgCornerMask = smoothstep(1.01, 1.16, nvgDist); // 0 = inside clear lens, 1 = 4 dark corners outside lens
                float nvgInsideLens = 1.0 - nvgCornerMask;
                darkness *= (1.0 - nvg * nvgInsideLens);

                // 6. UV Flashbang clears darkness completely while flashing!
                darkness *= (1.0 - flashbang);

                float3 outRgb = _NightColor.rgb;
                float outAlpha = darkness * darkAlpha;

                // Subtle GTA Vice City Ocean Drive neon-violet atmospheric transition along the visibility halo rim
                if (darkAlpha > 0.01 && nvg <= 0.005 && flashbang <= 0.005)
                {
                    float rimBand = smoothstep(0.08, 0.44, finalFalloff) * (1.0 - smoothstep(0.44, 0.90, finalFalloff));
                    float3 viceRimTint = lerp(float3(0.14, 0.03, 0.22), float3(0.04, 0.10, 0.24), saturate(input.uv.x * 0.7 + 0.15));
                    outRgb = lerp(outRgb, viceRimTint, rimBand * 0.55);
                }

                // Note: Signal Flare uses a real 3D sky SpotLight + PointLight + projected ground pool (no red full-screen tint!)

                // Blend Tactical Phosphor-Green NVG inside the oval lens + dark goggles mask on the 4 outer corners
                if (nvg > 0.005)
                {
                    float scanline = 0.96 + 0.04 * sin(input.uv.y * 540.0 + _Time.y * 6.0);
                    float rimEdge = smoothstep(0.92, 1.08, nvgDist);
                    float3 lensRgb = lerp(float3(0.16, 0.92, 0.36) * scanline, float3(0.02, 0.18, 0.06), rimEdge * 0.85);
                    float3 nvgRgb = lerp(lensRgb, _NightColor.rgb, nvgCornerMask);
                    float nvgAlpha = nvg * lerp(0.045, 0.97, nvgCornerMask);
                    outRgb = lerp(outRgb, nvgRgb, nvg);
                    outAlpha = saturate(max(outAlpha, nvgAlpha));
                }

                // Blend dazzling UV White-Violet Flashbang flash on top!
                if (flashbang > 0.005)
                {
                    float3 uvColor = float3(0.92, 0.80, 1.0);
                    float fbAlpha = flashbang * 0.78;
                    outRgb = lerp(outRgb, uvColor, saturate(fbAlpha));
                    outAlpha = saturate(max(outAlpha, fbAlpha));
                }

                return half4(outRgb, outAlpha);
            }
            ENDHLSL
        }
    }
}
