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
     const float2 density = float2(70.0, 46.0);
     float2 grid = i.uv * density;
     float2 centerUV = (floor(grid) + 0.5) / density;
     half4 glyph = SAMPLE_TEXTURE2D(_FaceTex, sampler_FaceTex, centerUV);
     half4 soft = SAMPLE_TEXTURE2D(_FaceTex, sampler_FaceTex, i.uv);
     float distanceToDiode = length(frac(grid) - 0.5);
     float footprint = max(length(fwidth(grid)), 0.01);
     float edge = min(footprint * 0.4, 0.15);
     float core = 1.0 - smoothstep(0.29 - edge, 0.29 + edge, distanceToDiode);
     float diodeGlow = 1.0 - smoothstep(0.18, 0.59, distanceToDiode);
     float resolved = 1.0 - smoothstep(0.27, 0.86, footprint);
     float glyphCoverage = lerp(soft.a * 0.95,
         max(glyph.a * (core * 0.79 + diodeGlow * 0.21), soft.a * 0.23), resolved);

     // Soft cyan spread around the glyphs, independent of the scene's post effects.
     const float2 radius = float2(0.018, 0.025);
     half4 spill = (SAMPLE_TEXTURE2D(_FaceTex, sampler_FaceTex, i.uv + float2(radius.x, 0)) +
                    SAMPLE_TEXTURE2D(_FaceTex, sampler_FaceTex, i.uv - float2(radius.x, 0)) +
                    SAMPLE_TEXTURE2D(_FaceTex, sampler_FaceTex, i.uv + float2(0, radius.y)) +
                    SAMPLE_TEXTURE2D(_FaceTex, sampler_FaceTex, i.uv - float2(0, radius.y))) * 0.25;
     float haloCoverage = spill.a * 0.22 * (1.0 - glyphCoverage);
     float coverage = glyphCoverage + haloCoverage;
     float3 baseTint = max(glyph.rgb, soft.rgb);
     float3 emitter = lerp(baseTint * 1.55, lerp(baseTint, 1.0, 0.20) * 2.05, core * resolved);
     float3 glowTint = spill.rgb / max(spill.a, 0.01);

     // The central display sits behind smoked glass. Feather it before the physical bezel.
     float2 edgeDistance = min(i.uv, 1.0 - i.uv);
     float lensRadius = length((i.uv - 0.5) * float2(2.05, 2.15));
     float glass = 0.68 * (1.0 - smoothstep(0.69, 1.06, lensRadius)) *
                         smoothstep(0.015, 0.13, min(edgeDistance.x, edgeDistance.y));
     float glassCoverage = glass * (1.0 - coverage);
     float total = coverage + glassCoverage;
     float3 ink = float3(0.005, 0.009, 0.018);
     float3 color = (emitter * glyphCoverage + glowTint * haloCoverage + ink * glassCoverage) / max(total, 0.01);
     return half4(color, total * _FaceReady);
 }
 ENDHLSL
 } }
}
