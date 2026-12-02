Shader "ProjectSpark/UniversalVFX/PointCloud" {Properties{[HDR]_Tint("Tint",Color)=(0,1,1,1) _Progress("Progress",Range(0,1))=1 _Size("World size",Float)=.012} SubShader{Tags{"RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent"} Pass{Tags{"LightMode"="SRPDefaultUnlit"} Blend SrcAlpha One ZWrite Off Cull Off
HLSLPROGRAM
#pragma vertex vert
#pragma fragment frag
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
CBUFFER_START(UnityPerMaterial)
float4 _Tint;float _Progress,_Size;
CBUFFER_END
struct A{float4 pos:POSITION;float2 uv:TEXCOORD0;float2 rank:TEXCOORD1;};struct V{float4 pos:SV_POSITION;float2 uv:TEXCOORD0;float rank:TEXCOORD1;};V vert(A a){V o;float3 view=TransformWorldToView(TransformObjectToWorld(a.pos.xyz));view.xy+=(a.uv-.5)*_Size;o.pos=mul(UNITY_MATRIX_P,float4(view,1));o.uv=a.uv;o.rank=a.rank.x;return o;}float4 frag(V i):SV_Target{clip(_Progress-i.rank);float d=length(i.uv-.5)*2;float a=1-smoothstep(.1,1,d);return float4(_Tint.rgb*2,a*_Tint.a);}
ENDHLSL
}}}
