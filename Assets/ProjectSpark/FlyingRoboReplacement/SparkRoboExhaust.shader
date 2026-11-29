Shader "Project Spark/Flying Robo/Exhaust"
{
    Properties
    {
        _Power("Flight Power", Range(0, 1)) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent" }
        Pass
        {
            Name "Thruster Exhaust"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            Blend SrcAlpha One
            Cull Off
            ZWrite Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.0
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _Power;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = input.uv;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float distance = 1.0 - input.uv.y;
                float width = lerp(0.54, 0.17, distance);
                float lateral = abs(input.uv.x * 2.0 - 1.0) / width;
                float ribbon = 1.0 - smoothstep(0.05, 1.0, lateral);
                float streak = 0.86 + 0.14 * sin(_Time.y * 30.0 - distance * 20.0);
                float fade = (1.0 - smoothstep(0.1, 0.97, distance)) * smoothstep(0.0, 0.055, distance);
                float3 color = lerp(float3(0.28, 1.18, 2.15), float3(0.02, 0.38, 1.25), distance);
                return half4(color, saturate(_Power) * ribbon * fade * streak * 0.73);
            }
            ENDHLSL
        }
    }
}
