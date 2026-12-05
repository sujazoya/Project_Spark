Shader "ProjectSpark/Spark Flight Plasma"
{
    Properties { _Intensity ("Thrust", Range(0, 1)) = 0 }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+15" "RenderType"="Transparent" }
        Pass
        {
            Blend One One
            Cull Off
            ZWrite Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _Intensity;
            CBUFFER_END

            struct Attributes { float3 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };
            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS);
                output.uv = input.uv;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float t = input.uv.y;
                float x = abs(input.uv.x * 2.0 - 1.0);
                float radius = lerp(.89, .24, t);
                float halo = 1.0 - smoothstep(0.0, radius, x);
                float core = 1.0 - smoothstep(0.0, radius * .37, x);
                float envelope = (1.0 - smoothstep(.04, 1.0, t)) * smoothstep(0.0, .033, t);
                float3 cyan = float3(.018, .44, 1.05) * halo * halo;
                float3 whiteHot = float3(.53, 1.06, 1.30) * core * core * (1.0 - .83 * t);
                return half4((cyan + whiteHot) * envelope * _Intensity, 0);
            }
            ENDHLSL
        }
    }
}
