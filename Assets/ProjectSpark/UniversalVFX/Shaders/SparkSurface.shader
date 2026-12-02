Shader "ProjectSpark/UniversalVFX/ProceduralSurface" {
Properties { [HDR]_Tint("Tint",Color)=(0,1,1,1) _Shape("Shape",Float)=0 _Strength("Emission",Float)=2 _Phase("Phase",Range(0,1))=0 _Opacity("Opacity",Range(0,1))=1 }
SubShader { Tags {"RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent"} Pass { Name "VFX" Tags{"LightMode"="SRPDefaultUnlit"} Blend SrcAlpha One ZWrite Off Cull Off
HLSLPROGRAM
#pragma vertex vert
#pragma fragment frag
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
CBUFFER_START(UnityPerMaterial)
float4 _Tint; float _Shape,_Strength,_Phase,_Opacity;
CBUFFER_END
struct A{float4 positionOS:POSITION;float2 uv:TEXCOORD0;};struct V{float4 positionCS:SV_POSITION;float2 uv:TEXCOORD0;};
V vert(A a){V o;o.positionCS=TransformObjectToHClip(a.positionOS.xyz);o.uv=a.uv;return o;}
float ring(float r,float k,float w){float aa=max(fwidth(r),.002);return 1-smoothstep(w,w+aa*1.5,abs(r-k));}
float hash(float2 p){return frac(sin(dot(p,float2(127.1,311.7)))*43758.5453);}
float4 frag(V i):SV_Target{
float2 p=i.uv*2-1;float r=length(p),a=atan2(p.y,p.x),t=_Phase;float mask=0;
float edge=1-smoothstep(.82,1,r);float ticks=smoothstep(.71,.8,frac(a*24/6.28318))*ring(r,.81,.018);
if(_Shape<.5) mask=ring(r,.46+.25*t,.012)+.22*ring(r,.40+.25*t,.008)+.35*ticks;
else if(_Shape<1.5) mask=(.18+.82*exp(-abs(p.y-(t*2-1))*30))*edge*(.35+.65*step(.7,frac(p.y*24)))+.65*ring(r,.78,.018)+ticks;
else if(_Shape<2.5) mask=ring(r,.1+.8*t,.035)*.8+pow(saturate(1-r),4)*(1-t)*2+pow(abs(sin(a*9+t*3)),22)*edge*(1-t);
else if(_Shape<3.5){float n=hash(floor(p*10+t*2));mask=pow(saturate(1-r),2)*(.35+.4*n);}
else if(_Shape<4.5) mask=pow(saturate(1-r),5)*1.5+ring(r,.44,.025)*(.6+.4*sin(t*6.283))+ring(r,.68,.012)*.6+ticks;
else if(_Shape<5.5){float2 g=abs(frac(p*8)-.5);mask=(1-smoothstep(.015,.08,min(g.x,g.y)))*edge*.5+ring(r,.82,.018);}
else if(_Shape<6.5){float spiral=abs(sin(a*5+r*20-t*6.283));mask=pow(spiral,20)*edge*.65+ring(r,.7,.014);}
else
{
    float waveDistance = abs(
        p.y - 0.20 * sin(p.x * 18 - t * 6.283)
    );

    mask = exp(-waveDistance * 55) * edge
         + exp(-waveDistance * 10) * edge * 0.3;
}
return float4(_Tint.rgb*max(.05,_Strength),saturate(mask)*_Opacity*_Tint.a);}
ENDHLSL
}}}
