Shader "ProjectSpark/UniversalVFX/Particle" { Properties {_MainTex("Mask",2D)="white"{} _Gain("Gain",Float)=1.5} SubShader { Tags{"RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent"} Pass { Blend SrcAlpha OneMinusSrcAlpha ZWrite Off Cull Off
HLSLPROGRAM
#pragma vertex vert
#pragma fragment frag
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
CBUFFER_START(UnityPerMaterial)
float _Gain;
CBUFFER_END
struct A{float4 positionOS:POSITION;float4 color:COLOR;float2 uv:TEXCOORD0;};struct V{float4 positionCS:SV_POSITION;float4 color:COLOR;float2 uv:TEXCOORD0;};
V vert(A a){V o;o.positionCS=TransformObjectToHClip(a.positionOS.xyz);o.color=a.color;o.uv=a.uv;return o;}
float4 frag(V i):SV_Target{float4 m=SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,i.uv);return float4(i.color.rgb*m.rgb*_Gain,i.color.a*m.a);}
ENDHLSL
}}}
