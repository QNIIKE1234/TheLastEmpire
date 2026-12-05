Shader "TheLastEmpire/ThermalEnemyOutline"
{
    Properties
    {
        _OutlineColor ("Outline Color", Color) = (1.0, 0.14, 0.10, 1.0)
        _OutlineWidth ("Outline Width (World)", Range(0.005, 0.10)) = 0.024
        _ScreenSpaceScale ("Screen Space Compensation", Range(0.0, 0.02)) = 0.0032
        _MinWorldWidth ("Min World Width", Range(0.005, 0.05)) = 0.016
        _MaxWorldWidth ("Max World Width", Range(0.02, 0.15)) = 0.068
        _PulseSpeed ("Thermal Pulse Speed", Range(0.0, 12.0)) = 5.0
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Transparent"
            "Queue" = "Transparent"
        }

        Pass
        {
            Name "ThermalOutline"
            Tags { "LightMode" = "UniversalForward" }

            Cull Front
            ZWrite Off
            ZTest LEqual
            Blend SrcAlpha OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _OutlineColor;
                float _OutlineWidth;
                float _ScreenSpaceScale;
                float _MinWorldWidth;
                float _MaxWorldWidth;
                float _PulseSpeed;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_TRANSFER_INSTANCE_ID(IN, OUT);

                // Smooth welded normals baked into NORMAL by CharacterToonOutline.GetOrCreateSmoothNormalMesh
                float3 nOS = normalize(IN.normalOS + float3(0, 1e-5, 0));
                float3 posWS = TransformObjectToWorld(IN.positionOS.xyz);
                float3 normWS = normalize(TransformObjectToWorldNormal(nOS));

                float camDist = length(_WorldSpaceCameraPos - posWS);
                float widthWS = clamp(_OutlineWidth + camDist * _ScreenSpaceScale, _MinWorldWidth, _MaxWorldWidth);

                posWS += normWS * widthWS;
                OUT.positionCS = TransformWorldToHClip(posWS);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(IN);
                float pulse = 0.86 + 0.14 * sin(_Time.y * _PulseSpeed);
                half3 col = _OutlineColor.rgb * pulse;
                return half4(col, _OutlineColor.a);
            }
            ENDHLSL
        }
    }

    FallBack Off
}
