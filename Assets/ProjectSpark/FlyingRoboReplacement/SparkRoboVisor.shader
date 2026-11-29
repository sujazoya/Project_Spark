Shader "Project Spark/Flying Robo/Visor"
{
    Properties
    {
        _EyeOpening("Eye Opening", Range(0.05, 1.15)) = 1
        _VoiceLevel("Voice Level", Range(0, 1)) = 0
        _Listening("Listening", Range(0, 1)) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }
        Pass
        {
            Name "Visor Display"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            Cull Back
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.0
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _EyeOpening;
                float _VoiceLevel;
                float _Listening;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 display : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float3 positionWS : TEXCOORD2;
                float front : TEXCOORD3;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                VertexPositionInputs positions = GetVertexPositionInputs(input.positionOS.xyz);
                output.positionCS = positions.positionCS;
                output.positionWS = positions.positionWS;
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                // The authored visor OBJ's local X and Z axes span the face.
                output.display = input.positionOS.xz;
                output.front = -input.normalOS.y;
                return output;
            }

            float SegmentDistance(float2 samplePosition, float2 extent)
            {
                return length(float2(samplePosition.x, max(0.0, abs(samplePosition.y) - extent.y))) - extent.x;
            }

            float EyeDistance(float2 display)
            {
                float2 p = float2(abs(display.x) - 0.059, (display.y - 0.022) / max(0.14, _EyeOpening));
                float angle = clamp(atan2(max(0.0, p.y), p.x), 0.27, 2.872);
                float2 arc = float2(cos(angle), sin(angle)) * 0.033;
                return length((p - arc) * float2(1.0, max(0.14, _EyeOpening))) - lerp(0.0022, 0.0052, saturate(_EyeOpening));
            }

            float WaveformDistance(float2 display, float animationTime)
            {
                float column = round(display.x / 0.0072);
                float envelope = exp2(-abs(column) * 0.25) * step(abs(column), 13.0);
                float wave = 0.25 + 0.75 * abs(sin(animationTime * 19.0 - column * 0.82));
                float listening = _Listening * (0.16 + 0.14 * sin(animationTime * 4.4 + column * 0.29));
                float height = envelope * (0.0009 + 0.022 * max(_VoiceLevel * wave, listening));
                float bar = SegmentDistance(float2(display.x - column * 0.0072, display.y + 0.035), float2(0.00165, height));
                return max(bar, abs(display.x) - 0.098);
            }

            float StrokeCoverage(float signedDistance)
            {
                float width = clamp(fwidth(signedDistance), 0.00045, 0.00135);
                return 1.0 - smoothstep(-width, width, signedDistance);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 p = input.display;
                float3 normal = normalize(input.normalWS);
                float facing = saturate(dot(normal, GetWorldSpaceNormalizeViewDir(input.positionWS)));
                float edge = 1.0 - facing;
                float fresnel = edge * edge * edge;
                float sweepY = p.y - 0.066 + p.x * 0.23;
                float glint = exp2(-abs(sweepY) * 165.0) * smoothstep(-0.11, -0.06, p.x) * (1.0 - smoothstep(0.066, 0.13, p.x));
                float gradient = saturate(p.y * 6.0 + 0.53);
                float3 glass = lerp(float3(0.003, 0.009, 0.018), float3(0.013, 0.029, 0.065), gradient);
                glass += float3(0.015, 0.058, 0.14) * fresnel + float3(0.037, 0.075, 0.13) * glint;
                float eye = EyeDistance(p);
                float waveform = WaveformDistance(p, _Time.y);
                float lightCore = max(StrokeCoverage(eye), StrokeCoverage(waveform));
                float glow = max(exp2(-max(eye, 0.0) * 175.0), exp2(-max(waveform, 0.0) * 315.0));
                float3 cyan = float3(0.07, 0.76, 1.0);
                float displayMask = smoothstep(0.15, 0.62, input.front);
                return half4(glass + displayMask * (cyan * (glow * 0.28 + lightCore * 1.25) + lightCore * float3(0.31, 0.51, 0.48)), 1.0);
            }
            ENDHLSL
        }
    }
}
