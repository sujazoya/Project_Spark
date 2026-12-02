Shader "ProjectSpark/UniversalVFX/Path" {Properties{[HDR]_Tint("Tint",Color)=(1,1,1,1) _Emission("Emission",Range(0,8))=2} SubShader{Tags{"RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent"} Pass{Tags{"LightMode"="SRPDefaultUnlit"} Blend SrcAlpha One ZWrite Off Cull Off
HLSLPROGRAM
#pragma vertex vert
#pragma fragment frag
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
CBUFFER_START(UnityPerMaterial)
float4 _Tint;float _Emission;
CBUFFER_END
struct A{float4 pos:POSITION;float4 color:COLOR;float2 uv:TEXCOORD0;};struct V{float4 pos:SV_POSITION;float4 color:COLOR;float2 uv:TEXCOORD0;};V vert(A a){V o;o.pos=TransformObjectToHClip(a.pos.xyz);o.uv=a.uv;o.color=a.color;return o;}float4 frag(V i):SV_Target{float k=1-smoothstep(.12,.5,abs(i.uv.y-.5));return float4(i.color.rgb*_Tint.rgb*_Emission,k*i.color.a*_Tint.a);}
ENDHLSL
}}}
