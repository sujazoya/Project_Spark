Shader "ProjectSpark/UniversalVFX/WireFlow" {Properties{[HDR]_Tint("Tint",Color)=(0,1,1,1) _Strength("Intensity",Float)=0 _Direction("Direction",Float)=1 _Speed("Visual speed",Float)=1 _Repeat("Packets per path",Float)=8 _Fault("Fault",Float)=0}
SubShader{Tags{"RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent"} Pass { Blend SrcAlpha One ZWrite Off Cull Off
HLSLPROGRAM
#pragma vertex vert
#pragma fragment frag
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
CBUFFER_START(UnityPerMaterial)
float4 _Tint; float _Strength,_Direction,_Speed,_Repeat,_Fault;
CBUFFER_END
struct A{float4 positionOS:POSITION;float2 uv:TEXCOORD0;};struct V{float4 positionCS:SV_POSITION;float2 uv:TEXCOORD0;};
V vert(A a){V o;o.positionCS=TransformObjectToHClip(a.positionOS.xyz);o.uv=a.uv;return o;}
float4 frag(V i):SV_Target{float phase=frac(i.uv.x*_Repeat-_Time.y*_Speed*_Direction);float packet=pow(saturate(1-abs(phase-.5)*2),7);float crossSection=saturate(1-abs(i.uv.y*2-1));float core=pow(crossSection,4);float halo=pow(crossSection,1.5)*.18;float fault=saturate(_Fault);float3 c=lerp(_Tint.rgb,float3(1,.025,.008),fault);float pulse=lerp(.12+packet,.65+.35*sin(_Time.y*12),fault);float3 tint=lerp(c,float3(.85,.96,1),core*packet*.55);return float4(tint*1.45,saturate(_Strength*pulse*(core+halo)));}
ENDHLSL
}}}
