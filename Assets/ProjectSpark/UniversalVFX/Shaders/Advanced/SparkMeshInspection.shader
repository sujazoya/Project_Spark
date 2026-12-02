Shader "ProjectSpark/UniversalVFX/MeshInspection" {
Properties { [HDR]_Tint("Tint",Color)=(0.1,0.8,1,1) _Strength("Strength",Range(0,8))=1.5 _Opacity("Opacity",Range(0,1))=.65 _Mode("Mode",Float)=0 _Progress("Progress",Range(0,1))=.5 _BoundsMin("World minimum",Vector)=(0,0,0,0) _BoundsSize("World size",Vector)=(1,1,1,0) _Axis("Scan axis",Vector)=(0,1,0,0) _Clip("Section enabled",Float)=0 }
SubShader { Tags {"RenderPipeline"="UniversalPipeline" "Queue"="Transparent+10" "RenderType"="Transparent"} Pass { Name "Inspection" Tags{"LightMode"="SRPDefaultUnlit"} Blend SrcAlpha OneMinusSrcAlpha ZWrite Off ZTest LEqual Cull Back Offset -1,-1
HLSLPROGRAM
#pragma vertex vert
#pragma fragment frag
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
CBUFFER_START(UnityPerMaterial)
float4 _Tint,_BoundsMin,_BoundsSize,_Axis; float _Strength,_Opacity,_Mode,_Progress,_Clip;
CBUFFER_END
struct A {float4 pos:POSITION;float3 normal:NORMAL;float2 uv:TEXCOORD0;};struct V {float4 pos:SV_POSITION;float3 world:TEXCOORD0;float3 normal:TEXCOORD1;float2 uv:TEXCOORD2;};
V vert(A a){V o;o.world=TransformObjectToWorld(a.pos.xyz);o.pos=TransformWorldToHClip(o.world);o.normal=TransformObjectToWorldNormal(a.normal);o.uv=a.uv;return o;}
float hash(float3 p){return frac(sin(dot(p,float3(12.9898,78.233,37.719)))*43758.5453);}
float4 frag(V i):SV_Target {float3 p=saturate((i.world-_BoundsMin.xyz)/max(_BoundsSize.xyz,.0001));float h=dot(p,_Axis.xyz);float edge=pow(1-saturate(dot(normalize(i.normal),normalize(GetWorldSpaceViewDir(i.world)))),3);float scan=exp(-abs(h-_Progress)*65);float lines=.25+.75*smoothstep(.67,.85,frac(h*55-_Time.y*.4));float2 grid=abs(frac(i.uv*24)-.5);float g=1-smoothstep(.015,.06,min(grid.x,grid.y));float n=hash(floor(p*60));float3 c=_Tint.rgb;float a=0;
if(_Clip>.5)clip(_Progress-h);
if(_Mode<.5){a=.12+edge*.7+scan*.8+lines*.12+g*.10;}
else if(_Mode<1.5){a=edge*.9+scan*.2+.06;}
else if(_Mode<2.5){float t=saturate(_Progress);c=lerp(lerp(float3(.02,.13,.8),float3(1,.12,.01),saturate(t*2)),float3(1,.95,.5),saturate(t*2-1));a=.3+edge*.4;}
else if(_Mode<3.5){float damage=smoothstep(1-_Progress,1-_Progress+.15,n);c=lerp(float3(.035,.025,.018),float3(.5,.08,.01),scan*.5);a=damage*.9;}
else if(_Mode<4.5){clip(_Progress-h);a=.14+edge*.7+scan*.9+g*.12;}
else {a=scan*.85+edge*.2+lines*.1;}
return float4(c*_Strength,saturate(a)*_Opacity*_Tint.a);}
ENDHLSL
}}}
