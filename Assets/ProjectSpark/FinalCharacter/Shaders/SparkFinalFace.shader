Shader "ProjectSpark/Final/DigitalFace" {
 Properties { _FaceTex("Face",2D)="black"{} _FaceReady("Ready",Float)=0 }
 SubShader { Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
 Pass { Cull Off ZWrite Off Blend SrcAlpha OneMinusSrcAlpha
 HLSLPROGRAM
 #pragma vertex vert
 #pragma fragment frag
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 TEXTURE2D(_FaceTex); SAMPLER(sampler_FaceTex);
 CBUFFER_START(UnityPerMaterial)
 float _FaceReady;
 CBUFFER_END
 struct A { float4 positionOS:POSITION; float2 uv:TEXCOORD0; }; struct V { float4 positionCS:SV_POSITION; float2 uv:TEXCOORD0; };
 V vert(A a){V o;o.positionCS=TransformObjectToHClip(a.positionOS.xyz);o.uv=a.uv;return o;}
 half4 frag(V i):SV_Target
 {
     float2 grid = i.uv * float2(86.0, 52.0);
     float2 centerUV = (floor(grid) + 0.5) / float2(86.0, 52.0);
     half4 glyph = SAMPLE_TEXTURE2D(_FaceTex, sampler_FaceTex, centerUV);
     half4 soft = SAMPLE_TEXTURE2D(_FaceTex, sampler_FaceTex, i.uv);
     float distanceToDiode = length(frac(grid) - 0.5);
     float footprint = max(length(fwidth(grid)), 0.01);
     float core = 1.0 - smoothstep(0.29 - min(footprint * 0.4, 0.16),
                                   0.29 + min(footprint * 0.4, 0.16), distanceToDiode);
     float halo = 1.0 - smoothstep(0.15, 0.52, distanceToDiode);
     float resolved = 1.0 - smoothstep(0.30, 0.95, footprint);
     float diodeAlpha = (core * 0.86 + halo * 0.14) * glyph.a;
     float coverage = lerp(soft.a * 0.8, max(diodeAlpha, soft.a * 0.16), resolved);
     float3 color = lerp(soft.rgb, max(glyph.rgb, soft.rgb), resolved);
     color *= lerp(1.45, 2.12, core * resolved);
     return half4(color, saturate(coverage) * _FaceReady);
 }
 ENDHLSL
 } }
}
